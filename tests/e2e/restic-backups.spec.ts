import { randomBytes, randomUUID } from 'node:crypto';
import { mkdtemp, readFile } from 'node:fs/promises';
import path from 'node:path';
import { expect, test } from '@playwright/test';

test('real browser creates, exports and stages a restic snapshot from isolated synthetic files', async ({ page }) => {
  const repo = await mkdtemp(path.resolve('test-results/restic-browser-repo-'));
  await page.setViewportSize({ width: 360, height: 900 });
  await page.addInitScript(() => localStorage.setItem('lt.interface-language.v1', 'en'));
  await page.goto('/backups?server=replace-360');
  expect((await page.request.get('/api/v1/servers/unknown/world-operations/queue')).status()).toBe(404);
  await page.getByRole('tab', { name: 'Backup settings' }).click();
  await page.getByLabel('Absolute local repository path').fill(repo);
  await page.getByLabel('Repository password').fill(randomBytes(32).toString('hex'));
  let confirmedConnection = false;
  await page.route(url => url.pathname === '/api/v1/restic', async route => {
    if (route.request().method() !== 'POST') return route.continue();
    const result = await route.fetch();
    expect(result.status()).toBe(200);
    confirmedConnection = true;
    await route.abort();
  }, { times: 1 });
  await page.getByRole('button', { name: 'Initialize in an empty directory' }).click();
  await page.getByRole('button', { name: 'Check repository connection' }).click();
  expect(confirmedConnection).toBe(true);
  await expect(page.getByRole('tabpanel', { name: 'Backup settings' }).getByText('Repository connected', { exact: true })).toBeVisible();
  await page.getByRole('tab', { name: 'Tasks and history' }).click();
  const create = page.getByRole('button', { name: 'Create restic snapshot' });
  await create.click();
  await create.click();
  await expect(page.getByRole('heading', { name: 'Waiting queue (1 / 5)' })).toBeVisible();
  await page.getByRole('button', { name: 'Cancel queued backup' }).click();
  await expect(page.getByRole('heading', { name: 'Waiting queue (0 / 5)' })).toBeVisible();
  await expect(page.getByText('Snapshot created.', { exact: true })).toBeVisible();
  await page.reload();
  await page.getByText('Recent tasks', { exact: true }).click();
  const recent = page.getByRole('list', { name: 'Recent tasks' });
  await expect(recent).toContainText('Cancelled');
  await expect(recent).toContainText('Completed');
  const other = await page.request.get('/api/v1/servers/replace-768/world-operations/queue');
  expect(other.ok()).toBe(true);
  expect((await other.json()).data).toEqual({ items: [], active: null, recent: [] });
  await page.getByLabel('Backup note').fill('Legacy fixture backup');
  await page.getByRole('button', { name: 'Create backup', exact: true }).click();
  const backups = page.getByRole('list', { name: 'Backup history', exact: true });
  const historyRows = backups.getByRole('listitem');
  await expect(historyRows).toHaveCount(2);
  await expect(historyRows.first()).toContainText('Legacy fixture backup');
  await expect(historyRows.first()).toContainText('Legacy LT');
  await expect(historyRows.last().getByRole('button', { name: 'Prepare restore' })).toBeVisible();
  await expect(historyRows.last()).toContainText('Manual');
  const prepare = page.getByRole('button', { name: 'Prepare ZIP export' });
  if (process.env.LT_TEST_RESTIC_INTERRUPTED_EXPORT === '1') {
    await prepare.click();
    const quarantine = page.getByRole('button', { name: 'Set aside the interrupted export' });
    await expect(quarantine).toBeVisible();
    page.once('dialog', dialog => dialog.dismiss());
    await quarantine.click();
    await expect(quarantine).toBeVisible();
    expect((await page.request.post('/api/v1/restic/exports/quarantine', { data: { confirm: false },
      headers: { Origin: 'http://127.0.0.1:3000', 'X-Manager-Intent': 'local-ui' } })).status()).toBe(400);
    page.once('dialog', dialog => dialog.accept());
    await quarantine.click();
    await expect(page.getByText(/You can prepare a new ZIP export/)).toBeVisible();
  }
  await prepare.click();
  const link = page.getByRole('link', { name: 'Download world ZIP' });
  await expect(link).toBeVisible();
  const url = (await link.getAttribute('href'))!;
  expect((await page.request.get(url.replace('/replace-360/', '/replace-768/'))).status()).toBe(404);
  const incoming = page.waitForEvent('download');
  await link.click();
  const download = await incoming;
  expect(download.suggestedFilename()).toMatch(/^world-set-[a-f0-9]{64}\.zip$/u);
  expect(await download.failure()).toBeNull();
  const zip = await readFile((await download.path())!);
  expect(zip.readUInt32LE(0)).toBe(0x04034b50);
  expect(zip.includes(Buffer.from('world/level.dat'))).toBe(true);
  expect(zip.includes(Buffer.from('server.properties'))).toBe(false);
  await page.getByRole('button', { name: 'Prepare restore' }).click();
  await expect(page.getByText(/The snapshot is staged/)).toBeVisible();
  await page.getByText('Replace current world (confirmation required)', { exact: true }).click();
  await page.getByRole('button', { name: 'Check replacement plan' }).click();
  await expect(page.getByLabel('Type the current world name to confirm replacement')).toBeVisible();
  for (const width of [360, 768, 1440]) {
    await page.setViewportSize({ width, height: 900 });
    for (const name of ['Worlds', 'Import world', 'Backup settings', 'Tasks and history']) {
      const tab = page.getByRole('tab', { name, exact: true });
      await tab.click();
      await expect(tab).toHaveAttribute('aria-selected', 'true');
      expect(await page.evaluate(() => document.documentElement.scrollWidth)).toBeLessThanOrEqual(width + 1);
    }
  }
  await expect(page.getByLabel('Type the current world name to confirm replacement')).toBeVisible();
  await page.getByRole('tab', { name: 'Backup settings' }).click();
  await page.getByLabel('Backup engine').selectOption('restic');
  await page.getByLabel('Schedule mode').selectOption('30');
  await page.getByRole('checkbox', { name: 'Enable scheduled backups' }).check();
  const retention = page.getByRole('checkbox', { name: 'Remove older automatic snapshots for this world' });
  await expect(retention).not.toBeChecked();
  await retention.check();
  await page.getByLabel('Recent automatic snapshots to keep').fill('3');
  const schedule = page.waitForResponse(response => response.url().endsWith('/backup-schedule') && response.request().method() === 'POST');
  await page.getByRole('button', { name: 'Save backup schedule' }).click();
  const saved = await schedule;
  expect(saved.ok()).toBe(true);
  const savedSchedule = (await saved.json()).data;
  expect(savedSchedule.settings).toMatchObject({ enabled: true, allowStop: false, intervalMinutes: 30, resticRetainCount: 3,
    restic: { worldId: expect.stringMatching(/^worldv2-/u), repositoryId: expect.stringMatching(/^[a-f0-9]{64}$/u),
      directoryIdentity: expect.stringMatching(/^[a-f0-9]{64}$/u) } });
  await expect(page.getByText('Saved schedule · restic · Every 30 minutes', { exact: true })).toBeVisible();
  await expect(page.getByText(
    `Next scheduled time ${savedSchedule.nextSlot.localDate} ${savedSchedule.nextSlot.localTime} (${savedSchedule.settings.timezone})`, { exact: true },
  )).toBeVisible();
  await page.getByText('Repository maintenance', { exact: true }).click();
  const prune = page.getByRole('button', { name: 'Reclaim unused space' });
  page.once('dialog', dialog => dialog.dismiss());
  await prune.click();
  await expect(prune).toBeEnabled();
  page.once('dialog', dialog => dialog.accept());
  await prune.click();
  await expect(page.getByText('Space reclamation completed and the repository check passed.')).toBeVisible();
  await page.getByRole('combobox', { name: 'Theme', exact: true }).selectOption('dark');
  await expect(page.locator('html')).toHaveAttribute('data-theme', 'dark');
  await page.getByRole('combobox', { name: 'Interface language' }).selectOption('ja');
  await expect(page.getByRole('tab', { name: 'バックアップ設定' })).toHaveAttribute('aria-selected', 'true');
  await page.getByRole('combobox', { name: '表示言語' }).selectOption('zh-CN');
  await expect(page.getByRole('tab', { name: '自动备份设置' })).toHaveAttribute('aria-selected', 'true');
  await page.getByRole('combobox', { name: '主题', exact: true }).selectOption('light');
  await expect(page.locator('html')).toHaveAttribute('data-theme', 'light');
});

