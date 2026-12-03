import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { act, cleanup, fireEvent, render, screen, waitFor } from '@testing-library/react';
import type { ReactNode } from 'react';
import { MemoryRouter, useLocation } from 'react-router-dom';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import { ApiClientError, api } from '../api';
import { currentLanguage, i18n } from '../i18n';
import { BackupsPage, WorldsBackupsWorkspace, WorldsPage } from './WorldsBackups';

vi.mock('../api', async (load) => ({ ...(await load<typeof import('../api')>()), api: {
  worlds: vi.fn(), backups: vi.fn(), createBackup: vi.fn(), operation: vi.fn(), createBackupExport: vi.fn(), backupExport: vi.fn(),
  archiveWorld: vi.fn(), stageLegacyBackup: vi.fn(), cancelWorldOperation: vi.fn(),
  backupSchedule: vi.fn(async () => ({
    data: { revision: '1'.repeat(64), settings: { enabled: false, localTime: '02:00', timezone: 'Asia/Shanghai', allowStop: false }, runs: [] }, meta,
  })),
  resticStatus: vi.fn(async () => ({ data: { configured: false, connected: false }, meta })),
  worldOperationQueue: vi.fn(async () => ({ data: { items: [] }, meta })),
  worldLibrary: vi.fn(async () => ({ data: { serverId: 'vanilla-local', state: 'ready', reason: null,
    revision: 'a'.repeat(64), activeWorldId: null, items: [], mutationsAvailable: false }, meta })),
  restoreHistory: vi.fn(async () => ({ data: { items: [] }, meta })),
  worldImportUploads: vi.fn(async () => ({ data: { items: [], occupiedSlots: 0, limit: 3 }, meta })),
  pendingReplacementInspection: vi.fn(async () => ({ data: null, meta })),
  pendingRollbackPredecessor: vi.fn(async () => ({ data: null, meta })),
  worldArchives: vi.fn(async () => ({ data:{ items:[] },meta })),
  backupDownloadUrl: (serverId: string, backupId: string) => `/api/v1/servers/${serverId}/backups/${backupId}/download`,
} }));

const server = {
  server: { id: 'vanilla-local', name: 'Local Vanilla', type: 'vanilla' as const, minecraftVersion: '26.3', java: { runtimeVersion: '25', requiredMajor: 25 }, detection: { confidence: 'high' as const, evidence: ['version.json'], warnings: [] } },
  capabilities: { mods: false, plugins: false, rcon: true, console: true, backup: true, worlds: true, properties: true },
  status: { state: 'stopped' as const, ownership: 'none' as const, source: 'process' as const, observedAt: '2026-09-30T00:00:00.000Z', activeOperationId: null, recoveryRequired: false },
  readiness: { backup: { allowed: true, reason: null } } as never,
};
const meta = { requestId: 'test', generatedAt: '2026-09-30T00:00:00.000Z', mode: 'local' as const };
const world = { worldId: 'world', active: true, dimensions: [{ id: 'minecraft:overworld', kind: 'overworld' as const }], name: { status: 'available' as const, value: 'world', source: 'filesystem' as const, sampledAt: meta.generatedAt }, seed: { status: 'unavailable' as const, value: null, source: null, sampledAt: null, reason: 'not-readable' }, minecraftVersion: { status: 'available' as const, value: '26.3', source: 'level-dat' as const, sampledAt: meta.generatedAt }, sizeBytes: { status: 'available' as const, value: 1048576, source: 'filesystem' as const, sampledAt: meta.generatedAt }, difficulty: { status: 'unavailable' as const, value: null, source: null, sampledAt: null, reason: 'not-readable' }, gameMode: { status: 'unavailable' as const, value: null, source: null, sampledAt: null, reason: 'not-readable' }, hardcore: { status: 'unavailable' as const, value: null, source: null, sampledAt: null, reason: 'not-readable' }, pvp: { status: 'unavailable' as const, value: null, source: null, sampledAt: null, reason: 'not-readable' }, viewDistance: { status: 'unavailable' as const, value: null, source: null, sampledAt: null, reason: 'not-readable' }, simulationDistance: { status: 'unavailable' as const, value: null, source: null, sampledAt: null, reason: 'not-readable' }, fieldSources: {} as never };
function renderWithQuery(node: ReactNode) {
  const client = new QueryClient({ defaultOptions: { queries: { retry: false }, mutations: { retry: false } } });
  return render(<QueryClientProvider client={client}>{node}</QueryClientProvider>);
}

