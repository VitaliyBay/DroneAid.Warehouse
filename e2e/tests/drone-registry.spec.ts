import { expect, Page, test } from '@playwright/test';

import { createDroneViaApi } from './support';

/** A six-digit number that is unlikely to collide with drones from earlier runs. */
function uniqueNumber(): string {
  return String(100000 + Math.floor(Math.random() * 899999));
}

async function addDroneThroughForm(page: Page, number: string, nickname: string, type: 'Analog' | 'Digital') {
  await page.goto('/drones/new');
  await page.locator('#code').fill(number);
  await page.locator('#nickname').fill(nickname);
  await page.getByRole('button', { name: new RegExp(`^${type}`) }).click();
}

test.describe('Drone registry', () => {
  test('creates a Digital drone with the default components and opens its detail page', async ({ page }) => {
    const number = uniqueNumber();
    const code = `DABCN${number}`;
    await addDroneThroughForm(page, number, 'Falcon', 'Digital');
    await expect(page.locator('.code-prefix')).toHaveText('DABCN');

    await expect(page.locator('select[id^="cn-"]').first()).toBeVisible();
    const names = await page.locator('select[id^="cn-"]').evaluateAll((selects) =>
      selects.map((select) => (select as HTMLSelectElement).value)
    );
    expect(names).toEqual(expect.arrayContaining(['Frame', 'Digital video unit', 'Receiver', 'Antenna', 'Servo']));
    expect(names).not.toContain('Analog camera');
    expect(names).not.toContain('Fasteners');
    expect(names).not.toContain('MMCX to SMA adapter cable');

    // The name is picked from a list; another name from the list can be chosen instead.
    await page.locator('#cn-0').selectOption('Battery');
    await expect(page.locator('#cn-0')).toHaveValue('Battery');

    await page.getByRole('button', { name: 'Save drone' }).click();

    await expect(page).toHaveURL(/\/drones\/[0-9a-f-]{36}$/);
    await expect(page.getByRole('heading', { name: 'Falcon', level: 1 })).toBeVisible();
    await expect(page.getByText(code, { exact: true }).first()).toBeVisible();
  });

  test('shows the invoice models on the detail page', async ({ page, request }) => {
    const drone = await createDroneViaApi(request, 'Digital');

    await page.goto(`/drones/${drone.id}`);

    await page.getByRole('button', { name: /^Show all/ }).click();

    await expect(page.getByText('Walksnail Avatar GT Kit').first()).toBeVisible();
    await expect(page.getByText(/Radiomaster BR4/).first()).toBeVisible();
    await expect(page.getByText(/Maple Wireless/).first()).toBeVisible();
  });

  test('rejects a duplicate drone code with a clear message', async ({ page, request }) => {
    const number = uniqueNumber();
    const created = await request.post('/api/drones', { data: { code: `DABCN${number}`, nickname: `Dup ${number}`, type: 'Analog' } });
    expect(created.ok()).toBeTruthy();

    await addDroneThroughForm(page, number, 'Copy', 'Analog');
    await page.getByRole('button', { name: 'Save drone' }).click();

    await expect(page.getByRole('alert')).toContainText('already exists');
    await expect(page).toHaveURL(/\/drones\/new$/);
  });

  test('suggests the next sequential number, which can be changed', async ({ page }) => {
    // The answer is fixed here because parallel tests keep adding drones; the API tests cover the calculation.
    await page.route('**/api/drones/next-code', (route) => route.fulfill({ json: { code: 'DABCN0022' } }));
    await page.goto('/drones/new');
    await expect(page.locator('#code')).toHaveValue('0022');
    await expect(page.locator('#code-hint')).toContainText('DABCN0022');

    await page.locator('#code').fill('30');
    await expect(page.locator('#code-hint')).toContainText('DABCN0030');
  });

  test('completes a short number with the DABCN prefix and zeros', async ({ page }) => {
    await page.goto('/drones/new');
    await page.locator('#code').fill('.21');
    await expect(page.locator('#code')).toHaveValue('21');
    await expect(page.getByText('DABCN0021')).toBeVisible();
  });

  test('offers the known models for a component and lets the user type another note', async ({ page }) => {
    await page.goto('/drones/new');
    await page.getByRole('button', { name: /^Digital/ }).click();
    await expect(page.locator('select[id^="cn-"]').first()).toBeVisible();

    // The default Receiver row: its model is chosen from a list.
    const names = await page.locator('select[id^="cn-"]').evaluateAll((selects) =>
      selects.map((select) => (select as HTMLSelectElement).value)
    );
    const index = names.indexOf('Receiver');
    expect(index).toBeGreaterThanOrEqual(0);
    const model = page.locator(`#cd-${index}`);
    await expect(model).toHaveValue(/BR4/);
    const options = await model.locator('option').allTextContents();
    expect(options.some((text) => text.includes('ELRS915'))).toBeTruthy();
    expect(options[0]).toBe('No model or note');

    await model.selectOption({ label: 'Other (type a note)' });
    await page.locator(`#cd-${index}`).fill('Spare receiver');
    await expect(page.locator(`#cd-${index}`)).toHaveValue('Spare receiver');
  });

  test('lets the user type a component name that is not in the list', async ({ page }) => {
    await page.goto('/drones/new');
    await page.getByRole('button', { name: /^Analog/ }).click();
    await expect(page.locator('select[id^="cn-"]').first()).toBeVisible();
    await page.locator('#cn-0').selectOption({ label: 'Other (type a name)' });
    await page.locator('#cn-0').fill('Gimbal');
    await expect(page.locator('#cn-0')).toHaveValue('Gimbal');
  });

  test('requires a type', async ({ page }) => {
    await page.goto('/drones/new');
    await page.getByRole('button', { name: 'Save drone' }).click();

    await expect(page.locator('form .da-error').first()).toBeVisible();
    await expect(page).toHaveURL(/\/drones\/new$/);
  });

  test('finds a drone by nickname and narrows the list with filters', async ({ page, request }) => {
    const nickname = `Searchable${Date.now().toString(36)}`;
    await createDroneViaApi(request, 'Analog', nickname);
    await page.goto('/drones');

    await page.locator('#search').fill(nickname.toLowerCase());
    await expect(page.locator('.drone')).toHaveCount(1);
    await expect(page.locator('.drone').first()).toContainText(nickname);

    await page.getByRole('group', { name: 'Type' }).getByRole('button', { name: 'Digital' }).click();
    await expect(page.getByText('No drones match')).toBeVisible();

    await page.getByRole('button', { name: 'Clear filters' }).first().click();
    await expect(page.locator('#search')).toHaveValue('');
    await expect(page.locator('.drone').first()).toBeVisible();
    await expect(page.getByText('No drones match')).toHaveCount(0);
  });

  test('changes the status of a drone from the edit page', async ({ page, request }) => {
    const drone = await createDroneViaApi(request, 'Analog');

    await page.goto(`/drones/${drone.id}/edit`);
    await page.locator('#status').selectOption('NeedsRepair');
    await page.getByRole('button', { name: 'Save changes' }).click();

    await expect(page).toHaveURL(new RegExp(`/drones/${drone.id}$`));
    await expect(page.locator('.head-row .da-status')).toContainText('Needs repair');
  });

  test('a drone gets its nickname when it is assembled', async ({ page }) => {
    const number = uniqueNumber();
    const code = `DABCN${number}`;
    await page.goto('/drones/new');
    await page.locator('#code').fill(number);
    await page.locator('#status').selectOption('ToAssemble');
    await page.getByRole('button', { name: /^Analog/ }).click();
    await expect(page.locator('select[id^="cn-"]').first()).toBeVisible();
    await page.getByRole('button', { name: 'Save drone' }).click();

    // Without a nickname the code is the title, shown once.
    await expect(page.getByRole('heading', { name: code, level: 1 })).toBeVisible();
    await expect(page.locator('.head-code')).toHaveCount(0);
    await expect(page.getByText('No nickname yet')).toBeVisible();
    await page.goto('/drones');
    await page.locator('#search').fill(code);
    await expect(page.locator('.drone')).toHaveCount(1);
    await expect(page.locator('.drone h3')).toHaveText(code);
    await page.locator('.drone').click();

    await page.getByRole('link', { name: /Edit drone/ }).click();
    await expect(page.locator('#status')).toHaveValue('ToAssemble');
    await page.locator('#status').selectOption('Assembled');
    await expect(page.locator('#nickname-error')).toBeVisible();
    await page.getByRole('button', { name: 'Save changes' }).click();
    await expect(page).toHaveURL(/\/edit$/);
    await page.locator('#nickname').fill('Falcon');
    await page.getByRole('button', { name: 'Save changes' }).click();

    await expect(page.getByRole('heading', { name: 'Falcon', level: 1 })).toBeVisible();
    await expect(page.locator('.head-code')).toHaveText(code);
  });

  test('offers the workflow statuses in order and a new drone starts as To order', async ({ page, request }) => {
    const drone = await createDroneViaApi(request, 'Analog');

    await page.goto(`/drones/${drone.id}`);
    await expect(page.locator('.head-row .da-status')).toContainText('To order');

    await page.goto(`/drones/${drone.id}/edit`);
    const options = await page.locator('#status option').allTextContents();
    expect(options).toEqual([
      'To order',
      'To assemble',
      'Assembled',
      'In testing',
      'Needs repair',
      'Awaiting shipment',
      'Shipped',
      'Delivered'
    ]);
  });

  test('shows how many drones the status and type filters match', async ({ page, request }) => {
    await createDroneViaApi(request, 'Analog');
    await page.goto('/drones');

    // Other tests add drones at the same time, so the counts are compared with what the page shows
    // at that moment, not with a number remembered earlier.
    const analogChip = page.locator('.filter-group').nth(1).getByRole('button', { name: /^Analog/ });
    await expect(analogChip.locator('.chip-count')).toHaveText(/^\d+$/);
    expect(Number(await analogChip.locator('.chip-count').textContent())).toBeGreaterThan(0);
    await expect(page.getByTestId('filter-result')).toHaveCount(0);

    await analogChip.click();
    await expect(page.getByTestId('filter-result')).toContainText(/Showing \d+ of \d+/);
    const shown = Number((await page.getByTestId('filter-result').textContent())!.match(/Showing (\d+) of/)![1]);
    expect(shown).toBeGreaterThan(0);
    await expect(page.locator('.drone')).toHaveCount(shown);

    await page.locator('.filter-group').first().getByRole('button', { name: /^Delivered/ }).click();
    await expect(page.getByTestId('filter-result')).toContainText(/Showing \d+ of/);
    const delivered = Number((await page.getByTestId('filter-result').textContent())!.match(/Showing (\d+) of/)![1]);
    await expect(page.locator('.drone')).toHaveCount(delivered);
  });

  test('edits the code and nickname of a drone', async ({ page, request }) => {
    const drone = await createDroneViaApi(request, 'Analog', 'Old name');
    const newCode = `${drone.code}-B`;

    await page.goto(`/drones/${drone.id}/edit`);
    await expect(page.locator('#code')).toHaveValue(drone.code);
    await page.locator('#code').fill(newCode);
    await page.locator('#nickname').fill('New name');
    await page.getByRole('button', { name: 'Save changes' }).click();

    await expect(page).toHaveURL(new RegExp(`/drones/${drone.id}$`));
    await expect(page.getByRole('heading', { name: 'New name', level: 1 })).toBeVisible();
    await expect(page.getByText(newCode, { exact: true }).first()).toBeVisible();
  });

  test('refuses to change a code to one that another drone has', async ({ page, request }) => {
    const first = await createDroneViaApi(request, 'Analog');
    const second = await createDroneViaApi(request, 'Analog');

    await page.goto(`/drones/${second.id}/edit`);
    await page.locator('#code').fill(first.code);
    await page.getByRole('button', { name: 'Save changes' }).click();

    await expect(page.getByRole('alert')).toContainText('already exists');
    await expect(page).toHaveURL(/\/edit$/);
  });

  test('warns, without blocking, when a nickname is already used', async ({ page, request }) => {
    const nickname = `Twin${Date.now().toString(36)}`;
    await createDroneViaApi(request, 'Analog', nickname);

    await page.goto('/drones/new');
    await page.locator('#nickname').fill(nickname.toLowerCase());

    await expect(page.getByText('Another drone already uses this nickname')).toBeVisible();
    await page.locator('#nickname').fill(`${nickname}-different`);
    await expect(page.getByText('Another drone already uses this nickname')).toHaveCount(0);
  });

  test('goes back to the list when adding a drone is cancelled', async ({ page }) => {
    await page.goto('/drones/new');
    await page.locator('#nickname').fill('Never saved');
    await page.getByRole('link', { name: 'Cancel' }).click();

    await expect(page).toHaveURL(/\/drones$/);
    await expect(page.getByText('Never saved')).toHaveCount(0);
  });

  test('finds a drone by part of its code', async ({ page, request }) => {
    const drone = await createDroneViaApi(request, 'Digital');
    await page.goto('/drones');

    await page.locator('#search').fill(drone.code.slice(4).toLowerCase());

    await expect(page.locator('.drone').filter({ hasText: drone.code })).toBeVisible();
  });

  test('narrows the list to one status with the status filter', async ({ page, request }) => {
    const drone = await createDroneViaApi(request, 'Analog');
    const update = await request.put(`/api/drones/${drone.id}`, {
      data: { code: drone.code, nickname: drone.nickname, type: 'Analog', status: 'Delivered' }
    });
    expect(update.ok()).toBeTruthy();
    await page.goto('/drones');

    await page.getByRole('group', { name: 'Status' }).getByRole('button', { name: /^Delivered/ }).click();

    await expect(page.locator('.drone').filter({ hasText: drone.code })).toBeVisible();
    await expect(page.locator('.drone .da-status').first()).toContainText('Delivered');
    await expect(page.locator('.drone .da-status').filter({ hasNotText: 'Delivered' })).toHaveCount(0);
  });

  test('edits the components of a drone on its detail page', async ({ page, request }) => {
    const drone = await createDroneViaApi(request, 'Analog');
    const before = (await (await request.get(`/api/drones/${drone.id}`)).json()) as { components: { name: string }[] };
    await page.goto(`/drones/${drone.id}`);

    const section = page.locator('section[aria-labelledby="components-title"]');
    await section.getByRole('button', { name: /Edit/ }).click();
    await page.locator('#cq-0').fill('3');
    await page.getByRole('button', { name: 'Remove component 2' }).click();
    await page.getByRole('button', { name: 'Save components' }).click();

    await expect(section.getByRole('button', { name: 'Save components' })).toHaveCount(0);
    const after = (await (await request.get(`/api/drones/${drone.id}`)).json()) as {
      components: { quantity: number }[];
    };
    expect(after.components).toHaveLength(before.components.length - 1);
    expect(after.components[0].quantity).toBe(3);
  });

  test('replaces the components with the new type defaults when the type changes and the user agrees', async ({
    page,
    request
  }) => {
    const drone = await createDroneViaApi(request, 'Analog');
    await page.goto(`/drones/${drone.id}/edit`);
    await page.getByRole('button', { name: /^Digital/ }).click();
    page.once('dialog', async (dialog) => {
      expect(dialog.message()).toContain('Digital');
      await dialog.accept();
    });
    await page.getByRole('button', { name: 'Save changes' }).click();

    await expect(page).toHaveURL(new RegExp(`/drones/${drone.id}$`));
    const detail = (await (await request.get(`/api/drones/${drone.id}`)).json()) as {
      type: string;
      components: { name: string }[];
    };
    expect(detail.type).toBe('Digital');
    expect(detail.components.map((item) => item.name)).toEqual(expect.arrayContaining(['Digital video unit', 'Servo']));
    expect(detail.components.map((item) => item.name)).not.toContain('Analog camera');
  });

  test('keeps the components when the type changes and the user declines the defaults', async ({ page, request }) => {
    const drone = await createDroneViaApi(request, 'Analog');
    await page.goto(`/drones/${drone.id}/edit`);
    await page.getByRole('button', { name: /^Digital/ }).click();
    page.once('dialog', (dialog) => void dialog.dismiss());
    await page.getByRole('button', { name: 'Save changes' }).click();

    await expect(page).toHaveURL(new RegExp(`/drones/${drone.id}$`));
    const detail = (await (await request.get(`/api/drones/${drone.id}`)).json()) as {
      type: string;
      components: { name: string }[];
    };
    expect(detail.type).toBe('Digital');
    expect(detail.components.map((item) => item.name)).toContain('Analog camera');
  });

  test('removes a flight-test video link', async ({ page, request }) => {
    const drone = await createDroneViaApi(request, 'Digital');
    const added = await request.post(`/api/drones/${drone.id}/videos`, {
      data: { url: 'https://example.com/remove-me', label: 'Remove me', testedOn: null }
    });
    expect(added.ok()).toBeTruthy();
    await page.goto(`/drones/${drone.id}`);
    await expect(page.getByRole('link', { name: /Remove me/ })).toBeVisible();

    await page.getByRole('button', { name: /Edit video link Remove me/ }).click();
    page.once('dialog', (dialog) => void dialog.accept());
    await page.getByRole('button', { name: 'Remove link' }).click();

    await expect(page.getByRole('link', { name: /Remove me/ })).toHaveCount(0);
    await expect(page.getByText('No videos yet.')).toBeVisible();
  });

  test('reports an issue and resolves it', async ({ page, request }) => {
    const drone = await createDroneViaApi(request, 'Analog');
    await page.goto(`/drones/${drone.id}`);

    await page.getByRole('button', { name: /Report issue/ }).click();
    await page.locator('#issue-title').fill('Motor makes noise');
    await page.locator('#issue-component').fill('Motor');
    await page.getByRole('button', { name: 'Save issue' }).click();

    await expect(page.getByText('Motor makes noise')).toBeVisible();
    await expect(page.locator('.issue').filter({ hasText: 'Motor makes noise' })).toContainText('Open');

    await page.getByRole('button', { name: /Edit.*resolve|Edit/ }).last().click();
    await page.locator('#issue-status').selectOption('Resolved');
    await page.getByRole('button', { name: 'Save issue' }).click();

    await expect(page.locator('.issue').filter({ hasText: 'Motor makes noise' })).toContainText('Resolved');
  });

  test('shows details and flight videos above the components, without a diagram', async ({ page, request }) => {
    const drone = await createDroneViaApi(request, 'Digital');
    await page.goto(`/drones/${drone.id}`);

    const details = page.getByRole('heading', { name: 'Details', level: 2 });
    const videos = page.getByRole('heading', { name: /Flight test videos/, level: 2 });
    const components = page.getByRole('heading', { name: /^Components/, level: 2 });
    await expect(components).toBeVisible();
    const top = async (heading: typeof details) => (await heading.boundingBox())!.y;
    expect(await top(details)).toBeLessThan(await top(components));
    expect(await top(videos)).toBeLessThan(await top(components));
    await expect(page.locator('app-drone-diagram')).toHaveCount(0);
  });

  test('adds a flight-test video link that opens in a new tab', async ({ page, request }) => {
    const drone = await createDroneViaApi(request, 'Digital');
    await page.goto(`/drones/${drone.id}`);

    await page.getByRole('button', { name: /Add link/ }).click();
    await page.locator('#video-url').fill('https://example.com/flight-1');
    await page.locator('#video-label').fill('First flight');
    await page.getByRole('button', { name: 'Save link' }).click();

    const link = page.getByRole('link', { name: /First flight/ });
    await expect(link).toHaveAttribute('href', 'https://example.com/flight-1');
    await expect(link).toHaveAttribute('target', '_blank');
  });

  test('refuses a video link that is not https', async ({ page, request }) => {
    const drone = await createDroneViaApi(request, 'Digital');
    await page.goto(`/drones/${drone.id}`);

    await page.getByRole('button', { name: /Add link/ }).click();
    await page.locator('#video-url').fill('http://example.com/insecure');
    await page.getByRole('button', { name: 'Save link' }).click();

    await expect(page.getByText('Enter a valid link that starts with https://.')).toBeVisible();
  });
});
