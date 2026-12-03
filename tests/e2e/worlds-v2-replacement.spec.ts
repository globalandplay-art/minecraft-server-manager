import { expect, test } from '@playwright/test';
// Real React/Fastify/journals; synthetic world bytes, never Minecraft acceptance.
for (const width of [360, 768, 1440]) {
  test(`replaces and explicitly verifies a synthetic world at ${width}px`, async ({ page, request }, testInfo) => {
    test.skip(Boolean(process.env.LT_TEST_REPLACEMENT_ROLLBACK), 'Dedicated rollback fixture');
    await page.setViewportSize({ width, height: 900 });
    await page.addInitScript(({ theme }) => {
      localStorage.setItem('lt.interface-language.v1', 'en'); localStorage.setItem('lt.appearance.v1', theme);
    }, { theme: width === 768 ? 'dark' : 'light' });
    const serverId = `replace-${width}`, base = `/api/v1/servers/${serverId}/world-library`;
    const before = await request.get(base); expect(before.ok()).toBe(true); const previousId = (await before.json()).data.activeWorldId;
    await page.goto(`/worlds?server=${serverId}`);
    await expect(page.getByText('World management Beta', { exact: true })).toBeVisible();
    await expect(page.getByRole('button', { name: 'Read prepared generation target', exact: true })).toBeDisabled();
    await page.getByRole('tab', { name: 'Import world', exact: true }).click();
    await page.getByRole('button', { name: 'Plan import for this upload', exact: true }).click();
    await page.getByText('Replace current world (confirmation required)', { exact: true }).click();
    await page.getByRole('button', { name: 'Check replacement plan', exact: true }).click();
    await page.getByLabel('Type the current world name to confirm replacement', { exact: true }).fill('world');
    await page.getByRole('combobox', { name: 'Interface language', exact: true }).selectOption('ja');
    await expect(page.getByLabel('置き換える現在のワールド名を入力して確認', { exact: true })).toHaveValue('world');
    await page.getByRole('combobox', { name: '表示言語', exact: true }).selectOption('zh-CN');
    await expect(page.getByLabel('输入当前世界名称确认替换', { exact: true })).toHaveValue('world');
    await page.getByRole('combobox', { name: '界面语言', exact: true }).selectOption('en');
    page.once('dialog', dialog => dialog.accept());
    await page.getByRole('button', { name: 'Confirm world replacement', exact: true }).click();
    const verify = page.getByRole('button', { name: 'Verify saved replacement result', exact: true });
    await expect(verify).toBeVisible({ timeout: 30_000 });
    if (width === 360) {
      await page.getByRole('tab', { name: 'Tasks and history', exact: true }).click();
      await page.evaluate(() => sessionStorage.clear());
      await page.reload();
      await page.getByText('Recent tasks', { exact: true }).click();
      await page.getByRole('button', { name: 'Open world recovery', exact: true }).click();
      await expect(page.getByText('A committed world replacement is ready to verify.')).toBeVisible();
    }
    await expect(page.getByText(/Replacement and the new world identity were verified/)).toHaveCount(0);
    await verify.click();
    await expect(page.getByText(/Replacement and the new world identity were verified/)).toBeVisible({ timeout: 30_000 });
    const after = await request.get(base); expect(after.ok()).toBe(true); const library = (await after.json()).data;
    expect(library.activeWorldId).not.toBe(previousId);
    expect(library.items.find((item: { worldId: string }) => item.worldId === previousId)?.state).toBe('retired');
    expect(await page.evaluate(() => document.documentElement.scrollWidth)).toBeLessThanOrEqual(width + 1);
    await page.screenshot({ path: testInfo.outputPath(`replacement-${width}.png`), fullPage: true });
    await page.getByRole('button', { name: 'Done', exact: true }).click(); await page.reload();
    expect(await page.evaluate(id => sessionStorage.getItem(`lt.pendingWorldReplacement.${id}`), serverId)).toBeNull();
  });
}

