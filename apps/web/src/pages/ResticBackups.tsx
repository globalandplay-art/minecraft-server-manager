import { useQuery, useQueryClient } from '@tanstack/react-query';
import { useReducer, useRef, useState, type FormEvent, type ReactNode } from 'react';
import { useTranslation } from 'react-i18next';
import { ApiClientError, api, errorMessage } from '../api';
import { localizeClientError } from '../i18n/error-presentation';
import { WorldReplacement } from './WorldReplacement';
import { WorldIndependentImport } from './WorldIndependentImport';
import { restoreStagingErrorKey } from './world-operation-status';

const terminal = ['succeeded', 'failed', 'interrupted'];
const backupRequestWindow = 24 * 60 * 60 * 1000;
type BackupRequest = { key: string; savedAt: number };
function readBackupRequest(storageKey: string | undefined) {
  if (!storageKey) return { request: undefined, blocked: false };
  try {
    const saved = sessionStorage.getItem(storageKey);
    if (saved === null) return { request: undefined, blocked: false };
    const request = JSON.parse(saved) as Partial<BackupRequest> | null;
    if (typeof request?.key !== 'string' || !/^[0-9a-f]{8}-[0-9a-f]{4}-4[0-9a-f]{3}-[89ab][0-9a-f]{3}-[0-9a-f]{12}$/iu.test(request.key) ||
        typeof request.savedAt !== 'number' || !Number.isFinite(request.savedAt)) return { request: undefined, blocked: true };
    return { request: { key: request.key, savedAt: request.savedAt }, blocked: false };
  } catch { return { request: undefined, blocked: true }; }
}
function requestExpired(request: BackupRequest) {
  const elapsed = Date.now() - request.savedAt;
  return elapsed < 0 || elapsed >= backupRequestWindow;
}
type HistoryRow = { id: string; createdAt: string; content: ReactNode };
type LegacyHistory = { rows: HistoryRow[]; notice: ReactNode; fetching: boolean; refresh: () => void };

