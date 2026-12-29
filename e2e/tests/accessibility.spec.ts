import AxeBuilder from '@axe-core/playwright';
import { expect, Page, test } from '@playwright/test';

import { createDroneViaApi, SIGNED_OUT } from './support';

/** WCAG 2.2 level A and AA (the standard the app is checked against, see docs/features/accessibility.md). */
const WCAG = ['wcag2a', 'wcag2aa', 'wcag21a', 'wcag21aa', 'wcag22aa'];

const VIEWPORTS = [
  { name: 'phone', width: 375, height: 812 },
  { name: 'desktop', width: 1366, height: 768 }
];

async function expectNoViolations(page: Page): Promise<void> {
  // From the top of the page: axe measures only the visible part of a button that is scrolled under the sticky app bar,
  // and reports it as too small. Elements further down are still checked.
  await page.evaluate(() => window.scrollTo({ top: 0, behavior: 'instant' }));
  const results = await new AxeBuilder({ page }).withTags(WCAG).analyze();
  const summary = results.violations.map(
    (violation) =>
      `${violation.id} (${violation.impact}): ${violation.help}\n` +
      violation.nodes.slice(0, 4).map((node) => `    ${node.target.join(' ')}`).join('\n')
  );
  expect(summary, `Accessibility violations:\n${summary.join('\n')}`).toEqual([]);
}

for (const viewport of VIEWPORTS) {
  test.describe(`Accessibility (axe) on a ${viewport.name}`, () => {
    test.beforeEach(async ({ page }) => {
      await page.setViewportSize({ width: viewport.width, height: viewport.height });
    });

    test.describe('signed out', () => {
      test.use({ storageState: SIGNED_OUT });

      test('sign-in page', async ({ page }) => {
        await page.goto('/login');
        await expect(page.locator('#userName')).toBeVisible();
        await expectNoViolations(page);
      });

      test('sign-in page with an error', async ({ page }) => {
        await page.goto('/login');
        await page.locator('#userName').fill('nobody');
        await page.locator('#password').fill('wrong-password');
        await page.getByRole('button', { name: 'Sign in' }).click();
        await expect(page.getByRole('alert')).toBeVisible();
        await expectNoViolations(page);
      });
    });

    test('drone list', async ({ page, request }) => {
      await createDroneViaApi(request, 'Digital');
      await page.goto('/drones');
      await expect(page.locator('.drone').first()).toBeVisible();
      await expectNoViolations(page);
    });

    test('drone list with a filter and no results', async ({ page }) => {
      await page.goto('/drones');
      await page.getByPlaceholder(/search/i).fill('zzzz-no-such-drone');
      await expect(page.locator('.drone')).toHaveCount(0);
      await expectNoViolations(page);
    });

    test('drone detail with an issue and a video', async ({ page, request }) => {
      const drone = await createDroneViaApi(request, 'Analog');
      await request.post(`/api/drones/${drone.id}/issues`, {
        data: { title: 'Loose motor', description: 'Vibration', status: 'Open' }
      });
      await request.post(`/api/drones/${drone.id}/videos`, {
        data: { title: 'First flight', url: 'https://example.com/video' }
      });
      await page.goto(`/drones/${drone.id}`);
      await expect(page.getByRole('heading', { name: 'Details', level: 2 })).toBeVisible();
      await expectNoViolations(page);
    });

    test('order list', async ({ page, request }) => {
      await createDroneViaApi(request, 'Digital');
      await createDroneViaApi(request, 'Digital', 'No parts', []);
      await page.goto('/drones/order-list');
      await expect(page.getByRole('table')).toBeVisible();
      await expectNoViolations(page);
    });

    test('add-drone form with the components editor', async ({ page }) => {
      await page.goto('/drones/new');
      await page.getByRole('button', { name: /^Digital/ }).click();
      await expect(page.locator('app-components-editor')).toBeVisible();
      await expectNoViolations(page);
    });

    test('add-drone form with validation errors', async ({ page }) => {
      await page.goto('/drones/new');
      await page.locator('#status').selectOption('Assembled');
      await page.getByRole('button', { name: 'Save drone' }).click();
      await expect(page.locator('#nickname-error')).toBeVisible();
      await expectNoViolations(page);
    });

    test('code scanner dialog', async ({ page }) => {
      await page.goto('/drones');
      await page.getByRole('button', { name: 'Scan code' }).click();
      const dialog = page.getByRole('dialog', { name: 'Scan drone code' });
      await expect(dialog).toBeVisible();
      await expect(dialog.locator('video')).toBeVisible();
      await expectNoViolations(page);
    });

    test('accounts with the editor and a temporary password open', async ({ page }) => {
      await page.goto('/accounts');
      await page.getByRole('button', { name: 'Add an account' }).click();
      await page.locator('#new-userName').fill(`axe-${Date.now().toString(36)}`);
      await page.getByRole('button', { name: 'Create account' }).click();
      await expect(page.getByTestId('temporary-password')).toBeVisible();
      await page.getByRole('button', { name: /^Edit the account / }).first().click();
      await expect(page.getByRole('group', { name: 'Permissions' })).toBeVisible();
      await expectNoViolations(page);
    });

    test('donor links on the drone detail, and the donor page before and after the passcode', async ({ page, request, browser }) => {
      const drone = await createDroneViaApi(request, 'Digital');
      await request.post(`/api/drones/${drone.id}/videos`, { data: { url: 'https://example.com/video', label: 'Flight' } });
      await page.goto(`/drones/${drone.id}`);
      await page.getByRole('button', { name: 'Create a link' }).click();
      await page.getByLabel('Passcode (optional)').fill('axe-passcode');
      await page.getByRole('button', { name: 'Create link' }).click();
      await expect(page.getByTestId('donor-link-url')).toBeVisible();
      await expectNoViolations(page);

      const path = new URL((await page.getByTestId('donor-link-url').textContent())!.trim()).pathname;
      const donor = await browser.newContext({ storageState: SIGNED_OUT, viewport: { width: viewport.width, height: viewport.height } });
      const view = await donor.newPage();
      await view.goto(path);
      await expect(view.getByLabel('Passcode')).toBeVisible();
      await expectNoViolations(view);
      await view.getByLabel('Passcode').fill('axe-passcode');
      await view.getByRole('button', { name: 'Open' }).click();
      await expect(view.getByRole('heading', { level: 1 })).toBeVisible();
      await expectNoViolations(view);
      await donor.close();
    });

    test('change password with a field error', async ({ page }) => {
      await page.goto('/change-password');
      await page.getByRole('button', { name: 'Change password' }).last().click();
      await expect(page.locator('#currentPassword-error')).toBeVisible();
      await expectNoViolations(page);
    });
  });
}

