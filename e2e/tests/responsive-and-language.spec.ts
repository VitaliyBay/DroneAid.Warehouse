import { expect, test } from '@playwright/test';

import { createDroneViaApi, hasHorizontalScroll } from './support';

const VIEWPORTS = [
  { name: 'phone', width: 375, height: 812 },
  { name: 'tablet', width: 768, height: 1024 },
  { name: 'laptop', width: 1366, height: 768 },
  { name: 'desktop', width: 1920, height: 1080 }
];

test.describe('Responsive layout', () => {
  for (const viewport of VIEWPORTS) {
    test(`list and detail pages fit a ${viewport.name} (${viewport.width}px)`, async ({ page, request }) => {
      await page.setViewportSize({ width: viewport.width, height: viewport.height });
      const drone = await createDroneViaApi(request, 'Digital');

      await page.goto('/drones');
      await expect(page.locator('.drone').first()).toBeVisible();
      expect(await hasHorizontalScroll(page)).toBe(false);

      await page.goto(`/drones/${drone.id}`);
      await expect(page.getByRole('heading', { name: 'Details', level: 2 })).toBeVisible();
      expect(await hasHorizontalScroll(page)).toBe(false);
    });
  }

  // 360px is the CSS width of common Android phones (for example the Galaxy S25).
  for (const width of [320, 360, 768, 1366]) {
    test(`section buttons stay inside their card in every language (${width}px)`, async ({ page, request }) => {
      await page.setViewportSize({ width, height: 800 });
      const drone = await createDroneViaApi(request, 'Analog');
      await page.goto(`/drones/${drone.id}`);
      await expect(page.locator('#issues-title button')).toBeVisible();

      for (const language of ['en', 'uk', 'es', 'ca']) {
        await page.locator('#language').selectOption(language);
        await expect(page.locator('html')).toHaveAttribute('lang', language);
        const outside = await page.locator('.da-card h2 button').evaluateAll((buttons) =>
          buttons
            .filter((button) => {
              const card = button.closest('.da-card')!;
              const padding = parseFloat(getComputedStyle(card).paddingRight);
              return button.getBoundingClientRect().right > card.getBoundingClientRect().right - padding + 1;
            })
            .map((button) => button.textContent)
        );
        expect(outside, language).toEqual([]);
      }
    });
  }

  for (const viewport of VIEWPORTS) {
    test(`the add-drone form and components editor fit a ${viewport.name} (${viewport.width}px)`, async ({ page }) => {
      await page.setViewportSize({ width: viewport.width, height: viewport.height });

      await page.goto('/drones/new');
      await page.getByRole('button', { name: /^Digital/ }).click();

      await expect(page.locator('app-components-editor')).toBeVisible();
      expect(await hasHorizontalScroll(page)).toBe(false);
    });
  }

  for (const viewport of [{ name: 'small phone', width: 320, height: 700 }, ...VIEWPORTS]) {
    test(`the order list fits a ${viewport.name} in every language (${viewport.width}px)`, async ({ page, request }) => {
      await page.setViewportSize({ width: viewport.width, height: viewport.height });
      await createDroneViaApi(request, 'Digital');

      await page.goto('/drones/order-list');
      await expect(page.getByRole('table')).toBeVisible();
      for (const language of ['en', 'uk', 'es', 'ca']) {
        await page.locator('#language').selectOption(language);
        await expect(page.locator('html')).toHaveAttribute('lang', language);
        expect(await hasHorizontalScroll(page), language).toBe(false);
      }
    });
  }

  for (const viewport of VIEWPORTS) {
    test(`the status tiles use the space of a ${viewport.name} (${viewport.width}px)`, async ({ page }) => {
      await page.setViewportSize({ width: viewport.width, height: viewport.height });

      await page.goto('/drones');
      const tiles = page.locator('.summary .stat');
      await expect(tiles.first()).toBeVisible();

      const tops = await tiles.evaluateAll((elements) =>
        new Set(elements.map((element) => Math.round(element.getBoundingClientRect().top))).size
      );
      // Eight statuses. Phone: two columns, from tablet up: two rows of four.
      expect(tops).toBe(viewport.width >= 640 ? 2 : 4);

      for (const language of ['en', 'uk', 'es', 'ca']) {
        await page.locator('#language').selectOption(language);
        await expect(page.locator('html')).toHaveAttribute('lang', language);
        const cut = await tiles.evaluateAll((elements) =>
          elements.filter((element) => element.scrollWidth > element.clientWidth).map((element) => element.textContent)
        );
        expect(cut, language).toEqual([]);
      }
    });
  }
});

test.describe('Language', () => {
  test('switches the whole screen to Spanish', async ({ page, request }) => {
    const drone = await createDroneViaApi(request, 'Analog');
    await page.goto(`/drones/${drone.id}`);
    await expect(page.getByRole('heading', { name: 'Details', level: 2 })).toBeVisible();

    await page.locator('#language').selectOption('es');

    await expect(page.getByRole('heading', { name: 'Detalles', level: 2 })).toBeVisible();
    await expect(page.locator('html')).toHaveAttribute('lang', 'es');
  });

  test('remembers the chosen language after a reload', async ({ page }) => {
    await page.goto('/drones');

    await page.locator('#language').selectOption('uk');
    await page.reload();

    await expect(page.locator('html')).toHaveAttribute('lang', 'uk');
    await expect(page.locator('#language')).toHaveValue('uk');
  });
});