describe('Worlds 与备份初版页面', () => {
  beforeEach(() => { cleanup(); sessionStorage.clear(); vi.clearAllMocks(); });
  it('keeps the local operation queue and schedule history available when legacy backup listing fails', async () => {
    vi.mocked(api.backups).mockRejectedValueOnce(new ApiClientError('Fixture catalog unavailable', 'http', 409));
    const queued = { id: 'waiting-backup', kind: 'backup', state: 'queued', step: 'waiting',
      serverId: server.server.id, createdAt: meta.generatedAt, updatedAt: meta.generatedAt, progress: null, error: null, result: null } as const;
    vi.mocked(api.worldOperationQueue).mockResolvedValueOnce({ data: { items: [queued], active: null, recent: [] }, meta });
    vi.mocked(api.cancelWorldOperation).mockResolvedValueOnce({ data: { ...queued, state: 'interrupted', step: 'cancelled' }, meta });
    renderWithQuery(<MemoryRouter><WorldsBackupsWorkspace server={server as never} initialTab="history" /></MemoryRouter>);
    expect(await screen.findByText('Fixture catalog unavailable')).toBeVisible();
    expect(screen.getByText('最近执行')).toBeVisible();
    fireEvent.click(screen.getByText('最近执行'));
    expect(await screen.findByText('尚无计划执行记录。')).toBeVisible();
    fireEvent.click(screen.getByRole('button', { name: '取消等待' }));
    await waitFor(() => expect(api.cancelWorldOperation).toHaveBeenCalledExactlyOnceWith(server.server.id, queued.id));
    await waitFor(() => expect(screen.queryByRole('button', { name: '取消等待' })).not.toBeInTheDocument());
  });
  it('shows current progress and recent results without offering cancellation of finished work', async () => {
    vi.mocked(api.backups).mockResolvedValue({ data: { items: [], nextCursor: null }, meta } as never);
    vi.mocked(api.worldOperationQueue).mockResolvedValueOnce({ data: { items: [],
      active: { id: 'restore-running', kind: 'restore', state: 'running', step: 'staging-world', progress: 40, updatedAt: meta.generatedAt, error: null },
      recent: [{ id: 'failed-after-restart', kind: 'backup', state: 'interrupted', step: 'waiting', progress: null, updatedAt: meta.generatedAt,
        error: { code: 'BACKUP_QUEUE_RESTARTED', message: 'Fixture did not run' } }],
    }, meta });
    renderWithQuery(<BackupsPage server={server as never} />);
    expect(await screen.findByRole('progressbar', { name: '任务进度' })).toHaveAttribute('value', '40');
    fireEvent.click(screen.getByText('最近任务'));
    expect(screen.getByText('BACKUP_QUEUE_RESTARTED')).toBeInTheDocument();
    expect(screen.getByText(/操作未运行/)).toBeInTheDocument();
    expect(screen.queryByRole('button', { name: '取消等待的操作' })).not.toBeInTheDocument();
  });
  it('opens world recovery for an interrupted replacement from this instance’s history', async () => {
    const original = currentLanguage();
    await i18n.changeLanguage('en');
    try {
      vi.mocked(api.backups).mockResolvedValue({ data: { items: [], nextCursor: null }, meta } as never);
      vi.mocked(api.worldOperationQueue).mockResolvedValueOnce({ data: { items: [], active: null, recent: [
        { id: 'interrupted-replacement', kind: 'world-replace', state: 'interrupted', step: 'recovery-required', progress: null,
          updatedAt: meta.generatedAt, error: { code: 'RECOVERY_REQUIRED', message: 'Interrupted' } },
        { id: 'restarted-backup', kind: 'backup', state: 'interrupted', step: 'waiting', progress: null,
          updatedAt: meta.generatedAt, error: { code: 'BACKUP_QUEUE_RESTARTED', message: 'Did not run' } },
      ] }, meta });
      const recovering = { ...server, status: { ...server.status, recoveryRequired: true } };
      renderWithQuery(<MemoryRouter initialEntries={['/backups?server=vanilla-local']}>
        <WorldsBackupsWorkspace server={recovering} initialTab="history" />
      </MemoryRouter>);
      fireEvent.click(await screen.findByText('Recent tasks', { exact: true }));
      fireEvent.click(screen.getByRole('button', { name: 'Open world recovery' }));
      expect(screen.getByRole('tab', { name: 'Import world' })).toHaveAttribute('aria-selected', 'true');
      expect(api.cancelWorldOperation).not.toHaveBeenCalled();
    } finally { await i18n.changeLanguage(original); }
  });
  it('keeps the manual backup draft when switching tabs and preserves the selected server in the URL', async () => {
    vi.mocked(api.backups).mockResolvedValue({ data: { items: [], nextCursor: null }, meta } as never);
    vi.mocked(api.worlds).mockResolvedValue({ data: { items: [world] }, meta } as never);
    function CurrentUrl() { return <output>{useLocation().search}</output>; }
    renderWithQuery(<MemoryRouter initialEntries={['/backups?server=vanilla-local']}>
      <WorldsBackupsWorkspace server={server as never} initialTab="history" /><CurrentUrl />
    </MemoryRouter>);
    const history = screen.getByRole('tab', { name: '任务与历史' });
    expect(history).toHaveAttribute('aria-selected', 'true');
    fireEvent.change(screen.getByRole('textbox', { name: '备份备注' }), { target: { value: 'Keep this draft' } });
    fireEvent.keyDown(history, { key: 'Home' });
    expect(screen.getByRole('tab', { name: '世界存档' })).toHaveFocus();
    expect(screen.getByText('?server=vanilla-local&tab=worlds')).toBeInTheDocument();
    expect(screen.queryByRole('textbox', { name: '备份备注' })).not.toBeInTheDocument();
    fireEvent.click(history);
    expect(screen.getByRole('textbox', { name: '备份备注' })).toHaveValue('Keep this draft');
    expect(screen.getByText('?server=vanilla-local')).toBeInTheDocument();
  });
  it.each([false, true])('allows queuing archive only without recovery (recovery=%s)', async recoveryRequired => {
    vi.mocked(api.worlds).mockResolvedValue({ data: { items: [{ ...world, worldRevision: 'a'.repeat(64) }] }, meta } as never);
    vi.mocked(api.archiveWorld).mockResolvedValue({ data: { operation: { id: 'archive-id' } }, meta } as never);
    vi.mocked(api.operation).mockResolvedValue({ data: { state: 'queued', step: 'waiting', error: null }, meta } as never);
    const busy = { ...server, status: { ...server.status, activeOperationId: 'current-op', recoveryRequired },
      readiness: { ...server.readiness as object, worldChanges: { allowed: false, reason: recoveryRequired ? 'recovery-required' : 'operation-active' } } };
    renderWithQuery(<WorldsPage server={busy as never} />);
    fireEvent.change(await screen.findByLabelText('输入世界名确认归档'), { target: { value: 'world' } });
    fireEvent.click(screen.getByLabelText('我确认归档完整世界集，并允许必要停服'));
    const submit = screen.getByRole('button', { name: '确认归档并保持停服' });
    if (recoveryRequired) { expect(submit).toBeDisabled(); return; }
    expect(submit).toBeEnabled();
    fireEvent.click(submit);
    await waitFor(() => expect(api.archiveWorld).toHaveBeenCalledTimes(1));
    expect(await screen.findByText('正在等待实例空闲…')).toBeInTheDocument();
  });
  it('shows a waiting manual backup for a busy stopped instance', async () => {
    vi.mocked(api.backups).mockResolvedValue({ data: { items: [], nextCursor: null }, meta } as never);
    vi.mocked(api.createBackup).mockResolvedValue({ data: { operation: { id: 'backup-id', state: 'queued', step: 'waiting' } }, meta } as never);
    vi.mocked(api.operation).mockResolvedValue({ data: { state: 'queued', step: 'waiting', error: null }, meta } as never);
    const busy = { ...server, status: { ...server.status, activeOperationId: 'another-op' },
      readiness: { ...server.readiness as object, backup: { allowed: false, reason: 'operation-active' } } };
    renderWithQuery(<BackupsPage server={busy as never} />);
    fireEvent.click(await screen.findByRole('button', { name: '创建备份' }));
    expect(await screen.findByText('正在等待实例空闲…')).toBeInTheDocument();
    expect(api.createBackup).toHaveBeenCalledTimes(1);
  });
  const backup = { id: '123e4567-e89b-42d3-a456-426614174000', serverId: 'vanilla-local', scope: 'world-set',
    kind: 'manual', label: 'World backup', createdAt: meta.generatedAt, minecraftVersion: '26.3', fileCount: 2, sizeBytes: 100 };
  it('rereads the staging list after an ambiguous restore response without resending it', async () => {
    const original = currentLanguage();
    await i18n.changeLanguage('en');
    try {
      vi.mocked(api.backups).mockResolvedValue({ data: { items: [backup], nextCursor: null,
        stageWorldAvailable: true, directRestoreBlocked: true }, meta } as never);
      vi.mocked(api.stageLegacyBackup).mockRejectedValueOnce(new ApiClientError('Response lost', 'network'));
      vi.mocked(api.worldImportUploads).mockResolvedValueOnce({ data: { items: [], occupiedSlots: 0, limit: 3 }, meta });
      renderWithQuery(<MemoryRouter initialEntries={['/backups?server=vanilla-local']}>
        <WorldsBackupsWorkspace server={server as never} initialTab="history" />
      </MemoryRouter>);
      fireEvent.click(screen.getByRole('tab', { name: /^Import world$/u }));
      await waitFor(() => expect(api.worldImportUploads).toHaveBeenCalledTimes(1));
      fireEvent.click(screen.getByRole('tab', { name: /^Tasks and history$/u }));
      vi.mocked(api.worldImportUploads).mockResolvedValueOnce({ data: { items: [{
        id: '22222222-2222-4222-8222-222222222222', state: 'validated', discardAllowed: false, revision: 'a'.repeat(64),
      }], occupiedSlots: 1, limit: 3 }, meta });
      fireEvent.click(await screen.findByRole('button', { name: 'Stage legacy backup for restore' }));
      expect(await screen.findByRole('alert')).toHaveTextContent('The staging result is unknown.');
      fireEvent.click(screen.getByRole('button', { name: 'Check staged worlds' }));
      expect(await screen.findByText('22222222-2222-4222-8222-222222222222')).toBeVisible();
      expect(api.worldImportUploads).toHaveBeenCalledTimes(2);
      expect(api.stageLegacyBackup).toHaveBeenCalledTimes(1);
    } finally {
      await i18n.changeLanguage(original);
    }
  });
  it('offers staged restore only when the server has registered world identities', async () => {
    vi.mocked(api.backups).mockResolvedValue({ data: { items: [backup], nextCursor: null,
      stageWorldAvailable: true, directRestoreBlocked: true }, meta } as never);
    renderWithQuery(<BackupsPage server={server as never} embedded onLegacyStage={() => {}} />);
    expect(await screen.findByRole('button', { name: i18n.t('worldwork.backup.stageLegacy') })).toBeEnabled();
    expect(screen.getByText(i18n.t('worldwork.backup.stagedRestoreRequired'))).toBeInTheDocument();
    expect(screen.queryByText(i18n.t('worldwork.backup.directLegacy'))).not.toBeInTheDocument();
  });
  it('switches locale without resetting a draft and pluralizes file counts', async () => {
    vi.mocked(api.backups).mockResolvedValue({ data: { items: [
      { ...backup, fileCount: 1 },
      { ...backup, id: 'second', fileCount: 3, label: 'Second backup' },
    ], nextCursor: null }, meta } as never);
    const original = currentLanguage();
    try {
      renderWithQuery(<BackupsPage server={server as never} />);
      fireEvent.change(screen.getByRole('textbox', { name: '备份备注' }), { target: { value: 'Keep 世界' } });
      await act(async () => { await i18n.changeLanguage('en'); });
      expect(screen.getByRole('textbox', { name: 'Backup note' })).toHaveValue('Keep 世界');
      expect(await screen.findByText(/· 1 file ·/)).toBeInTheDocument();
      expect(screen.getByText(/· 3 files ·/)).toBeInTheDocument();
      await act(async () => { await i18n.changeLanguage('ja'); });
      expect(screen.getByRole('textbox', { name: 'バックアップのメモ' })).toHaveValue('Keep 世界');
      expect(screen.getByText(/· 3 ファイル ·/)).toBeInTheDocument();
      expect(screen.getByRole('heading', { name: 'Second backup' })).toBeInTheDocument();
    } finally { await act(async () => { await i18n.changeLanguage(original); }); }
  });
  it('世界备份导出成功后提供浏览器下载链接，私有快照没有导出按钮', async () => {
    vi.mocked(api.backups).mockResolvedValue({ data: { items: [backup, { ...backup, id: 'snapshot', scope: 'server-snapshot', kind: 'snapshot' }], nextCursor: null }, meta } as never);
    vi.mocked(api.createBackupExport).mockResolvedValue({ data: { operation: { id: 'export-1', state: 'queued' } }, meta } as never);
    vi.mocked(api.operation).mockResolvedValue({ data: { id: 'export-1', state: 'succeeded', step: 'completed', error: null }, meta } as never);
    vi.mocked(api.backupExport).mockResolvedValue({ data: { backupId: backup.id, state: 'ready', sizeBytes: 200, checksumSha256: '0'.repeat(64) }, meta } as never);
    renderWithQuery(<BackupsPage server={server as never} />);
    fireEvent.click(await screen.findByRole('button', { name: '导出世界备份' }));
    const link = await screen.findByRole('link', { name: '下载世界备份' });
    expect(link).toHaveAttribute('href', `/api/v1/servers/vanilla-local/backups/${backup.id}/download`);
    expect(api.createBackupExport).toHaveBeenCalledWith('vanilla-local', backup.id, expect.any(String));
    expect(screen.getByText('私有服务端快照禁止下载')).toBeInTheDocument();
  });
  it('Ready 后重新校验使用新请求，并显示缓存安全错误', async () => {
    vi.mocked(api.backups).mockResolvedValue({ data: { items: [backup], nextCursor: null }, meta } as never);
    vi.mocked(api.createBackupExport)
      .mockResolvedValueOnce({ data: { operation: { id: 'ready-export', state: 'queued' } }, meta } as never)
      .mockResolvedValueOnce({ data: { operation: { id: 'recheck-export', state: 'queued' } }, meta } as never);
    vi.mocked(api.operation).mockImplementation(async (id) => ({ data: id === 'ready-export'
      ? { id, state: 'succeeded', step: 'completed', error: null }
      : { id, state: 'failed', error: { code: 'EXPORT_LAYOUT_UNSAFE', message: '此备份无法安全导出，请检查备份完整性与世界文件布局。' } }, meta }) as never);
    vi.mocked(api.backupExport).mockResolvedValue({ data: { backupId: backup.id, state: 'ready', sizeBytes: 200, checksumSha256: '0'.repeat(64) }, meta } as never);
    renderWithQuery(<BackupsPage server={server as never} />);
    fireEvent.click(await screen.findByRole('button', { name: '导出世界备份' }));
    const retry = await screen.findByRole('button', { name: '重新校验并下载' });
    expect(screen.getByText(/页面无法确认传输结果/)).toBeInTheDocument();
    const firstKey = vi.mocked(api.createBackupExport).mock.calls[0]![2];
    fireEvent.click(retry);
    expect(await screen.findByRole('alert')).toHaveTextContent('此备份无法安全导出');
    expect(vi.mocked(api.createBackupExport).mock.calls[1]![2]).not.toBe(firstKey);
    expect(screen.queryByRole('link', { name: '下载世界备份' })).not.toBeInTheDocument();
  });
  it('秘密扫描失败显示原因，且不显示下载链接', async () => {
    vi.mocked(api.backups).mockResolvedValue({ data: { items: [backup], nextCursor: null }, meta } as never);
    vi.mocked(api.createBackupExport).mockResolvedValue({ data: { operation: { id: 'export-fail', state: 'queued' } }, meta } as never);
    vi.mocked(api.operation).mockResolvedValue({ data: { state: 'failed', error: { code: 'SENSITIVE_ARCHIVE', message: '导出被阻止：检测到敏感信息。' } }, meta } as never);
    renderWithQuery(<BackupsPage server={server as never} />);
    fireEvent.click(await screen.findByRole('button', { name: '导出世界备份' }));
    expect(await screen.findByRole('alert')).toHaveTextContent('检测到敏感信息');
    expect(screen.queryByRole('link', { name: '下载世界备份' })).not.toBeInTheDocument();
  });
  it('导出提交断线后复用同一幂等键', async () => {
    vi.mocked(api.backups).mockResolvedValue({ data: { items: [backup], nextCursor: null }, meta } as never);
    vi.mocked(api.createBackupExport).mockRejectedValue(new ApiClientError('网络断开', 'network'));
    renderWithQuery(<BackupsPage server={server as never} />);
    fireEvent.click(await screen.findByRole('button', { name: '导出世界备份' }));
    await screen.findByRole('alert');
    const firstKey = vi.mocked(api.createBackupExport).mock.calls[0]![2];
    fireEvent.click(screen.getByRole('button', { name: '用相同请求确认导出' }));
    await waitFor(() => expect(api.createBackupExport).toHaveBeenCalledTimes(2));
    expect(vi.mocked(api.createBackupExport).mock.calls[1]![2]).toBe(firstKey);
  });
  it('只显示后端确认的世界元数据和不可用值', async () => {
    vi.mocked(api.worlds).mockResolvedValue({ data: { items: [world] }, meta } as never);
    renderWithQuery(<WorldsPage server={server as never} />);
    expect(await screen.findByRole('heading', { name: 'world' })).toBeInTheDocument();
    expect(screen.getAllByText('不可用', { exact: true }).length).toBeGreaterThan(0);
    expect(screen.getByText('1.0 MiB')).toBeInTheDocument();
  });

  it('停止中的实例可以提交明确的 world-set 手动备份', async () => {
    vi.mocked(api.backups).mockResolvedValue({ data: { items: [], nextCursor: null }, meta } as never);
    vi.mocked(api.createBackup).mockResolvedValue({ data: { operation: { id: 'op-1', state: 'queued' } }, meta } as never);
    renderWithQuery(<BackupsPage server={server as never} />);
    fireEvent.change(await screen.findByLabelText('备份备注'), { target: { value: 'Before changes' } });
    fireEvent.click(screen.getByRole('button', { name: '创建备份' }));
    await waitFor(() => expect(api.createBackup).toHaveBeenCalledWith('vanilla-local', { scope: 'world-set', allowStop: false, label: 'Before changes' }, expect.any(String)));
    expect(screen.getByText(/服务端快照不能恢复或下载/)).toBeInTheDocument();
  });

  it('响应不确定时保留 payload 与幂等键并使用相同请求重试', async () => {
    vi.mocked(api.backups).mockResolvedValue({ data: { items: [], nextCursor: null }, meta } as never);
    vi.mocked(api.createBackup).mockRejectedValueOnce(new Error('network failure'))
      .mockResolvedValueOnce({ data: { operation: { id: 'op-2', state: 'queued' } }, meta } as never);
    vi.mocked(api.operation).mockResolvedValue({ data: { state: 'succeeded' } } as never);
    const firstRender = renderWithQuery(<BackupsPage server={server as never} />);
    fireEvent.change(await screen.findByLabelText('备份备注'), { target: { value: 'Same request' } });
    fireEvent.click(screen.getByRole('button', { name: '创建备份' }));
    await waitFor(() => expect(api.createBackup).toHaveBeenCalledTimes(1));
    const first = vi.mocked(api.createBackup).mock.calls[0]!;
    expect(sessionStorage.getItem('mcsm.pendingBackup.vanilla-local')).toContain(first[2]);
    firstRender.unmount();
    renderWithQuery(<BackupsPage server={server as never} />);
    fireEvent.click(await screen.findByRole('button', { name: '用相同请求确认备份状态' }));
    await waitFor(() => expect(api.createBackup).toHaveBeenCalledTimes(2));
    const second = vi.mocked(api.createBackup).mock.calls[1]!;
    expect(second[1]).toEqual(first[1]);
    expect(second[2]).toBe(first[2]);
  });

  it('过期请求不再被当成状态查询，并要求创建新请求', async () => {
    const stale = { key: '123e4567-e89b-42d3-a456-426614174000', serverId: 'vanilla-local',
      savedAt: Date.now() - 25 * 60 * 60 * 1_000, body: { scope: 'world-set', allowStop: true } };
    sessionStorage.setItem('mcsm.pendingBackup.vanilla-local', JSON.stringify(stale));
    vi.mocked(api.backups).mockResolvedValue({ data: { items: [], nextCursor: null }, meta } as never);
    vi.mocked(api.createBackup).mockResolvedValue({ data: { operation: { id: 'op-3', state: 'queued' } }, meta } as never);
    vi.mocked(api.operation).mockResolvedValue({ data: { state: 'succeeded' } } as never);
    renderWithQuery(<BackupsPage server={server as never} />);
    expect(await screen.findByText(/超过 24 小时有效期/)).toBeInTheDocument();
    fireEvent.click(screen.getByRole('button', { name: '创建备份' }));
    await waitFor(() => expect(api.createBackup).toHaveBeenCalledTimes(1));
    expect(vi.mocked(api.createBackup).mock.calls[0]![2]).not.toBe(stale.key);
  });

  it('明确的 API 拒绝会释放 pending 请求以便修正后重发', async () => {
    vi.mocked(api.backups).mockResolvedValue({ data: { items: [], nextCursor: null }, meta } as never);
    vi.mocked(api.createBackup).mockRejectedValueOnce(new ApiClientError('当前实例不允许停服', 'http', 409, 'SERVER_MUST_BE_STOPPED'));
    renderWithQuery(<BackupsPage server={server as never} />);
    fireEvent.click(await screen.findByRole('button', { name: '创建备份' }));
    await waitFor(() => expect(sessionStorage.getItem('mcsm.pendingBackup.vanilla-local')).toBeNull());
    expect(screen.getByLabelText('备份备注')).not.toBeDisabled();
  });
});
