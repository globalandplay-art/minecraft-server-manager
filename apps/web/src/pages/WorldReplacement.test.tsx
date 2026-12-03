import { act, cleanup, fireEvent, render, screen, waitFor } from '@testing-library/react';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { afterEach, beforeEach, expect, it, vi } from 'vitest';
import { api } from '../api';
import { i18n } from '../i18n';
import { WorldReplacement } from './WorldReplacement';

vi.mock('../api', async load => ({ ...await load<typeof import('../api')>(), api: {
  worldReplacementPlan: vi.fn(), replaceWorld: vi.fn(), verifyWorldReplacement: vi.fn(), inspectWorldReplacement: vi.fn(),
  rollbackWorldReplacement: vi.fn(), pendingRollbackPredecessor: vi.fn(), pendingReplacementInspection: vi.fn(), operation: vi.fn(), worldLibrary: vi.fn()
} }));
const uploadId = '11111111-1111-4111-8111-111111111111', operationId = '22222222-2222-4222-8222-222222222222';
const previousId = 'worldv2-33333333-3333-4333-8333-333333333333', nextId = 'worldv2-44444444-4444-4444-8444-444444444444';
const meta = { requestId: 'test', generatedAt: '2026-10-27T00:00:00.000Z', mode: 'local' as const };
const plan = { mode: 'replace' as const, uploadId, uploadRevision: 'a'.repeat(64), libraryRevision: 'b'.repeat(64),
  currentWorldId: previousId, currentWorldName: 'world', currentWorldRevision: 'c'.repeat(64), currentContentRevision: 'd'.repeat(64),
  propertiesRevision: 'e'.repeat(64), minecraftVersion: '26.3', fileCount: 1, sizeBytes: 128, executionAvailable: true,
  unavailableReason: null, serverMustBeStopped: true as const, requiresProtectedBackup: true as const };
const body = { uploadId, uploadRevision: plan.uploadRevision, libraryRevision: plan.libraryRevision, currentWorldId: previousId,
  currentWorldRevision: plan.currentWorldRevision, currentContentRevision: plan.currentContentRevision, propertiesRevision: plan.propertiesRevision, confirmWorldName: 'world' };
const operation = { id: operationId, serverId: 'server-a', kind: 'world-replace' as const, state: 'succeeded' as const, step: 'committed',
  progress: 100, createdAt: meta.generatedAt, updatedAt: meta.generatedAt, result: { resourceId: nextId, rollbackAvailable: false }, error: null };
const library = { serverId: 'server-a', state: 'ready' as const, reason: null, revision: 'f'.repeat(64), activeWorldId: nextId, mutationsAvailable: false,
  items: [{ worldId: nextId, levelName: 'world', state: 'present' as const, origin: 'import' as const, createdAt: meta.generatedAt, legacySlotId: null, legacyBackupAssociation: 'unverified' as const },
    { worldId: previousId, levelName: 'world', state: 'retired' as const, origin: 'legacy-observation' as const, createdAt: meta.generatedAt, legacySlotId: null, legacyBackupAssociation: 'unverified' as const }] };