for (const width of [360, 768, 1440]) test(`rolls back an interrupted replacement at ${width}px`, async ({ page, request }, testInfo) => {
  test.skip(process.env.LT_TEST_REPLACEMENT_ROLLBACK !== '1', 'Requires dedicated rollback fixture');
  await page.setViewportSize({ width, height: 900 });
  await page.addInitScript(({ theme }) => {
    localStorage.setItem('lt.interface-language.v1', 'en'); localStorage.setItem('lt.appearance.v1', theme);
  }, { theme: width === 768 ? 'dark' : 'light' });
  const serverId = width === 360 ? 'replace-rollback' : `replace-rollback-${width}`;
  const base = `/api/v1/servers/${serverId}/world-library`;
  const before = await request.get(base);
  expect(before.ok()).toBe(true);
  const previousId = (await before.json()).data.activeWorldId;
  await page.goto(`/worlds?server=${serverId}&tab=import`);
  await page.getByRole('button', { name: 'Plan import for this upload', exact: true }).click();
  await page.getByText('Replace current world (confirmation required)', { exact: true }).click();
  await page.getByRole('button', { name: 'Check replacement plan', exact: true }).click();
  await page.getByLabel('Type the current world name to confirm replacement', { exact: true }).fill('world');
  page.once('dialog', dialog => dialog.accept());
  await page.getByRole('button', { name: 'Confirm world replacement', exact: true }).click();
  const inspect = page.getByRole('button', { name: 'Inspect files retained after interruption', exact: true });
  if (width === 360) {
    await expect(inspect).toBeVisible();
    await page.getByRole('tab', { name: 'Tasks and history', exact: true }).click();
    await page.evaluate(() => sessionStorage.clear());
    await page.reload();
    await page.getByText('Recent tasks', { exact: true }).click();
    await page.getByRole('button', { name: 'Open world recovery', exact: true }).click();
    await expect(page.getByText('An interrupted world replacement is available to inspect.')).toBeVisible();
  }
  await inspect.click({ timeout: 30_000 });
  const restore = page.getByRole('button', { name: 'Restore the previous world', exact: true });
  page.once('dialog', dialog => dialog.dismiss());
  await restore.click();
  await expect(restore).toBeVisible();
  if (width === 360) {
    await page.route('**/replacement-rollback', async route => {
      const response = await route.fetch();
      expect(response.status()).toBe(200);
      await route.abort();
    }, { times: 1 });
  }
  page.once('dialog', dialog => dialog.accept());
  await restore.click();
  await expect(page.getByText('The previous world was restored.', { exact: true })).toBeVisible({ timeout: 30_000 });
  if (width !== 360) {
    await expect(page.getByRole('button', { name: 'Done', exact: true })).toBeDisabled();
    await page.getByRole('button', { name: 'Verify the preceding replacement', exact: true }).click();
    await expect(page.getByText('Replacement history was checked.', { exact: true })).toBeVisible();
  }
  const after = await request.get(base);
  expect(after.ok()).toBe(true);
  expect((await after.json()).data.activeWorldId).toBe(previousId);
  await expect.poll(() => page.evaluate(() => document.documentElement.scrollWidth)).toBeLessThanOrEqual(width + 1);
  await page.screenshot({ path: testInfo.outputPath('replacement-rollback.png'), fullPage: true });
  await page.getByRole('button', { name: 'Done', exact: true }).click();
  await page.reload();
  expect(await page.evaluate(id => sessionStorage.getItem(`lt.pendingWorldReplacement.${id}`), serverId)).toBeNull();
});

