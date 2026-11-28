import { expect, test } from '@playwright/test';
test.skip(process.env.MCSM_POLICY_E2E !== '1', 'Requires fresh synthetic policy API');
test.use({ locale: 'zh-CN' });

test('task and schedule endpoints remain available when backup inventory fails', async ({ page }) => {
  await page.setViewportSize({ width: 360, height: 900 });
  const instance = 'vanilla-policy-360';
  const endpoint = `/api/v1/servers/${instance}`;
  await page.route(url => url.pathname === endpoint + '/backups', route => route.fulfill({
    status: 409, json: { error: { code: 'FIXTURE_BACKUP_INVENTORY_UNAVAILABLE', message: '隔离测试：备份清单暂不可用' } },
  }));
  const queue = page.waitForResponse(response => new URL(response.url()).pathname === endpoint + '/world-operations/queue');
  const schedule = page.waitForResponse(response => new URL(response.url()).pathname === endpoint + '/backup-schedule');
  await page.goto(`/backups?server=${instance}&tab=history`);
  await expect(page.getByText('隔离测试：备份清单暂不可用')).toBeVisible();
  expect((await queue).status()).toBe(200);
  expect((await schedule).status()).toBe(200);
  await expect(page.getByRole('heading', { name: '等待队列（0 / 5）' })).toBeVisible();
  await page.getByText('最近执行', { exact: true }).click();
  await expect(page.getByText('尚无计划执行记录。')).toBeVisible();
  expect(await page.evaluate(() => document.documentElement.scrollWidth)).toBeLessThanOrEqual(361);
});

for (const width of [360, 768, 1440]) {
  test(`daily schedule and manual backup protection at ${width}px`, async ({ page }, testInfo) => {
    await page.setViewportSize({ width, height: 900 }); await page.goto(`/backups?server=vanilla-policy-${width}&tab=schedule`);
    await expect(page.getByLabel('启用定时备份')).not.toBeChecked(); await expect(page.getByLabel('启用安全保留清理')).not.toBeChecked();
    await expect(page.getByRole('button', { name: '保存备份计划' })).toBeDisabled();
    await page.getByLabel('启用定时备份').check(); await page.getByLabel('每日时间').fill('23:59'); await page.getByLabel('IANA 时区').fill('America/New_York');
    const schedule = page.waitForResponse((response) => response.url().endsWith('/backup-schedule') && response.request().method() === 'POST');
    await page.getByRole('button', { name: '保存备份计划' }).click(); expect((await schedule).status()).toBe(200);
    await expect(page.getByText('计划已保存。')).toBeVisible(); await page.reload();
    await expect(page.getByLabel('启用定时备份')).toBeChecked(); await expect(page.getByLabel('IANA 时区')).toHaveValue('America/New_York');
    await page.getByLabel('每个世界至少保留最近份数').fill('1'); await page.getByLabel('至少保留最近天数').fill('1'); await page.getByLabel('启用安全保留清理').check();
    page.once('dialog', (dialog) => dialog.accept());
    const policy = page.waitForResponse((response) => response.url().endsWith('/backup-retention') && response.request().method() === 'POST');
    await page.getByRole('button', { name: '保存保留策略' }).click(); expect((await policy).status()).toBe(200);
    await expect(page.getByRole('button', { name: '按已保存策略清理' })).toBeEnabled(); page.once('dialog', (dialog) => dialog.accept());
    const cleanup = page.waitForResponse((response) => response.url().endsWith('/backup-retention/run') && response.request().method() === 'POST');
    await page.getByRole('button', { name: '按已保存策略清理' }).click(); const result = await cleanup; expect(result.status()).toBe(200);
    expect((await result.json()).data.lastRun).toMatchObject({
      state: 'completed', removed: [], retained: Array.from({ length: 3 }, () => expect.objectContaining({ reason: 'manual-backup-protected' }))
    });
    await expect(page.getByText(/删除 0 份 · 保留 3 份/)).toBeVisible();
    expect(await page.evaluate(() => document.documentElement.scrollWidth)).toBeLessThanOrEqual(width + 1);
    await page.screenshot({ path: testInfo.outputPath(`phase34-policy-${width}.png`), fullPage: true });
    const response = await page.request.get(`/api/v1/servers/vanilla-policy-${width}/backups`);
    expect((await response.json()).data.items.map((backup: { label: string }) => backup.label)).toEqual(['Old fixture 2', 'Old fixture 1', 'Old fixture 0']);
  });
}
