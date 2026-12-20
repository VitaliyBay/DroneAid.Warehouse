import { expect, test } from '@playwright/test';

import { SIGNED_OUT } from './support';

/** A name no earlier run has used (the stack is disposable, but a test may be repeated). */
function accountName(prefix: string): string {
  return `${prefix}-${Date.now().toString(36)}${Math.random().toString(36).slice(2, 5)}`;
}

test.describe('Accounts, roles and permissions', () => {
  test('creates an account, shows its temporary password once, and the person must replace it', async ({
    page,
    browser
  }) => {
    const name = accountName('viewer');
    await page.goto('/accounts');
    await page.getByRole('button', { name: 'Add an account' }).click();
    await page.locator('#new-userName').fill(name);
    await page.locator('#new-role').selectOption('MentorViewer');
    await page.getByRole('button', { name: 'Create account' }).click();

    const temporary = (await page.getByTestId('temporary-password').textContent())?.trim() ?? '';
    expect(temporary).toHaveLength(16);
    await expect(page.getByRole('heading', { name, level: 2, exact: true })).toBeVisible();

    // The password is not shown again.
    await page.reload();
    await expect(page.getByTestId('temporary-password')).toHaveCount(0);
    await expect(page.getByText(temporary)).toHaveCount(0);

    // The new person signs in: only the change-password page is open until they choose their own password.
    const person = await browser.newContext({ storageState: SIGNED_OUT });
    const view = await person.newPage();
    await view.goto('/login');
    await view.locator('#userName').fill(name);
    await view.locator('#password').fill(temporary);
    await view.getByRole('button', { name: 'Sign in' }).click();
    await expect(view).toHaveURL(/\/change-password$/);
    await view.goto('/drones');
    await expect(view).toHaveURL(/\/change-password$/);

    await view.locator('#currentPassword').fill(temporary);
    await view.locator('#newPassword').fill('my-own-long-password');
    await view.locator('#repeatPassword').fill('my-own-long-password');
    await view.getByRole('button', { name: 'Change password' }).last().click();
    await expect(view).toHaveURL(/\/drones$/);

    // A view-only mentor sees the drones but is offered nothing to change, and has no accounts screen.
    await expect(view.getByRole('link', { name: /Add drone/ })).toHaveCount(0);
    await expect(view.getByRole('link', { name: 'Accounts' })).toHaveCount(0);
    await view.goto('/accounts');
    await expect(view).toHaveURL(/\/drones$/);
    await view.goto('/drones/new');
    await expect(view).toHaveURL(/\/drones$/);
    await person.close();
  });

  test('checks that the two new passwords match and are long enough', async ({ page }) => {
    await page.goto('/change-password');
    await page.locator('#currentPassword').fill('anything');
    await page.locator('#newPassword').fill('short');
    await page.locator('#repeatPassword').fill('different');
    await page.getByRole('button', { name: 'Change password' }).last().click();

    await expect(page.locator('#newPassword-error')).toBeVisible();
    await expect(page.locator('#repeatPassword-error')).toBeVisible();
    await expect(page).toHaveURL(/\/change-password$/);
  });

  test('refuses a wrong current password with a clear message', async ({ page }) => {
    await page.goto('/change-password');
    await page.locator('#currentPassword').fill('definitely-not-it');
    await page.locator('#newPassword').fill('a-fine-new-password');
    await page.locator('#repeatPassword').fill('a-fine-new-password');
    await page.getByRole('button', { name: 'Change password' }).last().click();

    await expect(page.getByRole('alert')).toHaveText('The current password is not correct.');
  });

  test('takes a permission away from one account and shows it as an exception', async ({ page }) => {
    const name = accountName('mentor');
    await page.goto('/accounts');
    await page.getByRole('button', { name: 'Add an account' }).click();
    await page.locator('#new-userName').fill(name);
    await page.getByRole('button', { name: 'Create account' }).click();
    await expect(page.getByTestId('temporary-password')).toBeVisible();

    await page.getByRole('button', { name: `Edit the account ${name}` }).click();
    await page.getByLabel('Add and change drones').uncheck();
    await expect(page.getByText('(taken away for this account)')).toBeVisible();
    await page.getByRole('button', { name: 'Save changes' }).click();

    await expect(page.getByText(`Saved the changes to ${name}.`)).toBeVisible();
    const card = page.locator('.account', { has: page.getByRole('heading', { name, level: 2, exact: true }) });
    await expect(card).toContainText('See drones');
    await expect(card).not.toContainText('Add and change drones');
  });

  test('deactivates an account and the person is signed out at once', async ({ page, browser }) => {
    const name = accountName('leaver');
    const created = await page.request.post('/api/users', { data: { userName: name, role: 'Mentor' } });
    const body = (await created.json()) as { user: { id: string }; temporaryPassword: string };
    const person = await browser.newContext({ storageState: SIGNED_OUT });
    const login = await person.request.post('/api/auth/login', {
      data: { userName: name, password: body.temporaryPassword },
      headers: { 'X-Requested-With': 'DroneAid' }
    });
    expect(login.status()).toBe(200);

    await page.goto('/accounts');
    await page.getByRole('button', { name: `Edit the account ${name}` }).click();
    await page.getByLabel('The account can sign in').uncheck();
    await page.getByRole('button', { name: 'Save changes' }).click();
    await expect(page.locator('.account', { hasText: name })).toContainText('Deactivated');

    const after = await person.request.get('/api/auth/me');
    expect(after.status()).toBe(401);
    await person.close();
  });

  test('works in every language', async ({ page }) => {
    await page.goto('/accounts');
    for (const [language, title] of [
      ['uk', 'Акаунти'],
      ['es', 'Cuentas'],
      ['ca', 'Comptes']
    ]) {
      await page.locator('#language').selectOption(language);
      await expect(page.getByRole('heading', { name: title, level: 1 })).toBeVisible();
    }
  });
});