test('inspects the original world in place after an interruption before the first move', async ({ page, request }) => {
  test.skip(process.env.LT_TEST_REPLACEMENT_ROLLBACK !== 'before-displace', 'Requires interruption before the first move');
  await page.setViewportSize({ width: 360, height: 900 });
  await page.addInitScript(() => localStorage.setItem('lt.interface-language.v1', 'en'));
  const serverId = 'replace-before-displace';
  const before = await request.get(`/api/v1/servers/${serverId}/world-library`);
  expect(before.ok()).toBe(true);
  const previousId = (await before.json()).data.activeWorldId;
  await page.goto(`/worlds?server=${serverId}&tab=import`);
  await page.getByRole('button', { name: 'Plan import for this upload', exact: true }).click();
  await page.getByText('Replace current world (confirmation required)', { exact: true }).click();
  await page.getByRole('button', { name: 'Check replacement plan', exact: true }).click();
  await page.getByLabel('Type the current world name to confirm replacement').fill('world');
  page.once('dialog', dialog => dialog.accept());
  await page.getByRole('button', { name: 'Confirm world replacement', exact: true }).click();
  const inspect = page.getByRole('button', { name: 'Inspect files retained after interruption' });
  await expect(inspect).toBeVisible();
  await page.evaluate(() => sessionStorage.clear());
  await page.reload();
  await expect(page.getByText('An interrupted world replacement is available to inspect.')).toBeVisible();
  const response = page.waitForResponse(result => result.url().endsWith('/replacement-inspection') && result.request().method() === 'POST');
  await inspect.click();
  const inspected = await response;
  expect(inspected.status()).toBe(200);
  expect((await inspected.json()).data).toMatchObject({ state: 'original-in-place', originalWorldId: previousId });
  await expect(page.getByText(/The original world world remains in place.*Recovery is still required/)).toBeVisible();
  await expect(page.getByRole('button', { name: 'Restore the previous world' })).toHaveCount(0);
  await expect.poll(() => page.evaluate(() => document.documentElement.scrollWidth)).toBeLessThanOrEqual(361);
});

test('finds a pending predecessor without browser session data', async ({ page, request }) => {
  test.skip(process.env.LT_TEST_REPLACEMENT_ROLLBACK !== 'rediscover', 'Requires rediscovery fixture');
  const serverId = 'replace-rediscover';
  const endpoint = `/api/v1/servers/${serverId}/world-library/pending-rollback-predecessor`;
  expect((await (await request.get(endpoint)).json()).data?.operationId).toBeTruthy();
  await page.addInitScript(() => localStorage.setItem('lt.interface-language.v1', 'en'));
  await page.goto(`/worlds?server=${serverId}&tab=import`);
  expect(await page.evaluate(id => sessionStorage.getItem(`lt.pendingWorldReplacement.${id}`), serverId)).toBeNull();
  const button = page.getByRole('button', { name: 'Verify the preceding replacement', exact: true });
  await expect(button).toBeVisible();
  expect((await (await request.get(endpoint)).json()).data?.operationId).toBeTruthy();
  await button.click();
  await expect(page.getByText('Replacement history was checked.', { exact: true })).toBeVisible();
  expect((await (await request.get(endpoint)).json()).data).toBeNull();
});

