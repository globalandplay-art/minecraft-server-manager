import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { act, cleanup, fireEvent, render, screen, waitFor, within } from '@testing-library/react';
import { afterEach, expect, it, vi } from 'vitest';
import { ApiClientError, api } from '../api';
import { i18n } from '../i18n';
import { ResticBackups } from './ResticBackups';

vi.mock('../api', async original => ({ ...await original<typeof import('../api')>(), api: {
  resticStatus: vi.fn(), connectRestic: vi.fn(), disconnectRestic: vi.fn(), worldLibrary: vi.fn(), resticSnapshots: vi.fn(), stageResticRestore: vi.fn(), resticQueue: vi.fn(),
  createResticBackup: vi.fn(), resticMaintenance: vi.fn(), operation: vi.fn(),
} }));
vi.mock('./WorldReplacement', () => ({ WorldReplacement: ({ uploadId, onLifecycle }: { uploadId: string; onLifecycle: () => void }) =>
  <button onClick={onLifecycle}>{uploadId}</button> }));
afterEach(() => { cleanup(); sessionStorage.clear(); vi.resetAllMocks(); });

it('disconnects the observed repository only after confirmation', async () => {
  await i18n.changeLanguage('en');
  const meta = { requestId: 'fixture', generatedAt: '2026-11-24T00:00:00Z', mode: 'local' as const };
  const bound = { repositoryId: 'a'.repeat(64), directoryIdentity: 'b'.repeat(64) };
  const disconnected = { data: { configured: true, connected: false }, meta };
  vi.mocked(api.resticStatus).mockResolvedValue({ data: { configured: true, connected: true, ...bound }, meta });
  vi.mocked(api.resticMaintenance).mockResolvedValue({ data: { state: 'idle' }, meta });
  vi.mocked(api.disconnectRestic).mockImplementationOnce(async () => {
    vi.mocked(api.resticStatus).mockResolvedValue(disconnected);
    return disconnected;
  });
  const confirm = vi.spyOn(window, 'confirm').mockReturnValueOnce(false).mockReturnValueOnce(true);
  try {
    render(<QueryClientProvider client={new QueryClient()}><ResticBackups serverId="one" stopped section="repository" /></QueryClientProvider>);
    const button = await screen.findByRole('button', { name: 'Disconnect repository' });
    fireEvent.click(button);
    expect(api.disconnectRestic).not.toHaveBeenCalled();
    fireEvent.click(button);
    expect(await screen.findByLabelText('Repository password')).toHaveValue('');
    expect(api.disconnectRestic).toHaveBeenCalledExactlyOnceWith({ ...bound, confirm: true });
  } finally { confirm.mockRestore(); }
});

it('checks a session connection after a lost response without resending credentials', async () => {
  await i18n.changeLanguage('en');
  const meta = { requestId: 'fixture', generatedAt: '2026-11-24T00:00:00Z', mode: 'local' as const };
  vi.mocked(api.resticStatus).mockResolvedValue({ data: { configured: true, connected: false }, meta });
  vi.mocked(api.connectRestic).mockRejectedValueOnce(new ApiClientError('connection lost', 'network'));
  render(<QueryClientProvider client={new QueryClient()}><ResticBackups serverId="one" stopped section="repository" /></QueryClientProvider>);
  fireEvent.change(await screen.findByLabelText('Absolute local repository path'), { target: { value: 'D:/backups' } });
  const password = screen.getByLabelText('Repository password');
  fireEvent.change(password, { target: { value: 'isolated-test-password' } });
  fireEvent.submit(password.closest('form')!);
  await screen.findByRole('alert');
  expect(password).toHaveValue('');
  vi.mocked(api.resticStatus).mockResolvedValue({ data: { configured: true, connected: true }, meta });
  fireEvent.click(screen.getByRole('button', { name: 'Check repository connection' }));
  expect(await screen.findByText('Repository connected')).toBeVisible();
  expect(api.connectRestic).toHaveBeenCalledTimes(1);
  expect(screen.queryByRole('alert')).not.toBeInTheDocument();
});

