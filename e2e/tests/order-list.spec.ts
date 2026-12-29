import { expect, test } from '@playwright/test';

import { createDroneViaApi, SIGNED_OUT, uniqueCode } from './support';

// Other tests add drones to order at the same time, so these tests look only at a part that no other drone has.
test.describe('Order list', () => {
  test('adds up the parts of the ticked drones and follows the ticks', async ({ page, request }) => {
    const part = uniqueCode('PART');
    const first = await createDroneViaApi(request, 'Digital', 'First', [{ name: part, detail: 'Model A', quantity: 2 }]);
    await createDroneViaApi(request, 'Analog', 'Second', [
      { name: part, detail: 'Model A', quantity: 3 },
      { name: part, detail: null, quantity: 1 }
    ]);

    await page.goto('/drones');
    await page.getByRole('link', { name: 'Order list' }).click();
    await expect(page).toHaveURL(/\/drones\/order-list$/);

    const rows = page.getByRole('row').filter({ hasText: part });
    await expect(rows).toHaveCount(2);
    await expect(rows.filter({ hasText: 'Model A' })).toContainText('5 pieces');
    await expect(rows.filter({ hasText: 'No model chosen' })).toContainText('1 piece');

    await page.getByRole('checkbox', { name: new RegExp(first.code) }).uncheck();
    await expect(rows.filter({ hasText: 'Model A' })).toContainText('3 pieces');
    await page.getByRole('checkbox', { name: new RegExp(first.code) }).check();
    await expect(rows.filter({ hasText: 'Model A' })).toContainText('5 pieces');
  });

  test('warns about a ticked drone without components', async ({ page, request }) => {
    const drone = await createDroneViaApi(request, 'Digital', 'Bare', []);
    await page.goto('/drones/order-list');

    const warning = page.getByTestId('order-warning');
    await expect(warning).toContainText(drone.code);
    await page.getByRole('checkbox', { name: new RegExp(drone.code) }).uncheck();
    await expect(page.getByText(drone.code)).toHaveCount(1);
  });

  test('prints only the list: drone codes, date and tick boxes, without menus', async ({ page, request }) => {
    const drone = await createDroneViaApi(request, 'Digital');
    await page.addInitScript(() => {
      window.print = () => document.documentElement.setAttribute('data-printed', 'yes');
    });
    await page.goto('/drones/order-list');
    const print = page.getByRole('button', { name: 'Print / save as PDF' });
    await print.click();
    await expect(page.locator('html')).toHaveAttribute('data-printed', 'yes');

    await page.emulateMedia({ media: 'print' });
    await expect(print).toBeHidden();
    await expect(page.locator('.da-appbar')).toBeHidden();
    await expect(page.getByRole('checkbox')).toHaveCount(0);
    await expect(page.getByTestId('order-codes')).toBeVisible();
    await expect(page.getByTestId('order-codes')).toContainText(drone.code);
    await expect(page.locator('.tick-box').first()).toBeVisible();
    await expect(page.getByRole('table')).toContainText('Stack DIY Kit');
  });

  test('is offered only to people with the permission', async ({ page, browser }) => {
    const headers = { 'X-Requested-With': 'DroneAid' };
    const userName = `buyer-${Date.now().toString(36)}${Math.random().toString(36).slice(2, 5)}`;
    const created = await page.request.post('/api/users', { data: { userName, role: 'Mentor' } });
    const { temporaryPassword } = (await created.json()) as { temporaryPassword: string };
    const person = await browser.newContext({ storageState: SIGNED_OUT });
    await person.request.post('/api/auth/login', { data: { userName, password: temporaryPassword }, headers });
    const changed = await person.request.post('/api/auth/change-password', {
      data: { currentPassword: temporaryPassword, newPassword: 'my-own-long-password' },
      headers
    });
    expect(changed.ok()).toBe(true);
    const view = await person.newPage();

    await view.goto('/drones/order-list');
    await expect(view).toHaveURL(/\/drones$/);
    await expect(view.getByRole('link', { name: 'Add drone' })).toBeVisible();
    await expect(view.getByRole('link', { name: 'Order list' })).toHaveCount(0);

    await page.goto('/accounts');
    await page.getByRole('button', { name: `Edit the account ${userName}` }).click();
    await page.getByLabel('See the order list').check();
    await page.getByRole('button', { name: 'Save changes' }).click();
    await expect(page.getByText(`Saved the changes to ${userName}.`)).toBeVisible();

    await view.goto('/drones');
    await view.getByRole('link', { name: 'Order list' }).click();
    await expect(view.getByRole('heading', { name: 'Order list', level: 1 })).toBeVisible();
    await person.close();
  });
});