const storageKey = 'lt.pendingWorldReplacement.server-a', clients: QueryClient[] = [];
function view(serverId = 'server-a', recoveryRequired = false) {
  const client = new QueryClient({ defaultOptions: { queries: { retry: false }, mutations: { retry: false } } }); clients.push(client);
  const wrap = (id: string, gated = recoveryRequired) => <QueryClientProvider client={client}><WorldReplacement serverId={id} uploadId={uploadId} recoveryRequired={gated} /></QueryClientProvider>;
  return { ...render(wrap(serverId)), wrap };
}
async function prepare() {
  fireEvent.click(screen.getByText('Replace current world (confirmation required)'));
  fireEvent.click(screen.getByRole('button', { name: 'Check replacement plan' }));
  await screen.findByLabelText('Type the current world name to confirm replacement');
  fireEvent.change(screen.getByLabelText('Type the current world name to confirm replacement'), { target: { value: 'world' } });
}
async function submit() { await prepare(); fireEvent.click(screen.getByRole('button', { name: 'Confirm world replacement' })); }
beforeEach(async () => {
  sessionStorage.clear(); await i18n.changeLanguage('en');
  vi.mocked(api.worldReplacementPlan).mockResolvedValue({ data: plan, meta });
  vi.mocked(api.replaceWorld).mockResolvedValue({ data: { operation }, meta });
  vi.mocked(api.operation).mockResolvedValue({ data: operation, meta });
  vi.mocked(api.verifyWorldReplacement).mockResolvedValue({ data: operation, meta });
  vi.mocked(api.worldLibrary).mockResolvedValue({ data: library, meta });
  vi.mocked(api.pendingReplacementInspection).mockResolvedValue({ data: null, meta });
  vi.mocked(api.pendingRollbackPredecessor).mockResolvedValue({ data: null, meta });
  vi.spyOn(window, 'confirm').mockReturnValue(true);
});
afterEach(() => { cleanup(); clients.splice(0).forEach(client => client.clear()); vi.restoreAllMocks(); vi.clearAllMocks(); sessionStorage.clear(); });
it('keeps replacement disabled when the backend only offers preview', async () => {
  vi.mocked(api.worldReplacementPlan).mockResolvedValue({ data: { ...plan, executionAvailable: false, unavailableReason: 'REPLACEMENT_TRANSACTION_PENDING' }, meta });
  view(); fireEvent.click(screen.getByText('Replace current world (confirmation required)'));
  fireEvent.click(screen.getByRole('button', { name: 'Check replacement plan' }));
  await screen.findByText(/Replacement execution is not enabled/);
  expect(screen.queryByRole('button', { name: 'Confirm world replacement' })).not.toBeInTheDocument(); expect(api.replaceWorld).not.toHaveBeenCalled();
});
it('shows protection backup progress without offering verification before completion', async () => {
  vi.mocked(api.operation).mockResolvedValue({ data: { ...operation, state: 'running', step: 'replacement-preparing-guard', progress: null, result: null }, meta });
  view(); await submit();
  expect(await screen.findByText('Preparing and checking a protection backup of the current world…')).toBeInTheDocument();
  expect(screen.queryByRole('button', { name: 'Verify saved replacement result' })).not.toBeInTheDocument();
});
it('requires exact name, persists the immutable request before sending once and verifies explicitly', async () => {
  vi.mocked(api.replaceWorld).mockImplementation(async (serverId, approval, key) => {
    expect(JSON.parse(sessionStorage.getItem(storageKey)!)).toEqual({ version: 1, serverId, body: approval, key }); return { data: { operation }, meta };
  });
  view(); await prepare();
  fireEvent.change(screen.getByLabelText('Type the current world name to confirm replacement'), { target: { value: 'World' } });
  expect(screen.getByRole('button', { name: 'Confirm world replacement' })).toBeDisabled();
  fireEvent.change(screen.getByLabelText('Type the current world name to confirm replacement'), { target: { value: 'world' } });
  const button = screen.getByRole('button', { name: 'Confirm world replacement' }); fireEvent.click(button); fireEvent.click(button);
  const verify = await screen.findByRole('button', { name: 'Verify saved replacement result' });
  expect(api.replaceWorld).toHaveBeenCalledTimes(1); expect(api.verifyWorldReplacement).not.toHaveBeenCalled();
  expect(vi.mocked(api.replaceWorld).mock.calls[0]!.slice(0, 2)).toEqual(['server-a', body]);
  expect(screen.queryByText(/Replacement and the new world identity were verified/)).not.toBeInTheDocument();
  fireEvent.click(verify); fireEvent.click(verify); await screen.findByText(/Replacement and the new world identity were verified/);
  expect(api.verifyWorldReplacement).toHaveBeenCalledTimes(1);
  expect(api.verifyWorldReplacement).toHaveBeenCalledWith('server-a', operationId);
  expect(window.confirm).toHaveBeenCalledWith(expect.stringContaining('world'));
});
it('keeps an uncertain request across remount and only resends the same key on explicit action', async () => {
  vi.mocked(api.replaceWorld).mockRejectedValueOnce(new Error('Response lost'));
  const first = view(); await submit(); expect(await screen.findByRole('alert')).toHaveTextContent('An unknown error occurred. Try again later.');
  const saved = JSON.parse(sessionStorage.getItem(storageKey)!); first.unmount();
  view(); expect(api.replaceWorld).toHaveBeenCalledTimes(1);
  fireEvent.click(screen.getByRole('button', { name: /Confirm original request/ }));
  await screen.findByRole('button', { name: 'Verify saved replacement result' });
  expect(vi.mocked(api.replaceWorld).mock.calls[1]).toEqual(['server-a', saved.body, saved.key]);
});
it('does not show success for a foreign operation or an unretired old identity', async () => {
  vi.mocked(api.worldLibrary).mockResolvedValue({ data: { ...library, items: library.items.filter(item => item.worldId === nextId) }, meta });
  view(); await submit(); fireEvent.click(await screen.findByRole('button', { name: 'Verify saved replacement result' }));
  await waitFor(() => expect(api.worldLibrary).toHaveBeenCalled());
  expect(screen.queryByText(/Replacement and the new world identity were verified/)).not.toBeInTheDocument();
});
it('does not verify a receipt for another instance', async () => {
  vi.mocked(api.operation).mockResolvedValue({ data: { ...operation, serverId: 'server-b' }, meta });
  view(); await submit(); await screen.findByRole('alert');
  expect(screen.queryByRole('button', { name: 'Verify saved replacement result' })).not.toBeInTheDocument(); expect(api.verifyWorldReplacement).not.toHaveBeenCalled();
});
it('lets the user acknowledge a stopped-before-dispatch replacement without requesting recovery', async () => {
  vi.mocked(api.operation).mockResolvedValue({ data: { ...operation, state: 'interrupted', step: 'cancelled', result: null }, meta });
  view(); await submit();
  await screen.findByText('The operation did not start. Review the plan before submitting again.');
  expect(screen.queryByRole('button', { name: 'Verify saved replacement result' })).not.toBeInTheDocument();
  fireEvent.click(screen.getByRole('button', { name: 'Done' }));
  expect(sessionStorage.getItem(storageKey)).toBeNull();
  expect(api.verifyWorldReplacement).not.toHaveBeenCalled();
});
it('reports operation-bound retained files and leaves the interrupted receipt pending', async () => {
  vi.mocked(api.operation).mockResolvedValue({ data: { ...operation, state: 'interrupted', step: 'recovery-required', result: null }, meta });
  vi.mocked(api.inspectWorldReplacement).mockResolvedValue({ data: { operationId, state: 'preserved-before-install',
    originalWorldId: previousId, worldName: 'world', guardBackupId: uploadId }, meta });
  view(); await submit();
  fireEvent.click(await screen.findByRole('button', { name: 'Inspect files retained after interruption' }));
  expect(await screen.findByText(/Recovery is still required/)).toBeInTheDocument();
  expect(api.inspectWorldReplacement).toHaveBeenCalledWith('server-a', operationId);
  expect(api.verifyWorldReplacement).not.toHaveBeenCalled();
  expect(JSON.parse(sessionStorage.getItem(storageKey)!).operationId).toBe(operationId);
  expect(screen.queryByRole('button', { name: 'Done' })).not.toBeInTheDocument();
});
it('finds server-side predecessor recovery in a new browser session and waits for explicit verification', async () => {
  vi.mocked(api.pendingRollbackPredecessor).mockRejectedValueOnce(new Error('temporary read failure'))
    .mockResolvedValueOnce({ data: { operationId, worldId: previousId }, meta })
    .mockResolvedValue({ data: null, meta });
  vi.mocked(api.verifyWorldReplacement).mockResolvedValueOnce({ data: { ...operation, id: uploadId,
    result: { resourceId: previousId, rollbackAvailable: false } }, meta });
  expect(sessionStorage.getItem(storageKey)).toBeNull();
  const rendered = view('server-a', true);
  fireEvent.click(await screen.findByRole('button', { name: 'Check the recovery result again' }));
  const button = await screen.findByRole('button', { name: 'Verify the preceding replacement' });
  expect(api.verifyWorldReplacement).not.toHaveBeenCalled();
  fireEvent.click(button); fireEvent.click(button);
  await screen.findByText('Replacement history was checked.');
  expect(api.verifyWorldReplacement).toHaveBeenCalledExactlyOnceWith('server-a', operationId, 'confirm-rollback-predecessor');
  expect(sessionStorage.getItem(storageKey)).toBeNull();
  rendered.rerender(rendered.wrap('server-a', false));
  vi.mocked(api.pendingRollbackPredecessor).mockResolvedValue({ data: { operationId, worldId: previousId }, meta });
  rendered.rerender(rendered.wrap('server-a', true));
  await screen.findByRole('button', { name: 'Verify the preceding replacement' });
  expect(screen.queryByText('Replacement history was checked.')).not.toBeInTheDocument();
  expect(api.verifyWorldReplacement).toHaveBeenCalledTimes(1);
});
it('verifies a committed replacement after losing the browser receipt', async () => {
  vi.mocked(api.pendingReplacementInspection).mockResolvedValue({ data: { operationId,
    completion: { worldId: nextId, previousWorldId: previousId, worldName: 'world' } }, meta });
  const rendered = view('server-a', true);
  const verify = await screen.findByRole('button', { name: 'Verify saved replacement result' });
  expect(api.verifyWorldReplacement).not.toHaveBeenCalled();
  expect(api.inspectWorldReplacement).not.toHaveBeenCalled();
  fireEvent.click(verify);
  await screen.findByText(/Replacement and the new world identity were verified/);
  expect(api.verifyWorldReplacement).toHaveBeenCalledExactlyOnceWith('server-a', operationId);
  expect(api.worldLibrary).toHaveBeenCalled();
  expect(api.replaceWorld).not.toHaveBeenCalled();
  const newOperationId = '55555555-5555-4555-8555-555555555555';
  vi.mocked(api.replaceWorld).mockResolvedValueOnce({ data: { operation: { ...operation, id: newOperationId, state: 'queued' } }, meta });
  vi.mocked(api.operation).mockResolvedValue({ data: { ...operation, id: newOperationId, state: 'running' }, meta });
  rendered.rerender(rendered.wrap('server-a', false));
  await submit();
  await screen.findByText(newOperationId);
  expect(screen.queryByText(/Replacement and the new world identity were verified/)).not.toBeInTheDocument();
  expect(screen.queryByRole('button', { name: 'Done' })).not.toBeInTheDocument();
});
it('finds and inspects a retained replacement without a browser receipt', async () => {
  vi.mocked(api.pendingReplacementInspection).mockResolvedValue({ data: { operationId }, meta });
  vi.mocked(api.inspectWorldReplacement).mockResolvedValue({ data: { operationId, state: 'original-in-place',
    originalWorldId: previousId, worldName: 'world', guardBackupId: uploadId }, meta });
  view('server-a', true);
  const inspect = await screen.findByRole('button', { name: 'Inspect files retained after interruption' });
  expect(api.inspectWorldReplacement).not.toHaveBeenCalled();
  fireEvent.click(inspect);
  await screen.findByText(/The original world world remains in place/);
  expect(api.inspectWorldReplacement).toHaveBeenCalledExactlyOnceWith('server-a', operationId);
  expect(api.rollbackWorldReplacement).not.toHaveBeenCalled();
  expect(sessionStorage.getItem(storageKey)).toBeNull();
});
it('restores a discovered displaced world only after inspection and confirmation', async () => {
  vi.mocked(api.pendingReplacementInspection).mockResolvedValue({ data: { operationId }, meta });
  vi.mocked(api.inspectWorldReplacement).mockResolvedValue({ data: { operationId, state: 'preserved-before-install',
    originalWorldId: previousId, worldName: 'world', guardBackupId: uploadId }, meta });
  vi.mocked(api.rollbackWorldReplacement).mockResolvedValue({ data: { ...operation, state: 'failed', step: 'rollback-verified',
    result: { resourceId: previousId, rollbackAvailable: false } }, meta });
  view('server-a', true);
  const inspect = await screen.findByRole('button', { name: 'Inspect files retained after interruption' });
  expect(screen.queryByRole('button', { name: 'Restore the previous world' })).not.toBeInTheDocument();
  fireEvent.click(inspect);
  const restore = await screen.findByRole('button', { name: 'Restore the previous world' });
  vi.mocked(window.confirm).mockReturnValueOnce(false);
  fireEvent.click(restore);
  expect(api.rollbackWorldReplacement).not.toHaveBeenCalled();
  fireEvent.click(restore); fireEvent.click(restore);
  await screen.findByText('The previous world was restored.');
  expect(api.rollbackWorldReplacement).toHaveBeenCalledExactlyOnceWith('server-a',
    { operationId, originalWorldId: previousId, worldName: 'world', guardBackupId: uploadId });
  fireEvent.click(screen.getByRole('button', { name: 'Done' }));
  expect(sessionStorage.getItem(storageKey)).toBeNull();
  expect(sessionStorage.getItem('lt.discoveredWorldRollback.server-a')).toBeNull();
});
it('refreshes the preceding replacement requirement when a completed rollback response is lost', async () => {
  const approval = { operationId, originalWorldId: previousId, worldName: 'world', guardBackupId: uploadId };
  vi.mocked(api.pendingReplacementInspection).mockResolvedValue({ data: { operationId }, meta });
  vi.mocked(api.inspectWorldReplacement).mockResolvedValue({ data: { ...approval, state: 'preserved-before-install' }, meta });
  vi.mocked(api.rollbackWorldReplacement).mockImplementationOnce(async () => {
    vi.mocked(api.pendingReplacementInspection).mockResolvedValue({ data: null, meta });
    vi.mocked(api.pendingRollbackPredecessor).mockResolvedValue({ data: { operationId, worldId: previousId }, meta });
    vi.mocked(api.operation).mockResolvedValue({ data: { ...operation, state: 'failed', step: 'rollback-verified',
      result: { resourceId: previousId, rollbackAvailable: false } }, meta });
    throw new Error('Response lost');
  });
  view('server-a', true);
  fireEvent.click(await screen.findByRole('button', { name: 'Inspect files retained after interruption' }));
  fireEvent.click(await screen.findByRole('button', { name: 'Restore the previous world' }));
  await screen.findByText('The previous world was restored.');
  await screen.findByRole('button', { name: 'Verify the preceding replacement' });
  expect(api.verifyWorldReplacement).not.toHaveBeenCalled();
  expect(api.rollbackWorldReplacement).toHaveBeenCalledExactlyOnceWith('server-a', approval);
});
it('resumes a discovered rollback after a lost response and a remount', async () => {
  const approval = { operationId, originalWorldId: previousId, worldName: 'world', guardBackupId: uploadId };
  vi.mocked(api.pendingReplacementInspection).mockResolvedValue({ data: { operationId }, meta });
  vi.mocked(api.inspectWorldReplacement).mockResolvedValue({ data: { ...approval, state: 'preserved-before-install' }, meta });
  vi.mocked(api.operation).mockResolvedValue({ data: { ...operation, state: 'interrupted', step: 'recovery-required', result: null }, meta });
  vi.mocked(api.rollbackWorldReplacement).mockRejectedValueOnce(new Error('Response lost'));
  const first = view('server-a', true);
  fireEvent.click(await screen.findByRole('button', { name: 'Inspect files retained after interruption' }));
  fireEvent.click(await screen.findByRole('button', { name: 'Restore the previous world' }));
  expect(await screen.findByRole('alert')).toHaveTextContent('An unknown error occurred');
  first.unmount();
  vi.mocked(api.pendingReplacementInspection).mockResolvedValue({ data: null, meta });
  vi.mocked(api.rollbackWorldReplacement).mockResolvedValue({ data: { ...operation, state: 'failed', step: 'rollback-verified',
    result: { resourceId: previousId, rollbackAvailable: false } }, meta });
  view('server-a', true);
  const resume = await screen.findByRole('button', { name: 'Resume the previous rollback' });
  await waitFor(() => expect(resume).toBeEnabled());
  expect(api.rollbackWorldReplacement).toHaveBeenCalledTimes(1);
  fireEvent.click(resume);
  await screen.findByText('The previous world was restored.');
  expect(api.rollbackWorldReplacement).toHaveBeenLastCalledWith('server-a', approval);
});
it('reports the original world still in place and keeps the rollback action unavailable', async () => {
  vi.mocked(api.operation).mockResolvedValue({ data: { ...operation, state: 'interrupted', step: 'recovery-required', result: null }, meta });
  vi.mocked(api.inspectWorldReplacement).mockResolvedValue({ data: { operationId, state: 'original-in-place',
    originalWorldId: previousId, worldName: 'world', guardBackupId: uploadId }, meta });
  view(); await submit();
  fireEvent.click(await screen.findByRole('button', { name: 'Inspect files retained after interruption' }));
  await screen.findByText(/The original world world remains in place.*Recovery is still required/);
  expect(screen.queryByRole('button', { name: 'Restore the previous world' })).not.toBeInTheDocument();
  expect(api.rollbackWorldReplacement).not.toHaveBeenCalled();
});
it('confirms a rollback once and reads back the original world even when the response is lost', async () => {
  vi.mocked(api.operation).mockResolvedValue({ data: { ...operation, state: 'interrupted', step: 'recovery-required', result: null }, meta });
  vi.mocked(api.inspectWorldReplacement).mockResolvedValue({ data: { operationId, state: 'preserved-before-install',
    originalWorldId: previousId, worldName: 'world', guardBackupId: uploadId }, meta });
  vi.mocked(api.rollbackWorldReplacement).mockImplementation(async () => {
    vi.mocked(api.operation).mockResolvedValue({ data: { ...operation, state: 'failed', step: 'rollback-verified',
      result: { resourceId: previousId, rollbackAvailable: false } }, meta });
    throw new Error('Response lost');
  });
  view(); await submit();
  fireEvent.click(await screen.findByRole('button', { name: 'Inspect files retained after interruption' }));
  const button = await screen.findByRole('button', { name: 'Restore the previous world' });
  vi.mocked(window.confirm).mockReturnValueOnce(false);
  fireEvent.click(button);
  expect(api.rollbackWorldReplacement).not.toHaveBeenCalled();
  fireEvent.click(button); fireEvent.click(button);
  await screen.findByText('The previous world was restored.');
  expect(api.rollbackWorldReplacement).toHaveBeenCalledExactlyOnceWith('server-a', { operationId, originalWorldId: previousId, worldName: 'world', guardBackupId: uploadId });
  const done = screen.getByRole('button', { name: 'Done' });
  expect(done).toBeDisabled();
  fireEvent.click(done);
  expect(sessionStorage.getItem(storageKey)).not.toBeNull();
  expect(api.verifyWorldReplacement).not.toHaveBeenCalled();
  vi.mocked(api.verifyWorldReplacement).mockResolvedValueOnce({ data: { ...operation, id: uploadId,
    state: 'succeeded', result: { resourceId: previousId, rollbackAvailable: false } }, meta });
  fireEvent.click(screen.getByRole('button', { name: 'Verify the preceding replacement' }));
  await screen.findByText('Replacement history was checked.');
  expect(api.verifyWorldReplacement).toHaveBeenCalledExactlyOnceWith('server-a', operationId, 'confirm-rollback-predecessor');
  fireEvent.click(screen.getByRole('button', { name: 'Done' }));
  expect(sessionStorage.getItem(storageKey)).toBeNull();
});
it('keeps partial rollback approval through reload and resumes only after explicit confirmation', async () => {
  vi.mocked(api.operation).mockResolvedValue({ data: { ...operation, state: 'interrupted', step: 'recovery-required', result: null }, meta });
  vi.mocked(api.inspectWorldReplacement).mockResolvedValue({ data: { operationId, state: 'preserved-before-install',
    originalWorldId: previousId, worldName: 'world', guardBackupId: uploadId }, meta });
  vi.mocked(api.rollbackWorldReplacement).mockRejectedValueOnce(new Error('Response lost'));
  const first = view(); await submit();
  fireEvent.click(await screen.findByRole('button', { name: 'Inspect files retained after interruption' }));
  fireEvent.click(await screen.findByRole('button', { name: 'Restore the previous world' }));
  await screen.findByRole('button', { name: 'Check the recovery result again' });
  const { rollbackApproval } = JSON.parse(sessionStorage.getItem(storageKey)!);
  first.unmount(); view();
  const resume = await screen.findByRole('button', { name: 'Resume the previous rollback' });
  expect(api.rollbackWorldReplacement).toHaveBeenCalledTimes(1);
  fireEvent.click(resume);
  await waitFor(() => expect(api.rollbackWorldReplacement).toHaveBeenCalledTimes(2));
  expect(api.rollbackWorldReplacement).toHaveBeenLastCalledWith('server-a', rollbackApproval);
});
it('preserves typed confirmation on language switch without sending a request', async () => {
  view(); await prepare(); await act(async () => { await i18n.changeLanguage('ja'); });
  expect(screen.getByRole('textbox')).toHaveValue('world'); expect(api.replaceWorld).not.toHaveBeenCalled();
  await act(async () => { await i18n.changeLanguage('zh-CN'); }); expect(screen.getByRole('textbox')).toHaveValue('world');
});
it('blocks corrupted pending evidence instead of clearing it or starting a new request', () => {
  sessionStorage.setItem(storageKey, '{broken'); view();
  fireEvent.click(screen.getByText('Replace current world (confirmation required)'));
  expect(screen.getByRole('button', { name: 'Check replacement plan' })).toBeDisabled(); expect(screen.getByRole('alert')).toBeInTheDocument();
  expect(sessionStorage.getItem(storageKey)).toBe('{broken'); expect(api.replaceWorld).not.toHaveBeenCalled();
});
it('does not apply a late plan from the old selected instance', async () => {
  let resolve!: (value: Awaited<ReturnType<typeof api.worldReplacementPlan>>) => void;
  vi.mocked(api.worldReplacementPlan).mockImplementationOnce(() => new Promise(done => { resolve = done; }));
  const rendered = view(); fireEvent.click(screen.getByText('Replace current world (confirmation required)'));
  fireEvent.click(screen.getByRole('button', { name: 'Check replacement plan' }));
  await waitFor(() => expect(resolve).toBeTypeOf('function'));
  rendered.rerender(rendered.wrap('server-b'));
  await act(async () => { resolve({ data: plan, meta }); });
  expect(screen.queryByRole('textbox')).not.toBeInTheDocument(); expect(api.replaceWorld).not.toHaveBeenCalled();
});
it('preserves a conflicting stored operation identity instead of overwriting it with a response', async () => {
  const conflict = '55555555-5555-4555-8555-555555555555';
  vi.mocked(api.replaceWorld).mockImplementation(async () => {
    const saved = JSON.parse(sessionStorage.getItem(storageKey)!);
    sessionStorage.setItem(storageKey, JSON.stringify({ ...saved, operationId: conflict })); return { data: { operation }, meta };
  });
  view(); await submit(); await screen.findByRole('alert');
  expect(JSON.parse(sessionStorage.getItem(storageKey)!).operationId).toBe(conflict);
  expect(api.verifyWorldReplacement).not.toHaveBeenCalled();
});
it('preserves a conflicting stored operation identity when finishing an already verified result', async () => {
  view(); await submit(); fireEvent.click(await screen.findByRole('button', { name: 'Verify saved replacement result' }));
  await screen.findByText(/Replacement and the new world identity were verified/);
  const conflict = '55555555-5555-4555-8555-555555555555', saved = JSON.parse(sessionStorage.getItem(storageKey)!);
  sessionStorage.setItem(storageKey, JSON.stringify({ ...saved, operationId: conflict }));
  fireEvent.click(screen.getByRole('button', { name: 'Done' })); await screen.findByRole('alert');
  expect(JSON.parse(sessionStorage.getItem(storageKey)!).operationId).toBe(conflict); expect(api.replaceWorld).toHaveBeenCalledTimes(1);
});