test('restores a legacy backup through the V2 world catalog', async ({ page, request }) => {
  test.skip(process.env.LT_TEST_REPLACEMENT_ROLLBACK !== 'legacy-stage', 'Requires the legacy staging fixture');
  const serverId = 'replace-legacy-stage', base = `/api/v1/servers/${serverId}`;
  await page.addInitScript(() => localStorage.setItem('lt.interface-language.v1', 'en'));
  await page.goto(`/backups?server=${serverId}`);
  const original = (await (await request.get(`${base}/world-library`)).json()).data.activeWorldId;
  await page.getByLabel('Backup note').fill('Legacy restore source');
  await page.getByRole('button', { name: 'Create backup', exact: true }).click();
  await expect(page.getByText('Prepare the restore, then confirm it in Import to preserve world identity and backup history.')).toBeVisible();
  await expect(page.getByText('Direct legacy restore', { exact: true })).toHaveCount(0);
  const history = (await (await request.get(`${base}/backups`)).json()).data;
  expect(history.directRestoreBlocked).toBe(true);
  if (process.env.LT_TEST_LARGE_WORLD === '1') expect(history.items[0].sizeBytes).toBeGreaterThan(512 * 1024 ** 2);
  const direct = await request.get(`${base}/backups/${history.items[0].id}/restore`);
  expect(direct.status()).toBe(409);
  expect((await direct.json()).error.details.reason).toBe('legacy-restore-requires-staging');
  const stage = page.waitForResponse(response => response.url().endsWith('/stage-world') && response.request().method() === 'POST');
  await page.getByRole('button', { name: 'Stage legacy backup for restore', exact: true }).click();
  const staged = await stage;
  expect(staged.status()).toBe(200);
  expect((await staged.json()).data.sizeBytes).toBe(history.items[0].sizeBytes);
  await expect(page.getByText(/The backup is staged/)).toBeVisible();
  expect((await (await request.get(`${base}/world-library`)).json()).data.activeWorldId).toBe(original);
  await page.getByText('Replace current world (confirmation required)', { exact: true }).click();
  await page.getByRole('button', { name: 'Check replacement plan', exact: true }).click();
  await page.getByLabel('Type the current world name to confirm replacement').fill('world');
  page.once('dialog', dialog => dialog.accept());
  await page.getByRole('button', { name: 'Confirm world replacement', exact: true }).click();
  await page.getByRole('button', { name: 'Verify saved replacement result', exact: true }).click();
  await expect(page.getByText(/Replacement and the new world identity were verified/)).toBeVisible();
  const current = (await (await request.get(`${base}/world-library`)).json()).data;
  expect(current.state).toBe('ready');
  expect(current.activeWorldId).not.toBe(original);
  expect(current.items.find((item: { worldId: string }) => item.worldId === original)?.state).toBe('retired');
});

test('finds an existing staged legacy backup after the response is lost', async ({ page, request }) => {
  test.skip(process.env.LT_TEST_REPLACEMENT_ROLLBACK !== 'legacy-stage-lost', 'Requires a fresh lost-response fixture');
  const serverId = 'replace-legacy-stage', base = `/api/v1/servers/${serverId}`;
  await page.addInitScript(() => localStorage.setItem('lt.interface-language.v1', 'en'));
  await page.goto(`/backups?server=${serverId}`);
  await page.getByRole('tab', { name: 'Import world', exact: true }).click();
  await expect(page.getByText('Shared staging slots: 1 / 3.', { exact: false })).toBeVisible();
  await page.getByRole('tab', { name: 'Tasks and history', exact: true }).click();
  await page.getByLabel('Backup note').fill('Lost response fixture');
  await page.getByRole('button', { name: 'Create backup', exact: true }).click();
  const original = (await (await request.get(`${base}/world-library`)).json()).data.activeWorldId;
  let stagedId = '', backupId = '', submissions = 0;
  await page.route('**/stage-world', async route => {
    submissions++;
    backupId = new URL(route.request().url()).pathname.split('/').at(-2)!;
    const result = await route.fetch();
    expect(result.status()).toBe(200);
    stagedId = (await result.json()).data.id;
    await route.abort('failed');
  });
  await page.getByRole('button', { name: 'Stage legacy backup for restore', exact: true }).click();
  await expect(page.getByText('The staging result is unknown. Check the staged worlds before requesting another restore.')).toBeVisible();
  await page.getByRole('button', { name: 'Check staged worlds', exact: true }).click();
  const importPanel = page.getByRole('tabpanel', { name: 'Import world', exact: true });
  await expect(importPanel.getByText(stagedId, { exact: true })).toBeVisible();
  await expect(importPanel.getByText('Source: Legacy LT backup', { exact: false })).toContainText(backupId);
  expect(submissions).toBe(1);
  expect((await (await request.get(`${base}/world-library`)).json()).data.activeWorldId).toBe(original);
});