for (const language of ['uk', 'es', 'ca']) {
  test(`drone list in ${language} (contrast and labels do not depend on the language)`, async ({ page, request }) => {
    await createDroneViaApi(request, 'Digital');
    await page.goto('/drones');
    await page.locator('#language').selectOption(language);
    await expect(page.locator('html')).toHaveAttribute('lang', language);
    await expectNoViolations(page);
  });
}

test.describe('Keyboard and screen reader support', () => {
    test('every page has its own title, in the chosen language', async ({ page, request }) => {
    const drone = await createDroneViaApi(request, 'Digital');

    await page.goto('/drones');
    await expect(page).toHaveTitle('Our drones – DroneAid Barcelona');
    await page.goto('/drones/new');
    await expect(page).toHaveTitle('Add a drone – DroneAid Barcelona');
    await page.goto(`/drones/${drone.id}`);
    await expect(page).toHaveTitle('Drone – DroneAid Barcelona');
    await page.goto(`/drones/${drone.id}/edit`);
    await expect(page).toHaveTitle('Edit drone – DroneAid Barcelona');

    await page.goto('/drones');
    await page.locator('#language').selectOption('es');
    await expect(page).toHaveTitle('Nuestros drones – DroneAid Barcelona');
  });

  test('the skip link is the first stop and moves the focus to the page content', async ({ page }) => {
    await page.goto('/drones');
    await page.keyboard.press('Tab');
    const skip = page.getByRole('link', { name: 'Skip to main content' });
    await expect(skip).toBeFocused();
    await expect(skip).toBeInViewport();

    await page.keyboard.press('Enter');

    await expect(page.locator('main')).toBeFocused();
  });

  test('the focus moves to the new page after a navigation', async ({ page }) => {
    await page.goto('/drones');
    await page.getByRole('link', { name: 'Add drone' }).click();
    await expect(page).toHaveURL(/\/drones\/new$/);

    await expect(page.locator('main')).toBeFocused();
  });

  test('a field error is announced with its field', async ({ page }) => {
    await page.goto('/drones/new');
    await page.locator('#status').selectOption('Assembled');
    await page.getByRole('button', { name: 'Save drone' }).click();

    const nickname = page.locator('#nickname');
    await expect(nickname).toHaveAttribute('aria-invalid', 'true');
    await expect(nickname).toHaveAttribute('aria-describedby', 'nickname-error');
    await expect(page.locator('#nickname-error')).toBeVisible();
  });

  test('the scanner dialog keeps the focus inside and gives it back when it closes', async ({ page }) => {
    await page.goto('/drones');
    const opener = page.getByRole('button', { name: 'Scan code' });
    await opener.focus();
    await page.keyboard.press('Enter');
    const dialog = page.getByRole('dialog', { name: 'Scan drone code' });
    await expect(dialog).toBeVisible();
    await expect(dialog.getByRole('button', { name: 'Close' })).toBeFocused();

    for (let i = 0; i < 6; i++) {
      await page.keyboard.press('Tab');
      expect(await dialog.evaluate((element) => element.contains(document.activeElement))).toBe(true);
    }
    for (let i = 0; i < 6; i++) {
      await page.keyboard.press('Shift+Tab');
      expect(await dialog.evaluate((element) => element.contains(document.activeElement))).toBe(true);
    }

    await page.keyboard.press('Escape');
    await expect(dialog).toBeHidden();
    await expect(opener).toBeFocused();
  });
});