test('disconnects a restic repository and opens another in the same Manager session', async ({ page }) => {
  const first = await mkdtemp(path.resolve('test-results/restic-disconnect-first-'));
  const second = await mkdtemp(path.resolve('test-results/restic-disconnect-second-'));
  const password = randomBytes(32).toString('hex');
  await page.addInitScript(() => localStorage.setItem('lt.interface-language.v1', 'en'));
  await page.goto('/backups?server=replace-360&tab=schedule');
  const connect = async (directory: string, button: string) => {
    await page.getByLabel('Absolute local repository path').fill(directory);
    await page.getByLabel('Repository password').fill(password);
    const response = page.waitForResponse(response => new URL(response.url()).pathname === '/api/v1/restic' && response.request().method() === 'POST');
    await page.getByRole('button', { name: button, exact: true }).click();
    expect((await response).status()).toBe(200);
    await expect(page.getByRole('button', { name: 'Disconnect repository' })).toBeVisible();
    return (await (await page.request.get('/api/v1/restic')).json()).data;
  };
  const disconnect = async () => {
    page.once('dialog', dialog => dialog.accept());
    await page.getByRole('button', { name: 'Disconnect repository' }).click();
    await expect(page.getByLabel('Repository password')).toBeVisible();
  };
  const old = await connect(first, 'Initialize in an empty directory');
  const originalConfig = await readFile(path.join(first, 'config'));
  await disconnect();
  const replacement = await connect(second, 'Initialize in an empty directory');
  expect(replacement.repositoryId).not.toBe(old.repositoryId);
  const denied = await page.request.post('/api/v1/restic/disconnect', {
    headers: { Origin: 'https://untrusted.invalid', 'X-Manager-Intent': 'local-ui' },
    data: { confirm: true, repositoryId: replacement.repositoryId, directoryIdentity: replacement.directoryIdentity },
  });
  expect(denied.status()).toBe(403);
  const stale = await page.request.post('/api/v1/restic/disconnect', {
    headers: { Origin: 'http://127.0.0.1:3000', 'X-Manager-Intent': 'local-ui' },
    data: { confirm: true, repositoryId: old.repositoryId, directoryIdentity: old.directoryIdentity },
  });
  expect(stale.status()).toBe(409);
  expect((await (await page.request.get('/api/v1/restic')).json()).data).toEqual(replacement);
  await disconnect();
  expect(await connect(first, 'Connect existing repository')).toEqual(old);
  expect(await readFile(path.join(first, 'config'))).toEqual(originalConfig);
});

