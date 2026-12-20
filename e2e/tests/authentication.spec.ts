import { expect, request as playwrightRequest, test } from '@playwright/test';

import { ADMIN_USER, login, SIGNED_OUT } from './support';

test.describe('Authentication', () => {
  // These tests are about signing in, so they start as a visitor who has not.
  test.use({ storageState: SIGNED_OUT });

  test('sends a signed-out visitor to the login page', async ({ page }) => {
    await page.goto('/drones');

    await expect(page).toHaveURL(/\/login$/);
    await expect(page.getByRole('heading', { name: 'Welcome back' })).toBeVisible();
  });

  test('shows an error for a wrong password and stays on the login page', async ({ page }) => {
    await page.goto('/login');
    // An unknown name, not the administrator: wrong passwords lock a real account for a while.
    await page.locator('#userName').fill('nobody-here');
    await page.locator('#password').fill('not-the-password');
    await page.getByRole('button', { name: 'Sign in' }).click();

    await expect(page.getByRole('alert')).toBeVisible();
    await expect(page).toHaveURL(/\/login$/);
  });

  test('asks for both fields before submitting', async ({ page }) => {
    await page.goto('/login');
    await page.getByRole('button', { name: 'Sign in' }).click();

    await expect(page.getByText('Enter your username.')).toBeVisible();
    await expect(page.getByText('Enter your password.')).toBeVisible();
  });

  test('signs in with the administrator account and signs out again', async ({ page }) => {
    await login(page);
    await expect(page.getByRole('heading', { name: 'Drones', level: 1 })).toBeVisible();

    await page.getByRole('button', { name: 'Sign out' }).click();

    await expect(page).toHaveURL(/\/login$/);
    await page.goto('/drones');
    await expect(page).toHaveURL(/\/login$/);
  });

  test('stays signed in after a reload, and keeps nothing readable in the browser storage', async ({ page }) => {
    await login(page);

    await page.reload();

    await expect(page).toHaveURL(/\/drones$/);
    await expect(page.getByRole('button', { name: 'Sign out' })).toBeVisible();
    const storage = await page.evaluate(() => ({ local: localStorage.length, session: sessionStorage.length, cookie: document.cookie }));
    expect(storage).toEqual({ local: expect.any(Number), session: 0, cookie: '' }); // the session cookie is HttpOnly
  });

  test('the session cookie cannot be read by scripts and is not sent with cross-site requests', async ({ page, context }) => {
    await login(page);

    const cookie = (await context.cookies()).find((item) => item.name === 'da_session');

    expect(cookie).toBeDefined();
    expect(cookie!.httpOnly).toBe(true);
    expect(cookie!.sameSite).toBe('Strict');
  });

  test('signing out ends the session on the server, so a copy of the cookie stops working', async ({ page, context, baseURL }) => {
    await login(page);
    const token = (await context.cookies()).find((item) => item.name === 'da_session')!.value;
    const copy = await playwrightRequest.newContext({ baseURL, extraHTTPHeaders: { Cookie: `da_session=${token}` } });
    expect((await copy.get('/api/auth/me')).status()).toBe(200);

    await page.getByRole('button', { name: 'Sign out' }).click();
    await expect(page).toHaveURL(/\/login$/);

    expect((await copy.get('/api/auth/me')).status()).toBe(401);
    await copy.dispose();
  });

  test('the API refuses a visitor who is not signed in', async ({ request }) => {
    const drones = await request.get('/api/drones');
    const stock = await request.get('/api/inventory/stock');
    const create = await request.post('/api/drones', { data: { code: 'X-1', nickname: 'x', type: 'Digital' } });

    for (const response of [drones, stock, create]) {
      expect(response.status()).toBe(401);
      expect((await response.json()).code).toBe('auth.required');
    }
  });

  test('a state-changing call without the request header is refused', async ({ baseURL }) => {
    // Plain fetch: the Playwright request contexts would add the header configured for all tests.
    const response = await fetch(`${baseURL}/api/auth/login`, {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify(ADMIN_USER)
    });

    expect(response.status).toBe(400);
  });
});

test.describe('When the session ends while the app is open', () => {
  test('the next call sends the user back to the login page', async ({ page, context }) => {
    await page.goto('/drones');
    await expect(page.getByRole('button', { name: 'Sign out' })).toBeVisible();

    await context.clearCookies(); // as if the session had expired or been ended elsewhere
    await page.getByRole('button', { name: /^Assembled/ }).click();

    await expect(page).toHaveURL(/\/login$/);
  });
});