export function ResticBackups({ serverId, stopped, section = 'all', legacyHistory, onInspectStaging }: {
  serverId: string; stopped: boolean; section?: 'all' | 'repository' | 'snapshots'; legacyHistory?: LegacyHistory;
  onInspectStaging?: () => void;
}) {
  const { t, i18n } = useTranslation();
  const client = useQueryClient();
  const [directory, setDirectory] = useState('');
  const [password, setPassword] = useState('');
  const [selection, setSelection] = useState('');
  const [staged, setStaged] = useState<{ uploadId: string; mode: 'replace' | 'independent' }>();
  const uploadId = staged?.uploadId;
  const [pending, setPending] = useState(false);
  const sendingBackup = useRef(false);
  const [backupStorageError, setBackupStorageError] = useState(false);
  const [, refreshSavedBackup] = useReducer((revision: number) => revision + 1, 0);
  const [failure, setFailure] = useState<{ error: unknown; staging: boolean }>();
  const [operationId, setOperationId] = useState<string>();
  const [exported, setExported] = useState<{ serverId: string; worldId: string; snapshotId: string; exportId: string; repositoryKey: string }>();
  const [exportWorkspaceClear, setExportWorkspaceClear] = useState(false);
  const status = useQuery({ queryKey: ['restic-status'], queryFn: ({ signal }) => api.resticStatus(signal), retry: false });
  const connected = status.data?.data.connected === true;
  const connection = status.data?.data;
  const repositoryKey = JSON.stringify([connection?.repositoryId, connection?.directoryIdentity]);
  const maintenanceKey = ['restic-maintenance', connection?.repositoryId, connection?.directoryIdentity];
  const maintenance = useQuery({ queryKey: maintenanceKey, queryFn: ({ signal }) => api.resticMaintenance(signal),
    enabled: connected && Boolean(connection?.directoryIdentity), retry: false,
    refetchInterval: query => ['pruning', 'checking'].includes(query.state.data?.data.state ?? '') ? 1000 : false });
  const maintenanceState = maintenance.data?.data.state;
  const maintaining = ['pruning', 'checking'].includes(maintenanceState ?? '');
  const showRepository = section !== 'snapshots';
  const showSnapshots = section !== 'repository';
  const catalog = useQuery({ queryKey: ['restic-world-library', serverId], queryFn: ({ signal }) => api.worldLibrary(serverId, signal),
    enabled: connected && showSnapshots });
  const worlds = showSnapshots && connected && catalog.data?.data.state === 'ready' ? catalog.data.data.items : [];
  const world = worlds.find(item => item.worldId === selection) ?? worlds.find(item => item.worldId === catalog.data?.data.activeWorldId) ?? worlds[0];
  const expectedRepository = connection?.repositoryId && connection.directoryIdentity
    ? { repositoryId: connection.repositoryId, directoryIdentity: connection.directoryIdentity } : undefined;
  const backupKey = expectedRepository && world
    ? `lt.pendingResticBackup.${JSON.stringify([serverId, world.worldId, expectedRepository.repositoryId, expectedRepository.directoryIdentity])}` : undefined;
  const requestState = readBackupRequest(backupKey);
  const expired = requestState.request && requestExpired(requestState.request);
  const activeWorld = worlds.find(item => item.state === 'present' && item.worldId === catalog.data?.data.activeWorldId);
  const canReplace = world && activeWorld && (world.worldId === activeWorld.worldId ||
    (world.state === 'retired' && world.levelName === activeWorld.levelName));
  const snapshotsKey = ['restic-snapshots', serverId, world?.worldId, repositoryKey];
  const operation = useQuery({ queryKey: ['restic-operation', operationId], queryFn: ({ signal }) => api.operation(operationId!, signal),
    enabled: Boolean(operationId), retry: false,
    refetchInterval: query => terminal.includes(query.state.data?.data.state ?? '') ? false : 500 });
  const done = terminal.includes(operation.data?.data.state ?? '');
  const snapshots = useQuery({ queryKey: snapshotsKey, queryFn: ({ signal }) => api.resticSnapshots(serverId, world!.worldId, signal),
    retry: false, enabled: connected && Boolean(world) && (!operationId || done) });
  const busy = pending || (Boolean(operationId) && !done);
  const perform = async (action: () => Promise<void>, staging = false) => {
    setPending(true); setFailure(undefined);
    try { await action(); } catch (error) { setFailure({ error, staging }); }
    finally { setPending(false); }
  };
  const submitBackup = () => {
    if (!world || !backupKey || !expectedRepository || sendingBackup.current) return;
    const current = readBackupRequest(backupKey);
    if (current.blocked || (current.request && requestExpired(current.request))) {
      setBackupStorageError(current.blocked);
      refreshSavedBackup();
      return;
    }
    sendingBackup.current = true;
    void perform(async () => {
      const request = current.request ?? { key: crypto.randomUUID(), savedAt: Date.now() };
      try {
        sessionStorage.setItem(backupKey, JSON.stringify(request));
      } catch {
        setBackupStorageError(true);
        return;
      }
      setBackupStorageError(false);
      const clearRequest = () => {
        if (readBackupRequest(backupKey).request?.key === request.key) sessionStorage.removeItem(backupKey);
      };
      try {
        const response = await api.createResticBackup(serverId, world.worldId, request.key, expectedRepository);
        if (response.data.operation.step !== 'waiting' || !operationId || done) setOperationId(response.data.operation.id);
        void client.invalidateQueries({ queryKey: ['world-operation-queue', serverId] });
        clearRequest();
      } catch (error) {
        if (!current.request && error instanceof ApiClientError && error.kind === 'http' && error.status &&
          error.status >= 400 && error.status < 500 && error.status !== 408 && error.code !== 'OPERATION_CONFLICT') {
          clearRequest();
        }
        throw error;
      }
    }).finally(() => { sendingBackup.current = false; });
  };
  const connect = (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    const initialize = (event.nativeEvent as SubmitEvent).submitter?.getAttribute('value') === 'init';
    const entered = password;
    setPassword('');
    void perform(async () => {
      await api.connectRestic({ directory, password: entered, initialize });
      await status.refetch();
    });
  };
  const refreshConnection = () => {
    void status.refetch().then(result => {
      if (result.isSuccess && result.data.data.connected !== connected) setFailure(undefined);
    });
  };
  const disconnect = () => {
    if (!expectedRepository || !window.confirm(t('restic.confirmDisconnect'))) return;
    void perform(async () => {
      await api.disconnectRestic({ ...expectedRepository, confirm: true });
      await status.refetch();
    });
  };
  const missing = status.data?.data.configured === false || status.error instanceof ApiClientError && status.error.status === 404;
  const failureCode = failure?.error instanceof ApiClientError ? failure.error.code : undefined;
  const stagingErrorKey = failure?.staging ? restoreStagingErrorKey(failure.error) : undefined;
  const error = stagingErrorKey ? t(stagingErrorKey) :
    failureCode === 'BACKUP_TOO_LARGE' ? t('restic.restoreTooLarge') :
    failureCode === 'RESTORE_STORAGE_LOW' ? t('restic.restoreStorageLow') :
    failureCode === 'EXPORT_WORKSPACE_INSPECTION_REQUIRED' ? t('restic.exportWorkspaceInspection') :
    failure ? errorMessage(failure.error) : undefined;
  const operationFailure = operation.data?.data.error;
  const message = error ?? (status.error && !missing ? errorMessage(status.error) : undefined) ??
    (catalog.error ? errorMessage(catalog.error) : undefined) ?? (snapshots.error ? errorMessage(snapshots.error) : undefined) ??
    (operation.error ? errorMessage(operation.error) : operationFailure && localizeClientError(operationFailure.message, operationFailure.code)) ??
    (maintenance.error ? errorMessage(maintenance.error) : undefined);
  const formatSize = new Intl.NumberFormat(i18n.language, { style: 'unit', unit: 'kilobyte', maximumFractionDigits: 1 });
  const refreshWorlds = () => {
    void client.invalidateQueries({ queryKey: ['restic-world-library', serverId] });
  };
  const stageRestore = (worldId: string, snapshotId: string, mode: 'replace' | 'independent') => void perform(async () => {
    const response = await api.stageResticRestore(serverId, worldId, snapshotId, mode);
    setStaged({ uploadId: response.data.id, mode });
  }, true);
  const snapshotRows: HistoryRow[] = connected && world ? (snapshots.data?.data.items ?? []).map(item => ({
    id: `restic:${item.snapshotId}`, createdAt: item.createdAt, content: <div className="backup-snapshot-row">
      <strong>restic</strong>{' · '}{world.levelName}{' · '}
      {t(item.origin === 'automatic' ? 'worldwork.backup.scheduled' :
        item.origin === 'manual' ? 'worldwork.backup.manual' : 'restic.unknownOrigin')}{' · '}
      <time dateTime={item.createdAt}>{new Date(item.createdAt).toLocaleString(i18n.language)}</time>{' · '}
      <code title={item.snapshotId}>{item.snapshotId.slice(0, 8)}</code>{' · '}
      {item.transferredBytes === null ? t('restic.unknownSize') : t('restic.transferred', { size: formatSize.format(item.transferredBytes / 1024) })}{' '}
      <button className="button button--secondary" disabled={busy || maintaining || !stopped || Boolean(uploadId) || !canReplace}
        onClick={() => stageRestore(world.worldId, item.snapshotId, 'replace')}>{t('restic.prepareRestore')}</button>
      {' '}<button className="button button--secondary" disabled={busy || maintaining || !stopped || Boolean(uploadId)}
        onClick={() => stageRestore(world.worldId, item.snapshotId, 'independent')}>{t('restic.restoreAsWorld')}</button>
      {' '}<button className="button button--secondary" disabled={busy || maintaining || Boolean(uploadId)}
        onClick={() => void perform(async () => {
          setExported(undefined);
          setExportWorkspaceClear(false);
          const response = await api.prepareResticExport(serverId, world.worldId, item.snapshotId);
          setExported({ serverId, worldId: world.worldId, snapshotId: item.snapshotId, exportId: response.data.exportId, repositoryKey });
        })}>{t('restic.prepareExport')}</button>
      {' '}{exported?.serverId === serverId && exported.repositoryKey === repositoryKey &&
        exported.worldId === world.worldId && exported.snapshotId === item.snapshotId ?
        <a className="button button--secondary" download href={api.resticDownloadUrl(serverId, exported.exportId)}>{t('restic.downloadZip')}</a> : null}
    </div>,
  })) : [];
  const historyRows = legacyHistory ? [...legacyHistory.rows, ...snapshotRows]
    .sort((a, b) => Date.parse(b.createdAt) - Date.parse(a.createdAt) || a.id.localeCompare(b.id)) : snapshotRows;
  return <section className="resource-card page-stack">
    <h2>{t('restic.title')}</h2>
    <p className="muted">{t('restic.help')}</p>
    {missing ? <p>{t('restic.unavailable')}</p> : null}
    {showRepository && status.data?.data.configured && !connected ? <form className="page-stack" onSubmit={connect}>
      <label>{t('restic.directory')} <input value={directory} required onChange={event => setDirectory(event.target.value)} /></label>
      <label>{t('restic.password')} <input type="password" autoComplete="off" required value={password} onChange={event => setPassword(event.target.value)} /></label>
      <div className="button-row"><button className="button button--primary" disabled={busy}>{t('restic.open')}</button>
        <button className="button button--secondary" value="init" disabled={busy}>{t('restic.init')}</button>
        <button className="button button--secondary" type="button" disabled={busy || status.isFetching} onClick={refreshConnection}>{t('restic.refreshConnection')}</button></div>
    </form> : null}
    {connected ? <p>{t('restic.connected')}</p> : null}
    {showRepository && connected && expectedRepository ? <div className="button-row">
      <button type="button" className="button button--secondary" disabled={busy || maintaining} onClick={disconnect}>
        {t('restic.disconnect')}</button>
      {failure ? <button type="button" className="button button--secondary" disabled={busy || status.isFetching} onClick={refreshConnection}>
        {t('restic.refreshConnection')}</button> : null}
    </div> : null}
    {legacyHistory && connection?.configured && !connected ? <p>{t('restic.historyConnect')}</p> : null}
    {showRepository && connected && connection?.repositoryId && connection.directoryIdentity ? <details className="page-stack">
      <summary>{t('restic.maintenance.title')}</summary>
      <p>{t('restic.maintenance.help')}</p>
      {maintenanceState && maintenanceState !== 'idle' ? <p role="status">{t(`restic.maintenance.${maintenanceState}`)}</p> : null}
      {maintenance.data?.data.code ? <p className="muted"><code>{maintenance.data.data.code}</code></p> : null}
      <div className="button-row">{(['prune', 'verify'] as const).map(action =>
        <button key={action} type="button" className="button button--secondary"
          disabled={busy || maintaining || !maintenanceState || (action === 'prune' && maintenanceState === 'inspection-required')}
          onClick={() => {
            if (!window.confirm(t(action === 'prune' ? 'restic.maintenance.confirmPrune' : 'restic.maintenance.confirmVerify'))) return;
            void perform(async () => {
              const response = await api.startResticMaintenance({ action, confirm: true, repositoryId: connection.repositoryId!,
                directoryIdentity: connection.directoryIdentity! });
              client.setQueryData(maintenanceKey, response);
            });
          }}>{t(`restic.maintenance.${action}`)}</button>)}</div>
    </details> : null}
    {showSnapshots && connected ? <p className="muted">{t('restic.restoreLimit')}</p> : null}
    {showSnapshots && connected && !stopped ? <p className="inline-warning">{t('restic.stop')}</p> : null}
    {showSnapshots && connected && catalog.isSuccess && !world ? <p>{t('restic.noWorld')}</p> : null}
    {world ? <label>{t('restic.world')} <select disabled={busy || Boolean(uploadId)} value={world.worldId} onChange={event => setSelection(event.target.value)}>
      {worlds.map(item => <option key={item.worldId} value={item.worldId}>{item.levelName}
        {item.state === 'retired' ? ` · ${t('restic.retired', { id: item.worldId.slice(-8) })}` : ''}</option>)}
    </select></label> : null}
    {world?.state === 'present' && stopped ? <button className="button button--primary"
      disabled={!backupKey || requestState.blocked || Boolean(expired) || pending || maintaining || Boolean(uploadId)} onClick={submitBackup}>
      {t(requestState.request ? 'restic.checkPendingBackup' : 'restic.create')}
    </button> : null}
    {requestState.request && !pending ? <p role="status">{t(expired ? 'restic.pendingBackupExpired' : 'restic.pendingBackup')}</p> : null}
    {expired && backupKey ? <button className="button button--secondary" disabled={pending} onClick={() => {
      if (!window.confirm(t('restic.pendingBackupExpired'))) return;
      try {
        if (readBackupRequest(backupKey).request?.key === requestState.request?.key) sessionStorage.removeItem(backupKey);
        setFailure(undefined); setBackupStorageError(false); refreshSavedBackup();
      }
      catch { setBackupStorageError(true); }
    }}>{t('restic.acknowledgeExpiredBackup')}</button> : null}
    {backupStorageError || requestState.blocked ? <p role="alert">{t('worldv2.storageError')}</p> : null}
    {busy ? <p role="status">{t(operation.data?.data.step === 'waiting' ? 'restic.waiting' : 'restic.working')}</p> : null}
    {operation.data?.data.state === 'succeeded' ? <p role="status">{t('restic.created')}</p> : null}
    {!legacyHistory && (done || operation.isError) ? <button className="button button--secondary" onClick={() => {
      setOperationId(undefined); void client.invalidateQueries({ queryKey: snapshotsKey });
    }}>{t('common.refresh', { defaultValue: 'Refresh' })}</button> : null}
    {legacyHistory ? <>
      <div className="resource-card__heading"><h2>{t('worldwork.backup.history')}</h2>
        <button type="button" className="button button--secondary" disabled={legacyHistory.fetching || snapshots.isFetching} onClick={() => {
          legacyHistory.refresh();
          if (done || operation.isError) setOperationId(undefined);
          if (connected && world && !busy) void client.invalidateQueries({ queryKey: snapshotsKey });
          void status.refetch();
        }}>{t('common.refresh')}</button>
      </div>
      {legacyHistory.notice}
    </> : null}
    {connected && snapshots.isSuccess && !snapshotRows.length ? <p>{t('restic.noSnapshots')}</p> : null}
    {historyRows.length ? <ul role="list" className={legacyHistory ? 'backup-history-list' : undefined}
      aria-label={legacyHistory ? t('worldwork.backup.history') : undefined}>
      {historyRows.map(item => <li key={item.id}>{item.content}</li>)}
    </ul> : null}
    {staged?.mode === 'replace' ? <><p role="status">{t('restic.staged')}</p>
      <WorldReplacement serverId={serverId} uploadId={staged.uploadId} onAcknowledged={() => setStaged(undefined)} onLifecycle={refreshWorlds} /></> : null}
    {staged?.mode === 'independent' ? <><p role="status">{t('restic.stagedIndependent')}</p>
      <WorldIndependentImport serverId={serverId} uploadId={staged.uploadId} onAcknowledged={() => setStaged(undefined)} onLifecycle={refreshWorlds} /></> : null}
    {message ? <p role="alert" className="inline-warning">{message}</p> : null}
    {failureCode === 'EXPORT_WORKSPACE_INSPECTION_REQUIRED' ? <button type="button" className="button button--secondary" disabled={busy}
      onClick={() => {
        if (!window.confirm(t('restic.confirmExportQuarantine'))) return;
        void perform(async () => {
          await api.quarantineResticExport();
          setExportWorkspaceClear(true);
        });
      }}>{t('restic.quarantineExport')}</button> : null}
    {exportWorkspaceClear ? <p role="status">{t('restic.exportWorkspaceClear')}</p> : null}
    {failure?.staging && onInspectStaging ? <button type="button" className="button button--secondary" onClick={onInspectStaging}>
      {t('worldwork.backup.inspectStaging')}
    </button> : null}
  </section>;
}
