import { APIRequestContext, expect, Page } from '@playwright/test';

/** The first administrator of the stack under test (scripts/run-e2e.ps1 creates it from the same variables). */
export const ADMIN_USER = {
  userName: process.env['ADMIN_USERNAME'] ?? 'e2e-admin',
  password: process.env['ADMIN_PASSWORD'] ?? 'e2e-disposable-admin-password'
};

/** Where global-setup.ts saves the signed-in browser state. */
export const STORAGE_STATE = '.auth/admin.json';

/** An empty browser state: the visitor has not signed in. Use with `test.use({ storageState: SIGNED_OUT })`. */
export const SIGNED_OUT = { cookies: [], origins: [] };

/** A short unique suffix so parallel and repeated runs never collide on drone codes. */
export function uniqueCode(prefix = 'E2E'): string {
  return `${prefix}-${Date.now().toString(36)}-${Math.random().toString(36).slice(2, 6)}`.toUpperCase();
}

/** Signs in through the real login form (the test must start signed out). */
export async function login(page: Page): Promise<void> {
  await page.goto('/login');
  await page.locator('#userName').fill(ADMIN_USER.userName);
  await page.locator('#password').fill(ADMIN_USER.password);
  await page.getByRole('button', { name: 'Sign in' }).click();
  await expect(page).toHaveURL(/\/drones$/);
}

export interface CreatedDrone {
  id: string;
  code: string;
  nickname: string;
}

/** Creates a drone straight through the API (fast set-up). */
export async function createDroneViaApi(
  request: APIRequestContext,
  type: 'Analog' | 'Digital',
  nickname = 'E2E drone',
  components?: { name: string; detail: string | null; quantity: number }[]
): Promise<CreatedDrone> {
  const code = uniqueCode();
  const response = await request.post('/api/drones', { data: { code, nickname, type, components } });
  expect(response.status(), await response.text()).toBe(201);
  const body = (await response.json()) as { id: string };
  return { id: body.id, code, nickname };
}

/** True when the page scrolls sideways, which means the layout does not fit the viewport. */
export async function hasHorizontalScroll(page: Page): Promise<boolean> {
  return page.evaluate(() => document.documentElement.scrollWidth > document.documentElement.clientWidth);
}
