import { request, type FullConfig } from '@playwright/test';

import { ADMIN_USER, STORAGE_STATE } from './tests/support';

/**
 * Signs in once as the administrator of the stack and saves the browser state (the session cookie), which every
 * test starts from. Tests about signing in use an empty state instead (see authentication.spec.ts).
 */
export default async function globalSetup(config: FullConfig): Promise<void> {
  const baseURL = config.projects[0].use.baseURL;
  const context = await request.newContext({ baseURL, extraHTTPHeaders: { 'X-Requested-With': 'DroneAid' } });
  const response = await context.post('/api/auth/login', { data: ADMIN_USER });
  if (!response.ok()) {
    throw new Error(
      `Signing in as "${ADMIN_USER.userName}" failed with ${response.status()}. ` +
        'Start the stack with ADMIN_USERNAME/ADMIN_PASSWORD set and use the same values here (scripts/run-e2e.ps1 does).'
    );
  }
  await context.storageState({ path: STORAGE_STATE });
  await context.dispose();
}
