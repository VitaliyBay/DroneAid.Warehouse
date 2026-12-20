import { expect, test } from '@playwright/test';

test.describe('Web proxy', () => {
  for (const path of ['/health', '/health/live', '/health/ready']) {
    test(`${path} is not served to the outside (and never answers with the web page)`, async ({ request }) => {
      // The health endpoints belong to the API container's network. Without an explicit rule the web server's
      // single-page fallback would answer 200 with index.html, which a monitor would read as "healthy".
      const response = await request.get(path);

      expect(response.status()).toBe(404);
      expect(response.headers()['content-type'] ?? '').not.toContain('text/html');
    });
  }

  test('an unknown API route is answered by the API, not by the web page', async ({ request }) => {
    const response = await request.get('/api/does-not-exist');

    expect(response.status()).toBe(404);
    expect(response.headers()['content-type'] ?? '').not.toContain('text/html');
  });

  test('a page route of the app still serves the app', async ({ request }) => {
    const response = await request.get('/drones');

    expect(response.status()).toBe(200);
    expect(response.headers()['content-type']).toContain('text/html');
  });
});