it('preserves a newer pending backup when a response from a previous mount arrives late', async () => {
  await i18n.changeLanguage('en');
  const meta = { requestId: 'fixture', generatedAt: '2026-11-24T00:00:00Z', mode: 'local' as const };
  const repositoryId = 'a'.repeat(64), directoryIdentity = 'b'.repeat(64), worldId = 'logical-world';
  const scope = `lt.pendingResticBackup.${JSON.stringify(['one', worldId, repositoryId, directoryIdentity])}`;
  vi.mocked(api.resticStatus).mockResolvedValue({ data: { configured: true, connected: true, repositoryId, directoryIdentity }, meta });
  vi.mocked(api.resticMaintenance).mockResolvedValue({ data: { state: 'idle' }, meta });
  vi.mocked(api.worldLibrary).mockResolvedValue({ data: { serverId: 'one', state: 'ready', activeWorldId: worldId,
    items: [{ worldId, levelName: 'test-world', state: 'present' }] }, meta } as Awaited<ReturnType<typeof api.worldLibrary>>);
  vi.mocked(api.resticSnapshots).mockResolvedValue({ data: { items: [] }, meta });
  const operation = { id: 'accepted-backup', kind: 'backup', state: 'succeeded', step: 'completed', serverId: 'one',
    createdAt: meta.generatedAt, updatedAt: meta.generatedAt, progress: null, error: null, result: null } as const;
  const accepted = { data: { operation }, meta };
  vi.mocked(api.operation).mockResolvedValue({ data: operation, meta });
  let resolveOld!: (value: typeof accepted) => void;
  vi.mocked(api.createResticBackup).mockImplementationOnce(() => new Promise(resolve => { resolveOld = resolve; }))
    .mockResolvedValueOnce(accepted).mockRejectedValueOnce(new ApiClientError('connection lost', 'network'));
  const show = () => render(<QueryClientProvider client={new QueryClient()}><ResticBackups serverId="one" stopped section="snapshots" /></QueryClientProvider>);
  const first = show();
  fireEvent.click(await screen.findByRole('button', { name: 'Create restic snapshot' }));
  const firstRequest = sessionStorage.getItem(scope);
  expect(firstRequest).not.toBeNull();
  first.unmount();
  show();
  fireEvent.click(await screen.findByRole('button', { name: 'Confirm backup with original request' }));
  await screen.findByText('Snapshot created.');
  expect(vi.mocked(api.createResticBackup).mock.calls[1]).toEqual(vi.mocked(api.createResticBackup).mock.calls[0]);
  fireEvent.click(screen.getByRole('button', { name: 'Create restic snapshot' }));
  await screen.findByRole('button', { name: 'Confirm backup with original request' });
  const newer = sessionStorage.getItem(scope);
  expect(newer).not.toBeNull();
  expect(newer).not.toBe(firstRequest);
  await act(async () => resolveOld(accepted));
  expect(sessionStorage.getItem(scope)).toBe(newer);
});

it('requires explicit dismissal of an expired backup request and sends no command on dismissal', async () => {
  await i18n.changeLanguage('en');
  const meta = { requestId: 'fixture', generatedAt: '2026-11-24T00:00:00Z', mode: 'local' as const };
  const repositoryId = 'a'.repeat(64), directoryIdentity = 'b'.repeat(64), worldId = 'logical-world';
  const scope = `lt.pendingResticBackup.${JSON.stringify(['one', worldId, repositoryId, directoryIdentity])}`;
  sessionStorage.setItem(scope, JSON.stringify({ key: crypto.randomUUID(), savedAt: Date.now() - 25 * 60 * 60 * 1000 }));
  vi.mocked(api.resticStatus).mockResolvedValue({ data: { configured: true, connected: true, repositoryId, directoryIdentity }, meta });
  vi.mocked(api.resticMaintenance).mockResolvedValue({ data: { state: 'idle' }, meta });
  vi.mocked(api.worldLibrary).mockResolvedValue({ data: { serverId: 'one', state: 'ready', activeWorldId: worldId,
    items: [{ worldId, levelName: 'test-world', state: 'present' }] }, meta } as Awaited<ReturnType<typeof api.worldLibrary>>);
  vi.mocked(api.resticSnapshots).mockResolvedValue({ data: { items: [] }, meta });
  const confirm = vi.spyOn(window, 'confirm').mockReturnValueOnce(false).mockReturnValueOnce(true);
  try {
    render(<QueryClientProvider client={new QueryClient()}><ResticBackups serverId="one" stopped section="snapshots" /></QueryClientProvider>);
    expect(await screen.findByRole('button', { name: 'Confirm backup with original request' })).toBeDisabled();
    const dismiss = screen.getByRole('button', { name: 'Dismiss expired request' });
    fireEvent.click(dismiss);
    expect(sessionStorage.getItem(scope)).not.toBeNull();
    fireEvent.click(dismiss);
    expect(sessionStorage.getItem(scope)).toBeNull();
    expect(screen.getByRole('button', { name: 'Create restic snapshot' })).toBeEnabled();
    expect(api.createResticBackup).not.toHaveBeenCalled();
  } finally { confirm.mockRestore(); }
});

