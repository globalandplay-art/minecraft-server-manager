import { expect, test } from '@playwright/test';

test('cancels a queued legacy restore and waits for fresh approval before restoring', async ({ page, request }, testInfo) => {
  test.skip(process.env.MCSM_RESTORE_QUEUE_E2E !== '1', 'Requires the isolated queued restore fixture');
  await page.setViewportSize({ width: 360, height: 900 });
  await page.addInitScript(() => localStorage.setItem('lt.interface-language.v1', 'en'));
  await page.goto('/backups?server=vanilla-test');
  const restoredWorld = () => request.get('/api/v1/test/restore-queue/world').then(response => response.json());
  expect(await restoredWorld()).toEqual({ restored: false, javaAttempts: 0 });
  await page.getByLabel('Backup note').fill('Blocked fixture backup');
  await page.getByRole('button', { name: 'Create backup', exact: true }).click();
  await expect(page.getByRole('heading', { name: 'Current task', exact: true })).toBeVisible();
  const backup = page.getByRole('list', { name: 'Backup history', exact: true }).getByRole('listitem')
    .filter({ hasText: 'Queue source backup' });
  const approve = async () => {
    const dialog = backup.getByRole('dialog', { name: 'Confirm restore', exact: true });
    await dialog.getByLabel('Type the world name to confirm replacement').fill('world');
    await dialog.getByRole('checkbox', { name: 'Replace this world and allow a stop if needed' }).check();
    await dialog.getByRole('button', { name: 'Confirm restore', exact: true }).click();
    await expect(backup.getByText('Waiting for the instance…', { exact: true })).toBeVisible();
  };
  await backup.getByRole('button', { name: 'Restore world', exact: true }).click();
  await approve();
  await page.getByRole('button', { name: 'Cancel queued operation', exact: true }).click();
  await expect(backup.getByText(/The operation did not start/)).toBeVisible();
  expect(await restoredWorld()).toEqual({ restored: false, javaAttempts: 0 });
  await backup.getByRole('button', { name: 'Confirm a new restore', exact: true }).click();
  await expect(backup.getByRole('button', { name: 'Confirm restore', exact: true })).toBeDisabled();
  await approve();
  expect(await restoredWorld()).toEqual({ restored: false, javaAttempts: 0 });
  expect((await request.post('/api/v1/test/restore-queue/release')).status()).toBe(204);
  await expect.poll(restoredWorld).toEqual({ restored: true, javaAttempts: 0 });
  await expect(backup.getByText(/Completed/)).toBeVisible();
  expect(await page.evaluate(() => document.documentElement.scrollWidth)).toBeLessThanOrEqual(361);
  await page.screenshot({ path: testInfo.outputPath('queued-restore.png'), fullPage: true });
});
