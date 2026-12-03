import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { cleanup, fireEvent, render, screen, waitFor } from '@testing-library/react';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import type { ServerStatus } from '@mcsm/contracts';
import { api, ApiClientError } from '../api';
import { BackupSchedule } from './BackupSchedule';
import { currentLanguage, i18n } from '../i18n';
vi.mock('../api', async (load) => ({ ...(await load<typeof import('../api')>()), api: {
  backupSchedule: vi.fn(), saveBackupSchedule: vi.fn(), reviewBackupRetention: vi.fn(), worldLibrary: vi.fn(), resticStatus: vi.fn()
} }));
const response = { data: { revision: '1'.repeat(64), settings: { enabled: false, localTime: '02:00', timezone: 'Asia/Shanghai', allowStop: false }, runs: [] }, meta: { mode: 'local' as const, requestId: 'test', generatedAt: '2026-10-04T00:00:00.000Z' } };
const show = (historyOnly = false, resticSupported = false, status?: ServerStatus) => render(<QueryClientProvider client={new QueryClient({ defaultOptions: { queries: { retry: false }, mutations: { retry: false } } })}><BackupSchedule serverId="test" historyOnly={historyOnly} resticSupported={resticSupported} {...(status ? { status } : {})} /></QueryClientProvider>);
beforeEach(() => { cleanup(); vi.clearAllMocks(); vi.mocked(api.backupSchedule).mockResolvedValue(structuredClone(response)); });
describe('daily backup explicit settings', () => {
  it.each([
    ['disconnected', 'Connect the restic repository used by the saved schedule.'],
    ['missing-world', 'The saved schedule’s target world is unavailable. Check the world list.'],
    ['running', 'The server must be stopped before this backup can run.'],
    ['recovery', 'Check this instance’s recovery status before attempting another backup.'],
  ])('explains what is blocking the saved schedule: %s', async (scenario, message) => {
    const original = currentLanguage();
    await i18n.changeLanguage('en');
    try {
      const worldId = 'worldv2-f0e3ab61-b1e1-4bac-b7c4-112233445566';
      const binding = { repositoryId: 'a'.repeat(64), directoryIdentity: 'b'.repeat(64) };
      vi.mocked(api.backupSchedule).mockResolvedValue({ ...response, data: { ...response.data, settings: {
        ...response.data.settings, enabled: true, intervalMinutes: 30, restic: { ...binding, worldId },
      } } });
      vi.mocked(api.resticStatus).mockResolvedValue({ data: { configured: true, connected: scenario !== 'disconnected', ...binding }, meta: response.meta });
      vi.mocked(api.worldLibrary).mockResolvedValue({ data: { serverId: 'test', state: 'ready', reason: null,
        revision: 'a'.repeat(64), activeWorldId: worldId, items: scenario === 'missing-world' ? [] :
          [{ worldId, state: 'present', levelName: 'World' }], mutationsAvailable: true },
        meta: response.meta } as Awaited<ReturnType<typeof api.worldLibrary>>);
      show(false, true, { state: scenario === 'running' ? 'running' : 'stopped',
        ownership: scenario === 'running' ? 'managed' : 'none', recoveryRequired: scenario === 'recovery',
        source: 'process', observedAt: response.meta.generatedAt, activeOperationId: null });
      expect(await screen.findByText(message)).toBeVisible();
      expect(api.saveBackupSchedule).not.toHaveBeenCalled();
    } finally { await i18n.changeLanguage(original); }
  });
  it('shows the saved schedule and retains a draft when reload fails', async () => {
    const original = currentLanguage();
    await i18n.changeLanguage('en');
    try {
      show();
      const enabled = await screen.findByRole('checkbox', { name: 'Enable scheduled backups' });
      fireEvent.click(enabled);
      const mode = screen.getByRole('combobox', { name: 'Schedule mode' });
      fireEvent.change(mode, { target: { value: 'custom' } });
      const interval = screen.getByRole('spinbutton');
      fireEvent.change(interval, { target: { value: '45' } });
      expect(screen.getByText('Automatic backups are disabled in the saved schedule.')).toBeVisible();

      vi.mocked(api.backupSchedule).mockRejectedValueOnce(new ApiClientError('Read unavailable', 'http', 403));
      const reload = screen.getByRole('button', { name: 'Reload saved schedule' });
      fireEvent.click(reload);
      expect(await screen.findByRole('alert')).toBeVisible();
      expect(enabled).toBeChecked();
      expect(interval).toHaveValue(45);

      vi.mocked(api.backupSchedule).mockResolvedValue({ ...response, data: { ...response.data,
        nextSlot: { localDate: '2026-10-05', localTime: '02:30' },
        settings: { ...response.data.settings, enabled: true, intervalMinutes: 30 } } });
      fireEvent.click(reload);
      expect(await screen.findByText('Saved schedule · Legacy LT backup · Every 30 minutes')).toBeVisible();
      expect(screen.getByText('Next scheduled time 2026-10-05 02:30 (Asia/Shanghai)')).toBeVisible();
      expect(mode).toHaveValue('30');
      expect(api.saveBackupSchedule).not.toHaveBeenCalled();
    } finally { await i18n.changeLanguage(original); }
  });
  it('requires confirmation and a separate save to change the repository while preserving the schedule', async () => {
    const original = currentLanguage();
    await i18n.changeLanguage('en');
    const confirm = vi.spyOn(window, 'confirm').mockReturnValueOnce(false).mockReturnValueOnce(true);
    try {
      const worldId = 'worldv2-f0e3ab61-b1e1-4bac-b7c4-112233445566';
      const old = { worldId, repositoryId: 'a'.repeat(64), directoryIdentity: 'b'.repeat(64) };
      const connected = { repositoryId: old.repositoryId, directoryIdentity: 'c'.repeat(64) };
      const settings = { ...response.data.settings, enabled: true, intervalMinutes: 30, resticRetainCount: 5, restic: old };
      vi.mocked(api.backupSchedule).mockResolvedValue({ ...response, data: { ...response.data, settings } });
      vi.mocked(api.resticStatus).mockResolvedValue({ data: { configured: true, connected: true, ...connected }, meta: response.meta });
      vi.mocked(api.worldLibrary).mockResolvedValue({ data: { serverId: 'test', state: 'ready', reason: null,
        revision: 'a'.repeat(64), activeWorldId: worldId, items: [{ worldId, state: 'present', levelName: 'World' }], mutationsAvailable: true },
        meta: response.meta } as Awaited<ReturnType<typeof api.worldLibrary>>);
      const rebound = { ...settings, restic: { worldId, ...connected } };
      vi.mocked(api.saveBackupSchedule).mockResolvedValue({ ...response, data: { ...response.data, settings: rebound } });
      show(false, true);
      const rebind = await screen.findByRole('button', { name: 'Use the connected repository for this schedule' });
      await waitFor(() => expect(rebind).toBeEnabled());
      const save = screen.getByRole('button', { name: 'Save backup schedule' });
      fireEvent.click(rebind);
      expect(save).toBeDisabled();
      fireEvent.click(rebind);
      expect(save).toBeEnabled();
      expect(api.saveBackupSchedule).not.toHaveBeenCalled();
      fireEvent.click(save);
      await waitFor(() => expect(api.saveBackupSchedule).toHaveBeenCalledExactlyOnceWith('test', { revision: response.data.revision, settings: rebound }));
    } finally { confirm.mockRestore(); await i18n.changeLanguage(original); }
  });
  it('requires confirmation before resuming future cleanup', async () => {
    const original = currentLanguage();
    await i18n.changeLanguage('en');
    const confirm = vi.spyOn(window, 'confirm').mockReturnValueOnce(false).mockReturnValueOnce(true);
    try {
      vi.mocked(api.backupSchedule).mockResolvedValue({ ...response, data: { ...response.data, resticRetentionReviewRequired: true } });
      vi.mocked(api.resticStatus).mockResolvedValue({ data: { configured: true, connected: true }, meta: response.meta });
      vi.mocked(api.worldLibrary).mockResolvedValue({ data: { serverId: 'test', state: 'ready', reason: null,
        revision: 'a'.repeat(64), activeWorldId: null, items: [], mutationsAvailable: false }, meta: response.meta });
      vi.mocked(api.reviewBackupRetention).mockResolvedValue(response);
      show(false, true);
      const review = await screen.findByRole('button', { name: 'Check repository and resume cleanup' });
      await waitFor(() => expect(review).toBeEnabled());
      fireEvent.click(review);
      expect(api.reviewBackupRetention).not.toHaveBeenCalled();
      fireEvent.click(review);
      expect(await screen.findByText(/Repository check passed/)).toBeVisible();
      expect(api.reviewBackupRetention).toHaveBeenCalledExactlyOnceWith('test', response.data.revision);
      expect(api.saveBackupSchedule).not.toHaveBeenCalled();
    } finally { confirm.mockRestore(); await i18n.changeLanguage(original); }
  });
  it('recommends a legacy interval only from the verified active world and stopped backups', async () => {
    const original = currentLanguage();
    await i18n.changeLanguage('en');
    try {
      const activeWorldId = 'worldv2-11111111-1111-4111-8111-111111111111', otherId = 'worldv2-22222222-2222-4222-8222-222222222222';
      vi.mocked(api.worldLibrary).mockResolvedValue({ data: { serverId: 'test', state: 'ready', reason: null,
        revision: 'a'.repeat(64), activeWorldId, items: [], mutationsAvailable: false }, meta: response.meta });
      vi.mocked(api.resticStatus).mockResolvedValue({ data: { configured: true, connected: false }, meta: response.meta });
      const runs = [undefined, otherId, activeWorldId, ...Array<string>(5).fill(activeWorldId)].map((worldId, index) => ({
        id: String(index), localDate: '2026-10-04', localTime: '02:00', timezone: 'Asia/Shanghai', claimedAt: response.meta.generatedAt,
        operationId: null, state: 'succeeded' as const, code: null,
        legacyMetrics: { ...(worldId ? { worldId } : {}), durationMs: index < 3 ? 600_000 : 80_000, sizeBytes: 1000, wasRunning: index === 2 }
      }));
      vi.mocked(api.backupSchedule).mockResolvedValue({ ...response, data: { ...response.data, runs } });
      show(false, true);
      expect(await screen.findByText(/Suggested interval.*2 min/i)).toBeVisible();
      expect(api.saveBackupSchedule).not.toHaveBeenCalled();
    } finally { await i18n.changeLanguage(original); }
  });
  it('shows measured time and copied data for a legacy run without inventing metrics for older runs', async () => {
    const original = currentLanguage();
    await i18n.changeLanguage('en');
    try {
      const run = { id: 'legacy', localDate: '2026-10-04', localTime: '02:00', timezone: 'Asia/Shanghai',
        claimedAt: response.meta.generatedAt, operationId: null, state: 'succeeded' as const, code: null };
      vi.mocked(api.backupSchedule).mockResolvedValue({ ...response, data: { ...response.data, runs: [
        { ...run, legacyMetrics: { durationMs: 1500, sizeBytes: 1024, wasRunning: false } }, { ...run, id: 'old' },
      ] } });
      const { container } = show(true);
      container.querySelector('details')!.open = true;
      expect(await screen.findByText(/Duration 1\.5 s.*Copied/)).toBeVisible();
      expect(screen.getAllByText(/2026-10-04 02:00/)).toHaveLength(2);
    } finally { await i18n.changeLanguage(original); }
  });
  it('shows skipped intervals, overruns and disk-space failures in the read-only history', async () => {
    const run = { id: 'missed', localDate: '2026-10-04', localTime: '02:00', timezone: 'Asia/Shanghai',
      claimedAt: response.meta.generatedAt, intervalMinutes: 15, operationId: null, state: 'skipped' as const };
    vi.mocked(api.backupSchedule).mockResolvedValue({ ...response, data: { ...response.data, runs: [
      { ...run, code: 'BACKUP_SCHEDULE_MISSED', missedSlots: 2 }, { ...run, id: 'overrun', code: 'BACKUP_SCHEDULE_OVERRUN' },
      { ...run, id: 'disk-full', state: 'failed', code: 'BACKUP_STORAGE_LOW' },
      { ...run, id: 'credentials', state: 'failed', code: 'BACKUP_CREDENTIAL_UNAVAILABLE' },
      { ...run, id: 'running', state: 'failed', code: 'SERVER_MUST_BE_STOPPED' },
      { ...run, id: 'unrecognized', state: 'failed', code: 'FUTURE_BACKUP_ERROR' },
      { ...run, id: 'restic-success', state: 'succeeded', code: null,
        resticMetrics: { durationMs: 1500, processedBytes: 8192, transferredBytes: 1024 } },
    ] } });
    const { container } = show(true);
    container.querySelector('details')!.open = true;
    expect(await screen.findByText(/错过 2 个备份周期/)).toBeVisible();
    expect(screen.getByText(/上一次计划备份仍在进行/)).toBeVisible();
    expect(screen.getByText(/目标磁盘空间不足。释放空间后重试，现有备份将保留/)).toHaveTextContent('BACKUP_STORAGE_LOW');
    expect(screen.getByText(/重新输入 restic 仓库密码/)).toHaveTextContent('BACKUP_CREDENTIAL_UNAVAILABLE');
    expect(screen.getByText(/服务器必须停止后才能执行此备份/)).toHaveTextContent('SERVER_MUST_BE_STOPPED');
    expect(screen.getByText(/FUTURE_BACKUP_ERROR$/)).toBeVisible();
    expect(screen.getByText(/耗时 1\.5 秒.*本次写入 1\.0 KiB/)).toBeVisible();
    expect(screen.queryByRole('button', { name: '保存备份计划' })).not.toBeInTheDocument();
  });
  it('recommends an interval from comparable restic runs without changing the saved interval', async () => {
    const restic = { worldId: 'worldv2-f0e3ab61-b1e1-4bac-b7c4-112233445566', repositoryId: 'a'.repeat(64), directoryIdentity: 'b'.repeat(64) };
    const comparable = [20_000, 25_000, 40_000, 50_000, 100_000];
    const runs = [...comparable, 1_000_000].map((durationMs, index) => ({
      id: String(index), localDate: '2026-10-04', localTime: '02:00', timezone: 'Asia/Shanghai', claimedAt: response.meta.generatedAt,
      operationId: null, state: 'succeeded' as const, code: null,
      restic: index < comparable.length ? restic : { ...restic, repositoryId: 'c'.repeat(64) },
      resticMetrics: { durationMs, processedBytes: 1000, transferredBytes: 500 },
    }));
    vi.mocked(api.backupSchedule).mockResolvedValue({
      ...response, data: { ...response.data, settings: { ...response.data.settings, intervalMinutes: 15, restic }, runs },
    });
    show();
    expect(await screen.findByText('建议间隔 3 分钟')).toBeVisible();
    expect(screen.getByLabelText('计划模式')).toHaveValue('15');
    expect(api.saveBackupSchedule).not.toHaveBeenCalled();
  });
  it('defaults off and submits only after an explicit save with revision', async () => {
    vi.mocked(api.saveBackupSchedule).mockResolvedValue(response); show();
    const enabled = await screen.findByLabelText('启用定时备份'); expect(enabled).not.toBeChecked();
    expect(screen.getByRole('button', { name: '保存备份计划' })).toBeDisabled();
    fireEvent.click(enabled); expect(api.saveBackupSchedule).not.toHaveBeenCalled();
    fireEvent.click(screen.getByRole('button', { name: '保存备份计划' }));
    await waitFor(() => expect(api.saveBackupSchedule).toHaveBeenCalledWith('test', { revision: response.data.revision, settings: { ...response.data.settings, enabled: true } }));
  });
  it('requires additional confirmation before granting scheduled stop/start', async () => {
    const confirm = vi.spyOn(window, 'confirm').mockReturnValue(false); show();
    fireEvent.click(await screen.findByLabelText('启用定时备份')); fireEvent.click(screen.getByLabelText('允许计划备份停服并尝试重新启动'));
    fireEvent.click(screen.getByRole('button', { name: '保存备份计划' })); expect(confirm).toHaveBeenCalled(); expect(api.saveBackupSchedule).not.toHaveBeenCalled(); confirm.mockRestore();
  });
  it('retains conflict input and never auto-retries a mutation', async () => {
    vi.mocked(api.saveBackupSchedule).mockRejectedValue(new ApiClientError('计划已变化', 'http', 409, 'SCHEDULE_REVISION_CONFLICT')); show();
    fireEvent.change(await screen.findByLabelText('IANA 时区'), { target: { value: 'America/New_York' } });
    fireEvent.click(screen.getByRole('button', { name: '保存备份计划' }));
    expect(await screen.findByRole('alert')).toHaveTextContent('计划已变化'); expect(screen.getByLabelText('IANA 时区')).toHaveValue('America/New_York'); expect(api.saveBackupSchedule).toHaveBeenCalledTimes(1);
  });
});