test('lost restic acceptance is confirmed after reload without creating a second snapshot', async ({ page }) => {
  const serverId = 'replace-768';
  const endpoint = `/api/v1/servers/${serverId}/restic/snapshots`;
  await page.addInitScript(() => localStorage.setItem('lt.interface-language.v1', 'en'));
  await page.goto(`/backups?server=${serverId}`);
  const status = async () => (await (await page.request.get('/api/v1/restic')).json()).data;
  if (!(await status()).connected) {
    const repo = await mkdtemp(path.resolve('test-results/restic-receipt-repo-'));
    await page.getByRole('tab', { name: 'Backup settings' }).click();
    await page.getByLabel('Absolute local repository path').fill(repo);
    await page.getByLabel('Repository password').fill(randomBytes(32).toString('hex'));
    const connection = page.waitForResponse(response => new URL(response.url()).pathname === '/api/v1/restic' && response.request().method() === 'POST');
    await page.getByRole('button', { name: 'Initialize in an empty directory' }).click();
    expect((await connection).status()).toBe(200);
    await expect(page.getByRole('tabpanel', { name: 'Backup settings' }).getByText('Repository connected', { exact: true })).toBeVisible();
    await page.getByRole('tab', { name: 'Tasks and history' }).click();
  }
  const { repositoryId, directoryIdentity } = await status();
  const world = page.getByRole('combobox', { name: 'World to back up', exact: true });
  await expect(world).toBeVisible();
  const worldId = await world.inputValue();
  const wrongBinding = await page.request.post(endpoint, { data: { worldId, expectedRepository: { repositoryId, directoryIdentity: '0'.repeat(64) } },
    headers: { Origin: 'http://127.0.0.1:3000', 'X-Manager-Intent': 'local-ui', 'Idempotency-Key': randomUUID() } });
  expect(wrongBinding.status()).toBe(409);
  expect((await wrongBinding.json()).error.code).toBe('BACKUP_REPOSITORY_UNAVAILABLE');

  let original: { key: string; id: string } | undefined;
  await page.route(url => url.pathname === endpoint && !url.search, async route => {
    const upstream = await route.fetch();
    expect(upstream.status()).toBe(202);
    original = { key: route.request().headers()['idempotency-key']!, id: (await upstream.json()).data.operation.id };
    await route.abort('failed');
  }, { times: 1 });
  await page.getByRole('button', { name: 'Create restic snapshot' }).click();
  const confirm = page.getByRole('button', { name: 'Confirm backup with original request' });
  await expect(confirm).toBeEnabled();
  expect(original).toBeDefined();
  await page.reload();
  await expect(confirm).toBeEnabled();
  const replay = page.waitForResponse(response => new URL(response.url()).pathname === endpoint && response.request().method() === 'POST');
  await confirm.click();
  const accepted = await replay;
  expect(accepted.status()).toBe(202);
  expect(accepted.request().headers()['idempotency-key']).toBe(original!.key);
  expect(accepted.request().postDataJSON()).toEqual({ worldId, expectedRepository: { repositoryId, directoryIdentity } });
  expect((await accepted.json()).data.operation.id).toBe(original!.id);
  await expect(page.getByText('Snapshot created.', { exact: true })).toBeVisible();
  const list = await page.request.get(`${endpoint}?worldId=${encodeURIComponent(worldId)}`);
  expect(list.status()).toBe(200);
  const snapshots = (await list.json()).data.items;
  expect(snapshots).toHaveLength(1);
  const snapshotId = snapshots[0].snapshotId;
  let stagedId = '';
  await page.route('**/restic/stage-restore', async route => {
    const result = await route.fetch();
    expect(result.status()).toBe(200);
    stagedId = (await result.json()).data.id;
    await route.abort('failed');
  }, { times: 1 });
  await page.getByRole('button', { name: 'Prepare restore', exact: true }).click();
  await expect(page.getByText('The staging result is unknown. Check the staged worlds before requesting another restore.')).toBeVisible();
  await page.getByRole('button', { name: 'Check staged worlds', exact: true }).click();
  const staged = page.getByRole('tabpanel', { name: 'Import world', exact: true });
  await expect(staged.getByText(stagedId, { exact: true })).toBeVisible();
  await expect(staged.getByText('Source: restic snapshot', { exact: false })).toContainText(snapshotId);
  const currentWorld = await page.request.get(`/api/v1/servers/${serverId}/world-library`);
  expect((await currentWorld.json()).data.activeWorldId).toBe(worldId);

  await test.step('explicitly rebind a schedule whose saved directory is different', async () => {
    const scheduleEndpoint = `/api/v1/servers/${serverId}/backup-schedule`;
    const current = await (await page.request.get(scheduleEndpoint)).json();
    const settings = { ...current.data.settings, enabled: true, intervalMinutes: 30, resticRetainCount: 5,
      restic: { worldId, repositoryId, directoryIdentity: '0'.repeat(64) } };
    const old = await page.request.post(scheduleEndpoint, { data: { revision: current.data.revision, settings },
      headers: { Origin: 'http://127.0.0.1:3000', 'X-Manager-Intent': 'local-ui' } });
    expect(old.status()).toBe(200);
    await page.getByRole('tab', { name: 'Backup settings' }).click();
    const mismatch = page.getByText('The connected repository differs from the saved schedule’s repository.', { exact: true });
    await expect(mismatch).toBeVisible();
    const rebind = page.getByRole('button', { name: 'Use the connected repository for this schedule' });
    await expect(rebind).toBeEnabled();
    page.once('dialog', dialog => dialog.accept());
    await rebind.click();
    await expect(mismatch).toBeVisible();
    expect((await (await page.request.get(scheduleEndpoint)).json()).data.settings).toEqual(settings);
    const saved = page.waitForResponse(res => new URL(res.url()).pathname === scheduleEndpoint && res.request().method() === 'POST');
    await page.getByRole('button', { name: 'Save backup schedule' }).click();
    const response = await saved;
    expect(response.status()).toBe(200);
    expect((await response.json()).data.settings).toEqual({ ...settings, restic: { worldId, repositoryId, directoryIdentity } });
    await expect(mismatch).toHaveCount(0);
  });
});
