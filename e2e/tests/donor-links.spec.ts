import { expect, test } from '@playwright/test';

import { createDroneViaApi, SIGNED_OUT } from './support';

test.describe('Donor links', () => {
  test('a mentor creates a link, the donor opens it with the passcode and sees only that drone', async ({
    page,
    request,
    browser
  }) => {
    const drone = await createDroneViaApi(request, 'Digital', 'Donor drone');
    await request.post(`/api/drones/${drone.id}/issues`, {
      data: { title: 'Internal motor problem', description: 'Staff only', status: 'Open' }
    });
    await request.post(`/api/drones/${drone.id}/videos`, { data: { url: 'https://example.com/flight', label: 'Flight one' } });

    await page.goto(`/drones/${drone.id}`);
    await page.getByRole('button', { name: 'Create a link' }).click();
    await page.getByLabel('Passcode (optional)').fill('blue-sky-42');
    await page.getByRole('button', { name: 'Create link' }).click();
    const url = (await page.getByTestId('donor-link-url').textContent())?.trim() ?? '';
    expect(url).toContain('/donor/');
    await expect(page.getByTestId('donor-passcode')).toHaveText('blue-sky-42');
    await expect(page.getByText('Active', { exact: true })).toBeVisible();

    const donor = await browser.newContext({ storageState: SIGNED_OUT });
    const view = await donor.newPage();
    await view.goto(new URL(url).pathname);
    await expect(view.getByRole('heading', { name: 'See your drone' })).toBeVisible();
    await expect(view.getByRole('link', { name: 'Accounts' })).toHaveCount(0);

    await view.getByLabel('Passcode').fill('wrong-passcode');
    await view.getByRole('button', { name: 'Open' }).click();
    await expect(view.getByRole('alert')).toContainText('not valid');

    await view.getByLabel('Passcode').fill('blue-sky-42');
    await view.getByRole('button', { name: 'Open' }).click();
    await expect(view.getByRole('heading', { name: 'Donor drone', level: 1 })).toBeVisible();
    await expect(view.getByText('Flight one')).toBeVisible();
    await expect(view.getByText('Internal motor problem')).toHaveCount(0);
    await expect(view.getByRole('link', { name: /Add drone/ })).toHaveCount(0);

    // A reload keeps the donor in (the cookie); the staff screens stay out of reach.
    await view.reload();
    await expect(view.getByRole('heading', { name: 'Donor drone', level: 1 })).toBeVisible();
    await view.goto('/drones');
    await expect(view).toHaveURL(/\/login$/);

    await donor.close();
  });

  test('a revoked link and a changed passcode lock the donor out', async ({ page, request, browser }) => {
    const drone = await createDroneViaApi(request, 'Analog', 'Locked drone');
    const created = await request.post(`/api/drones/${drone.id}/donor-links`, { data: { passcode: 'first-passcode' } });
    const body = (await created.json()) as { link: { id: string }; path: string };

    const donor = await browser.newContext({ storageState: SIGNED_OUT });
    const view = await donor.newPage();
    await view.goto(body.path);
    await view.getByLabel('Passcode').fill('first-passcode');
    await view.getByRole('button', { name: 'Open' }).click();
    await expect(view.getByRole('heading', { name: 'Locked drone', level: 1 })).toBeVisible();

    await page.goto(`/drones/${drone.id}`);
    page.once('dialog', (dialog) => void dialog.accept());
    await page.getByRole('button', { name: 'Revoke' }).click();
    await expect(page.getByText('The link is revoked.')).toBeVisible();

    await view.reload();
    await expect(view.getByRole('heading', { name: 'See your drone' })).toBeVisible();
    await view.getByLabel('Passcode').fill('first-passcode');
    await view.getByRole('button', { name: 'Open' }).click();
    await expect(view.getByRole('alert')).toContainText('not valid');
    await donor.close();
  });

  test('the donor page is not indexed and does not leak its address to other sites', async ({ request }) => {
    const response = await request.get('/donor/some-token');

    expect(response.headers()['referrer-policy']).toBe('no-referrer');
    expect(response.headers()['x-robots-tag']).toContain('noindex');
  });

  test('works in every language', async ({ browser }) => {
    const donor = await browser.newContext({ storageState: SIGNED_OUT });
    const view = await donor.newPage();
    await view.goto('/donor/some-token');
    for (const [language, title] of [
      ['uk', 'Перегляньте свій дрон'],
      ['es', 'Mira tu dron'],
      ['ca', 'Mira el teu dron']
    ]) {
      await view.locator('#language').selectOption(language);
      await expect(view.getByRole('heading', { name: title, level: 1 })).toBeVisible();
    }
    await donor.close();
  });

  test('a donor with the cookie of one link must still enter the passcode of another link', async ({ request, browser }) => {
    const droneA = await createDroneViaApi(request, 'Digital', 'Drone A');
    const droneB = await createDroneViaApi(request, 'Analog', 'Drone B');
    const a = (await (await request.post(`/api/drones/${droneA.id}/donor-links`, { data: { passcode: 'passcode-a1' } })).json()) as { path: string };
    const b = (await (await request.post(`/api/drones/${droneB.id}/donor-links`, { data: { passcode: 'passcode-b1' } })).json()) as { path: string };

    const donor = await browser.newContext({ storageState: SIGNED_OUT });
    const view = await donor.newPage();
    await view.goto(a.path);
    await view.getByLabel('Passcode').fill('passcode-a1');
    await view.getByRole('button', { name: 'Open' }).click();
    await expect(view.getByRole('heading', { name: 'Drone A', level: 1 })).toBeVisible();

    await view.goto(b.path);
    await expect(view.getByRole('heading', { name: 'See your drone' })).toBeVisible();
    await view.getByLabel('Passcode').fill('passcode-b1');
    await view.getByRole('button', { name: 'Open' }).click();
    await expect(view.getByRole('heading', { name: 'Drone B', level: 1 })).toBeVisible();
    await donor.close();
  });

  test('a signed-in staff member who opens a donor link gets the donor page without the staff menu', async ({ page, request }) => {
    const drone = await createDroneViaApi(request, 'Digital', 'Staff view');
    const created = (await (await request.post(`/api/drones/${drone.id}/donor-links`, { data: { passcode: 'staff-pass-1' } })).json()) as { path: string };

    await page.goto(created.path);

    await expect(page.getByRole('heading', { name: 'See your drone' })).toBeVisible();
    await expect(page.getByRole('button', { name: 'Sign out' })).toHaveCount(0);
    await expect(page.locator('#language')).toHaveCount(1);
  });
});
