import { randomBytes } from 'node:crypto';
import { mkdtemp } from 'node:fs/promises';
import path from 'node:path';
import { expect, test } from '@playwright/test';

test('restores the same restic snapshot through two successive world identities', async ({ page }) => {
  const repository = await mkdtemp(path.resolve('test-results/restic-repeated-repo-'));
  await page.addInitScript(() => localStorage.setItem('lt.interface-language.v1', 'en'));
  await page.goto('/backups?server=replace-360');
  await page.getByRole('tab', { name: 'Backup settings' }).click();
  await page.getByLabel('Absolute local repository path').fill(repository);
  await page.getByLabel('Repository password').fill(randomBytes(32).toString('hex'));
  const connecting = page.waitForResponse(response => response.url().endsWith('/api/v1/restic') && response.request().method() === 'POST');
  await page.getByRole('button', { name: 'Initialize in an empty directory' }).click();
  expect((await connecting).status()).toBe(200);
  await expect(page.getByRole('tabpanel', { name: 'Backup settings' }).getByText('Repository connected', { exact: true })).toBeVisible();
  await page.getByRole('tab', { name: 'Tasks and history' }).click();
  const libraryUrl = '/api/v1/servers/replace-360/world-library';
  const activeWorld = async () => {
    const response = await page.request.get(libraryUrl);
    expect(response.ok()).toBe(true);
    return (await response.json()).data.activeWorldId as string;
  };
  const original = await activeWorld();
  const identities = [original];
  await page.getByRole('button', { name: 'Create restic snapshot' }).click();
  await expect(page.getByText('Snapshot created.', { exact: true })).toBeVisible();
  for (const attempt of [1, 2]) {
    await page.getByRole('button', { name: 'Prepare restore', exact: true }).click();
    await page.getByText('Replace current world (confirmation required)', { exact: true }).click();
    await page.getByRole('button', { name: 'Check replacement plan' }).click();
    await page.getByLabel('Type the current world name to confirm replacement').fill('world');
    page.once('dialog', dialog => dialog.accept());
    await page.getByRole('button', { name: 'Confirm world replacement' }).click();
    await page.getByRole('button', { name: 'Verify saved replacement result' }).click();
    await expect(page.getByText(/Replacement and the new world identity were verified/)).toBeVisible();
    const id = await activeWorld();
    expect(identities, `attempt ${attempt} must allocate a new identity`).not.toContain(id);
    identities.push(id);
    await page.getByRole('button', { name: 'Done', exact: true }).click();
    if (attempt === 1) {
      await expect(page.getByLabel('World to back up')).toHaveValue(id);
      await page.getByLabel('World to back up').selectOption(original);
    }
  }
  const final = (await (await page.request.get(libraryUrl)).json()).data;
  expect(final.activeWorldId).toBe(identities[2]);
  for (const worldId of identities.slice(0, -1)) {
    expect(final.items).toContainEqual(expect.objectContaining({ worldId, state: 'retired' }));
  }
});