it('orders the connected world snapshots with legacy backups, keeping their own actions', async () => {
  await i18n.changeLanguage('en');
  const meta = { requestId: 'fixture', generatedAt: '2026-11-24T00:00:00Z', mode: 'local' as const };
  vi.mocked(api.resticStatus).mockResolvedValue({ data: { configured: true, connected: true }, meta });
  vi.mocked(api.worldLibrary).mockResolvedValue({ data: { serverId: 'one', state: 'ready', activeWorldId: 'logical-world',
    items: [{ worldId: 'logical-world', levelName: 'test-world', state: 'present' }] }, meta } as Awaited<ReturnType<typeof api.worldLibrary>>);
  vi.mocked(api.resticSnapshots).mockResolvedValue({ data: { items: [{
    snapshotId: 'b'.repeat(64), createdAt: '2026-11-23T10:00:00Z', parentId: null, processedBytes: 1200, transferredBytes: 900,
  }] }, meta });
  vi.mocked(api.stageResticRestore).mockResolvedValue({ data: { id: 'staged-upload' }, meta } as Awaited<ReturnType<typeof api.stageResticRestore>>);
  const refresh = vi.fn(), legacyRestore = vi.fn();
  const legacyHistory = { fetching: false, notice: null, refresh, rows: [
    { id: 'legacy:older', createdAt: '2026-11-22T10:00:00Z', content: <button onClick={legacyRestore}>Legacy older</button> },
    { id: 'legacy:newer', createdAt: '2026-11-23T12:00:00+01:00', content: <span>Legacy newer</span> },
  ] };
  render(<QueryClientProvider client={new QueryClient()}><ResticBackups serverId="one" stopped section="snapshots" legacyHistory={legacyHistory} /></QueryClientProvider>);
  const list = await screen.findByRole('list', { name: 'Backup history' });
  await within(list).findByText('bbbbbbbb');
  const [first, second, third] = within(list).getAllByRole('listitem');
  expect(first).toHaveTextContent('Legacy newer');
  expect(second).toHaveTextContent('restic · test-world');
  fireEvent.click(within(third!).getByRole('button', { name: 'Legacy older' }));
  expect(legacyRestore).toHaveBeenCalledTimes(1);
  expect(api.stageResticRestore).not.toHaveBeenCalled();
  fireEvent.click(within(second!).getByRole('button', { name: 'Prepare restore' }));
  expect(api.stageResticRestore).toHaveBeenCalledWith('one', 'logical-world', 'b'.repeat(64), 'replace');
  await screen.findByText('staged-upload');
  vi.mocked(api.resticStatus).mockResolvedValue({ data: { configured: true, connected: false }, meta });
  fireEvent.click(screen.getByRole('button', { name: 'Refresh' }));
  expect(refresh).toHaveBeenCalledTimes(1);
  await screen.findByText('Connect the repository in Backup settings to see restic restore points.');
  expect(screen.queryByRole('button', { name: 'Create restic snapshot' })).not.toBeInTheDocument();
  expect(screen.queryByRole('button', { name: 'Prepare restore' })).not.toBeInTheDocument();
  expect(within(list).getAllByRole('listitem')).toHaveLength(2);
});

it('clears the session password and requires the existing replacement confirmation after staging', async () => {
  await i18n.changeLanguage('en');
  const meta = { requestId: 'fixture', generatedAt: '2026-11-24T00:00:00Z', mode: 'local' as const };
  let connected = false;
  vi.mocked(api.resticStatus).mockImplementation(async () => ({ data: { configured: true, connected }, meta }));
  vi.mocked(api.connectRestic).mockImplementation(async () => {
    connected = true;
    return { data: { configured: true, connected }, meta };
  });
  vi.mocked(api.worldLibrary).mockResolvedValue({ data: {
    serverId: 'one', state: 'ready', activeWorldId: 'logical-world', revision: 'a'.repeat(64), mutationsAvailable: true,
    items: [{ worldId: 'logical-world', levelName: 'test-world', state: 'present' }],
  }, meta } as Awaited<ReturnType<typeof api.worldLibrary>>);
  vi.mocked(api.resticSnapshots).mockResolvedValue({ data: { items: [{
    snapshotId: 'b'.repeat(64), createdAt: meta.generatedAt, parentId: null, processedBytes: 1200, transferredBytes: 900,
  }] }, meta });
  vi.mocked(api.resticQueue).mockResolvedValue({ data: { items: [] }, meta });
  vi.mocked(api.stageResticRestore).mockResolvedValue({ data: { id: 'staged-upload' }, meta } as Awaited<ReturnType<typeof api.stageResticRestore>>);
  const client = new QueryClient({ defaultOptions: { queries: { retry: false } } });
  const invalidate = vi.spyOn(client, 'invalidateQueries');
  render(<QueryClientProvider client={client}><ResticBackups serverId="one" stopped /></QueryClientProvider>);
  const password = await screen.findByLabelText('Repository password');
  fireEvent.change(screen.getByLabelText('Absolute local repository path'), { target: { value: 'D:\\LT-backups' } });
  fireEvent.change(password, { target: { value: 'fixture-only' } });
  fireEvent.click(screen.getByRole('button', { name: 'Connect existing repository' }));
  expect(password).toHaveValue('');
  await waitFor(() => expect(api.connectRestic).toHaveBeenCalledWith({ directory: 'D:\\LT-backups', password: 'fixture-only', initialize: false }));
  fireEvent.click(await screen.findByRole('button', { name: 'Prepare restore' }));
  expect(await screen.findByText('staged-upload')).toBeInTheDocument();
  expect(api.stageResticRestore).toHaveBeenCalledWith('one', 'logical-world', 'b'.repeat(64), 'replace');
  fireEvent.click(screen.getByRole('button', { name: 'staged-upload' }));
  expect(invalidate.mock.calls).toEqual([[{ queryKey: ['restic-world-library', 'one'] }]]);
});
