import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import type { BackupInfo, ServersResponse } from '@mcsm/contracts';
import { AlertTriangle, Archive, DatabaseBackup, Download, RefreshCw } from 'lucide-react';
import { Fragment, useEffect, useId, useRef, useState, useSyncExternalStore, type KeyboardEvent } from 'react';
import { useTranslation } from 'react-i18next';
import { useSearchParams } from 'react-router-dom';
import { ApiClientError, api, errorMessage, shouldRetry } from '../api';
import { authState } from '../authState';
import { EmptyState, ErrorState, PageHeading } from '../components/Ui';
import { formatBytes } from '../format';
import { number } from '../i18n';
import { localizeClientError } from '../i18n/error-presentation';
import { readableReadinessReason } from '../readiness';
import { RestoreAction, RestoreHistory } from './RestoreAction';
import { WorldCreatePlan } from './WorldCreatePlan';
import { WorldGeneration } from './WorldGeneration';
import { WorldImportUpload } from './WorldImportUpload';
import { WorldLibraryList } from './WorldLibraryList';
import { WorldArchiveAction, WorldArchiveList } from './WorldArchiveAction';
import { BackupSchedule } from './BackupSchedule';
import { BackupRetention } from './BackupRetention';
import { ResticBackups } from './ResticBackups';
import { restoreStagingErrorKey } from './world-operation-status';
import { WorldOperationQueue } from './WorldOperationQueue';

type Server = ServersResponse['data']['items'][number];
const workspaceTabs = ['worlds', 'import', 'schedule', 'history'] as const;
type WorkspaceTab = (typeof workspaceTabs)[number];

export function WorldsBackupsWorkspace({ server, initialTab }: { server: Server | undefined; initialTab: WorkspaceTab }) {
  const { t } = useTranslation();
  const [params, setParams] = useSearchParams();
  const id = useId();
  const active = workspaceTabs.find(tab => tab === params.get('tab')) ?? initialTab;
  const [visited, setVisited] = useState<ReadonlySet<WorkspaceTab>>(() => new Set([active]));
  const [stagedBackup, setStagedBackup] = useState<string | null>(null);
  const tabs = useRef<Partial<Record<WorkspaceTab, HTMLButtonElement | null>>>({});
  useEffect(() => setVisited(previous => previous.has(active) ? previous : new Set([...previous, active])), [active]);
  const select = (tab: WorkspaceTab) => {
    if (active === tab) return;
    setParams(previous => {
      const next = new URLSearchParams(previous);
      if (tab === initialTab) next.delete('tab'); else next.set('tab', tab);
      return next;
    });
  };
  const navigate = (event: KeyboardEvent<HTMLButtonElement>, tab: WorkspaceTab) => {
    const index = workspaceTabs.indexOf(tab);
    const next = event.key === 'Home' ? workspaceTabs[0] : event.key === 'End' ? workspaceTabs[3] :
      event.key === 'ArrowRight' ? workspaceTabs[(index + 1) % workspaceTabs.length] :
        event.key === 'ArrowLeft' ? workspaceTabs[(index + workspaceTabs.length - 1) % workspaceTabs.length] : undefined;
    if (!next) return;
    event.preventDefault();
    select(next);
    tabs.current[next]?.focus();
  };
  const resticSupported = server?.server.type === 'vanilla' && server.server.minecraftVersion === '26.3';
  const renderPanel = (tab: WorkspaceTab) => {
    if (!server) return <EmptyState title={t('worldwork.noServer')} description={t('worldwork.selectServer')} />;
    switch (tab) {
      case 'worlds':
        return <WorldsPage server={server} embedded />;
      case 'import':
        return server.capabilities.worlds ? <WorldImportUpload serverId={server.server.id} recoveryRequired={server.status.recoveryRequired}
          preferredUploadId={stagedBackup} visible={active === 'import'} /> :
          <EmptyState title={t('worldwork.importUnavailable')} description={t('worldwork.importUnavailableHelp')} />;
      case 'schedule':
        return <>
          {resticSupported ? <ResticBackups serverId={server.server.id} stopped={false} section="repository" /> : null}
          <BackupSchedule serverId={server.server.id} resticSupported={resticSupported} status={server.status} />
          <BackupRetention serverId={server.server.id} />
          <p className="muted">{t('worldwork.hotBackupPending')}</p>
        </>;
      case 'history':
        return <BackupsPage server={server} embedded onLegacyStage={uploadId => { setStagedBackup(uploadId); select('import'); }}
          onInspectStaging={() => select('import')} />;
    }
  };
  return <div className="page-stack">
    <PageHeading title={t('worldwork.title')} {...(server ? { description: [server.server.name, server.server.minecraftVersion].filter(Boolean).join(' · ') } : {})} />
    <div className="world-workspace-tabs" role="tablist" aria-label={t('worldwork.title')}>
      {workspaceTabs.map(tab => <button key={tab} ref={node => { tabs.current[tab] = node; }} type="button" className="button button--secondary"
        id={`${id}-${tab}-tab`} role="tab" aria-controls={`${id}-${tab}-panel`} aria-selected={active === tab} tabIndex={active === tab ? 0 : -1}
        onClick={() => select(tab)} onKeyDown={event => navigate(event, tab)}>{t(`worldwork.tab.${tab}`)}</button>)}
    </div>
    {workspaceTabs.map(tab => <div key={tab} id={`${id}-${tab}-panel`} role="tabpanel" aria-labelledby={`${id}-${tab}-tab`} hidden={active !== tab}>
      {(active === tab || visited.has(tab)) ? <div className="page-stack">{renderPanel(tab)}</div> : null}
    </div>)}
  </div>;
}
const PENDING_BACKUP_TTL_MS = 24 * 60 * 60 * 1_000;
type PendingBackup = { key: string; serverId: string; savedAt: number; body: { scope: 'world-set'; allowStop: boolean; label?: string } };

function BackupDownload({ serverId, backup }: { serverId: string; backup: BackupInfo }) {
  const { t } = useTranslation();
  const storageKey = `mcsm.pendingExport.${serverId}.${backup.id}`;
  const [key, setKey] = useState(() => {
    const saved = sessionStorage.getItem(storageKey);
    try {
      const value = JSON.parse(saved ?? 'null') as { key?: unknown; savedAt?: unknown } | null;
      if (value && typeof value.key === 'string' && /^[0-9a-f]{8}-[0-9a-f]{4}-4[0-9a-f]{3}-[89ab][0-9a-f]{3}-[0-9a-f]{12}$/iu.test(value.key) &&
        typeof value.savedAt === 'number' && Date.now() >= value.savedAt && Date.now() - value.savedAt < PENDING_BACKUP_TTL_MS) return value.key;
    } catch { /* Invalid UI state never controls a filesystem path. */ }
    sessionStorage.removeItem(storageKey);
    return null;
  });
  const link = useRef<HTMLAnchorElement>(null);
  const downloaded = useRef<string | null>(null);
  const mutation = useMutation({ mutationFn: (requestKey: string) => api.createBackupExport(serverId, backup.id, requestKey) });
  const operationId = mutation.data?.data.operation.id;
  const operation = useQuery({ queryKey: ['export-operation', operationId],
    queryFn: ({ signal }) => api.operation(operationId!, signal), enabled: Boolean(operationId), retry: shouldRetry,
    refetchInterval: (query) => ['succeeded', 'failed', 'interrupted'].includes(query.state.data?.data.state ?? '') ? false : 500 });
  const succeeded = operation.data?.data.state === 'succeeded';
  const status = useQuery({ queryKey: ['backup-export', serverId, backup.id, operationId],
    queryFn: ({ signal }) => api.backupExport(serverId, backup.id, signal), enabled: succeeded, retry: shouldRetry });
  const ready = succeeded && status.data?.data.state === 'ready';
  useEffect(() => {
    if (ready && operationId && downloaded.current !== operationId && link.current) {
      downloaded.current = operationId;
      sessionStorage.removeItem(storageKey);
      link.current.click();
    }
  }, [ready, operationId, storageKey]);
  if (backup.scope !== 'world-set') return <p className="muted">{t('worldwork.privateDownload')}</p>;
  const failed = ['failed', 'interrupted'].includes(operation.data?.data.state ?? '');
  const busy = mutation.isPending || (Boolean(operationId) && !succeeded && !failed && !operation.isError);
  const message = mutation.isError ? errorMessage(mutation.error) : operation.isError ? errorMessage(operation.error)
    : status.isError ? errorMessage(status.error) : operation.data?.data.error?.message;
  const state = message || failed ? 'failed' : ready ? 'ready' : operation.data?.data.step === 'scanning' ? 'scanning' : busy || succeeded ? 'exporting' : 'available';
  const start = () => {
    const requestKey = succeeded || failed || (mutation.error instanceof ApiClientError && mutation.error.kind === 'http' && mutation.error.code !== 'OPERATION_CONFLICT')
      ? crypto.randomUUID() : key ?? crypto.randomUUID();
    setKey(requestKey);
    sessionStorage.setItem(storageKey, JSON.stringify({ key: requestKey, savedAt: Date.now() }));
    mutation.mutate(requestKey);
  };
  return <div className="page-stack">
    <span className="phase-badge" role="status">{t(`worldwork.export.${state}`)}</span>
    {!ready ? <button className="button button--secondary" disabled={busy} onClick={start}><Download size={15} />{t(busy ? 'worldwork.export.busy' : key && !failed ? 'worldwork.export.retry' : 'worldwork.export.prepare')}</button> : null}
    {ready ? <><a className="button button--secondary" ref={link} href={api.backupDownloadUrl(serverId, backup.id)} download><Download size={15} />{t('worldwork.export.download')}</a><p className="muted">{t('worldwork.export.downloadHelp')}</p><button className="button button--secondary" disabled={busy} onClick={start}><RefreshCw size={15} />{t('worldwork.export.recheck')}</button></> : null}
    {message ? <p className="inline-warning" role="alert">{message}</p> : null}
  </div>;
}

export function WorldsPage({ server, embedded = false }: { server: Server | undefined; embedded?: boolean }) {
  const { t } = useTranslation();
  const auth = useSyncExternalStore(authState.subscribe, authState.snapshot);
  const query = useQuery({ queryKey: ['worlds', server?.server.id], queryFn: ({ signal }) => api.worlds(server!.server.id, signal), enabled: Boolean(server), retry: shouldRetry });
  const localWorlds = Boolean(server?.capabilities.worlds && query.data?.meta.mode === 'local');
  const metricText = <T extends string | number>(metric: { status: string; value: T | null }, format: (value: T) => string = String) =>
    metric.status === 'unavailable' || metric.value === null ? t('worldwork.unavailable') : format(metric.value);
  const propertyOption = (value: string) => t(`property.option.${value}`);
  const worldChanges = server?.readiness.worldChanges;
  const archiveAvailable = Boolean(worldChanges?.allowed || (worldChanges?.reason === 'operation-active' &&
    server?.server.type === 'vanilla' && server.capabilities.backup && !server.status.recoveryRequired &&
    ((server.status.state === 'stopped' && server.status.ownership === 'none') ||
      (server.status.state === 'running' && server.status.ownership === 'managed'))));
  return <div className="page-stack">
    {!embedded ? <PageHeading title={t('worldwork.tab.worlds')} description={t('worldwork.inventoryDescription')} /> : null}
    {!server ? <EmptyState title={t('worldwork.noServer')} description={t('worldwork.selectServer')} /> : query.isPending ? <p className="muted">{t('worldwork.worldLoading')}</p> : query.isError ? <ErrorState description={errorMessage(query.error)} retry={() => void query.refetch()} /> : query.data?.data.items.length ? query.data.data.items.map((world) => <section className="resource-card" key={world.worldId}>
      <div className="resource-card__heading"><h2>{world.name.status === 'unavailable' ? world.worldId : world.name.value}</h2><span className="phase-badge">{t(world.active ? 'worldwork.activeWorld' : 'common.readOnly')}</span></div>
      <dl className="resource-grid">
        <div><dt>{t('worldwork.version')}</dt><dd>{metricText(world.minecraftVersion)}</dd></div>
        <div><dt>{t('worldwork.seed')}</dt><dd>{metricText(world.seed)}</dd></div>
        <div><dt>{t('worldwork.size')}</dt><dd>{metricText(world.sizeBytes, formatBytes)}</dd></div>
        <div><dt>{t('worldwork.difficultyMode')}</dt><dd>{metricText(world.difficulty, propertyOption)} / {metricText(world.gameMode, propertyOption)}</dd></div>
        <div><dt>{t('worldwork.dimensions')}</dt><dd>{world.dimensions.map(item => item.kind === 'custom' ? item.id : t(`worldwork.dimension.${item.kind}`)).join(' · ')}</dd></div>
        <div><dt>{t('worldwork.viewDistances')}</dt><dd>{metricText(world.viewDistance, number)} / {metricText(world.simulationDistance, number)}</dd></div>
      </dl>
    </section>) : <EmptyState title={t('worldwork.noWorld')} description={t('worldwork.noWorldHelp')} />}
    {server?.capabilities.worlds && query.data?.meta.mode === 'local' ? <WorldArchiveAction key={`archive-${server.server.id}`} serverId={server.server.id} world={query.data.data.items.find((world) => world.active)} running={server.status.state === 'running'} allowed={archiveAvailable} /> : null}
    {localWorlds ? <p className="inline-warning"><strong>{t('worldv2.beta.label')}</strong> {t('worldv2.beta.limits')}</p> : null}
    {!embedded && server && localWorlds ? <WorldOperationQueue key={`world-queue-${server.server.id}`} serverId={server.server.id} /> : null}
    {server?.capabilities.worlds ? <WorldCreatePlan key={`create-${server.server.id}`} serverId={server.server.id} /> : null}
    {server && localWorlds ? <WorldGeneration serverId={server.server.id}
      available={auth.phase === 'authenticated' && server.server.type === 'vanilla' && server.server.minecraftVersion === '26.3'} /> : null}
    {server?.capabilities.worlds && query.data?.meta.mode === 'local' ? <WorldLibraryList key={`library-${server.server.id}`} serverId={server.server.id} /> : null}
    {!embedded && server?.capabilities.worlds && query.data?.meta.mode === 'local' ? <WorldImportUpload key={`import-${server.server.id}`} serverId={server.server.id} recoveryRequired={server.status.recoveryRequired} /> : null}
    {server?.capabilities.worlds && query.data?.meta.mode === 'local' ? <WorldArchiveList serverId={server.server.id} /> : null}
    <p className="muted">{t('worldwork.worldHelp')}</p>
  </div>;
}

export function BackupsPage({ server, embedded = false, onLegacyStage, onInspectStaging }: {
  server: Server | undefined; embedded?: boolean; onLegacyStage?: (uploadId: string) => void; onInspectStaging?: () => void;
}) {
  const { t, i18n } = useTranslation();
  const [allowStop, setAllowStop] = useState(false);
  const [label, setLabel] = useState('');
  const [pendingSubmission, setPendingSubmission] = useState<PendingBackup | null>(null);
  const [expiredPending, setExpiredPending] = useState(false);
  const client = useQueryClient();
  useEffect(() => {
    if (!server) { setPendingSubmission(null); return; }
    const storageKey = `mcsm.pendingBackup.${server.server.id}`;
    const saved = sessionStorage.getItem(storageKey);
    if (!saved) { setPendingSubmission(null); return; }
    try {
      const value: unknown = JSON.parse(saved);
      if (typeof value === 'object' && value !== null && 'serverId' in value && value.serverId === server.server.id &&
        'key' in value && typeof value.key === 'string' && /^[0-9a-f]{8}-[0-9a-f]{4}-4[0-9a-f]{3}-[89ab][0-9a-f]{3}-[0-9a-f]{12}$/iu.test(value.key) &&
        'body' in value && typeof value.body === 'object' && value.body !== null && 'scope' in value.body &&
        value.body.scope === 'world-set' && 'allowStop' in value.body && typeof value.body.allowStop === 'boolean') {
        const rawBody = value.body as Record<string, unknown>;
        if (Object.keys(rawBody).some((key) => !['scope', 'allowStop', 'label'].includes(key)) ||
          (rawBody.label !== undefined && (typeof rawBody.label !== 'string' || rawBody.label.length < 1 || rawBody.label.length > 128))) throw new Error('invalid-pending-backup');
        const body = { scope: 'world-set' as const, allowStop: rawBody.allowStop as boolean,
          ...(typeof rawBody.label === 'string' ? { label: rawBody.label } : {}) };
        if (!('savedAt' in value) || typeof value.savedAt !== 'number' || !Number.isFinite(value.savedAt)) throw new Error('invalid-pending-backup');
        if (Date.now() - value.savedAt < 0 || Date.now() - value.savedAt >= PENDING_BACKUP_TTL_MS) {
          sessionStorage.removeItem(storageKey); setPendingSubmission(null); setExpiredPending(true); return;
        }
        const restored: PendingBackup = { key: value.key, serverId: server.server.id, savedAt: value.savedAt, body };
        setPendingSubmission(restored); setLabel(body.label ?? ''); setAllowStop(body.allowStop);
        setExpiredPending(false);
      } else throw new Error('invalid-pending-backup');
    } catch { sessionStorage.removeItem(storageKey); setPendingSubmission(null); setExpiredPending(false); }
  }, [server?.server.id]);
  const list = useQuery({ queryKey: ['backups', server?.server.id], queryFn: ({ signal }) => api.backups(server!.server.id, signal), enabled: Boolean(server), retry: shouldRetry });
  const stageLegacy = useMutation({
    retry: false,
    mutationFn: ({ serverId, backupId }: { serverId: string; backupId: string }) => api.stageLegacyBackup(serverId, backupId),
    onSuccess: ({ data }, { serverId }) => { if (server?.server.id === serverId) onLegacyStage?.(data.id); },
  });
  const mutation = useMutation({
    mutationFn: (submission: NonNullable<typeof pendingSubmission>) => api.createBackup(submission.serverId, submission.body, submission.key),
    onSuccess: async (_data, submission) => {
      sessionStorage.removeItem(`mcsm.pendingBackup.${submission.serverId}`);
      setPendingSubmission(null); setLabel(''); setExpiredPending(false);
      await Promise.all([client.invalidateQueries({ queryKey: ['backups', submission.serverId] }),
        client.invalidateQueries({ queryKey: ['world-operation-queue', submission.serverId] })]);
    },
    onError: (error, submission) => {
      const definitiveRejection = error instanceof ApiClientError && error.kind === 'http' &&
        error.status !== undefined && error.status >= 400 && error.status < 500 && error.code !== 'OPERATION_CONFLICT';
      if (definitiveRejection) {
        sessionStorage.removeItem(`mcsm.pendingBackup.${submission.serverId}`);
        setPendingSubmission(null);
      }
    },
  });
  const submittedOperation = mutation.variables?.serverId === server?.server.id ? mutation.data?.data.operation : undefined;
  const operationId = submittedOperation?.id;
  const operationQuery = useQuery({
    queryKey: ['operation', operationId], queryFn: ({ signal }) => api.operation(operationId!, signal),
    enabled: Boolean(operationId), retry: shouldRetry,
    refetchInterval: (query) => ['succeeded', 'failed', 'interrupted'].includes(query.state.data?.data.state ?? '') ? false : 500,
  });
  useEffect(() => {
    if (operationQuery.data?.data.state === 'succeeded') void client.invalidateQueries({ queryKey: ['backups', server?.server.id] });
  }, [client, operationQuery.data?.data.state, server?.server.id]);
  const isRunning = server?.status.state === 'running';
  const canQueueBackup = server?.readiness.backup.reason === 'operation-active' && server.server.type === 'vanilla' &&
    !server.status.recoveryRequired && ((server.status.state === 'stopped' && server.status.ownership === 'none') ||
      (isRunning && server.status.ownership === 'managed'));
  const backupDisabledReason = !server?.capabilities.backup
    ? t('worldwork.backup.unsupported')
    : !server.readiness.backup.allowed && !canQueueBackup ? readableReadinessReason(server.readiness.backup.reason) : null;
  const operation = operationQuery.data?.data ?? submittedOperation;
  const operationError = operation?.error ? localizeClientError(operation.error.message, operation.error.code) :
    operationQuery.isError ? errorMessage(operationQuery.error) : null;
  const hasPendingForSelected = Boolean(server && pendingSubmission?.serverId === server.server.id);
  const startBackup = () => {
    if (pendingSubmission && Date.now() - pendingSubmission.savedAt >= PENDING_BACKUP_TTL_MS) {
      sessionStorage.removeItem(`mcsm.pendingBackup.${pendingSubmission.serverId}`);
      setPendingSubmission(null); setExpiredPending(true); return;
    }
    if (isRunning && !hasPendingForSelected && (!allowStop || !window.confirm(t('worldwork.backup.confirmStop')))) return;
    if (!server) return;
    const existing = pendingSubmission?.serverId === server.server.id ? pendingSubmission : null;
    const submission = existing ?? {
      key: crypto.randomUUID(), serverId: server.server.id, savedAt: Date.now(),
      body: { scope: 'world-set' as const, allowStop, ...(label.trim() ? { label: label.trim() } : {}) },
    };
    if (!existing) {
      sessionStorage.setItem(`mcsm.pendingBackup.${server.server.id}`, JSON.stringify(submission));
      setPendingSubmission(submission);
    }
    mutation.mutate(submission);
  };
  const localWorkspace = embedded || list.data?.meta.mode === 'local';
  const showRestic = server?.server.type === 'vanilla' && server.server.minecraftVersion === '26.3' && localWorkspace;
  const combinedHistory = embedded && showRestic;
  const stageAvailable = combinedHistory && !!onLegacyStage && list.data?.data.stageWorldAvailable === true;
  const directRestoreBlocked = list.data?.data.directRestoreBlocked === true;
  const stopped = server?.status.state === 'stopped' && server.status.ownership === 'none' && !server.status.recoveryRequired;
  const legacyRows = server ? (list.data?.data.items ?? []).map(backup => ({
    id: `legacy:${backup.id}`, createdAt: backup.createdAt, content: <section className="resource-card backup-row">
      <div>
        <span className="eyebrow">{combinedHistory ? <>{t('worldwork.backup.legacyEngine')}{' · '}</> : null}
          {t(backup.scope === 'server-snapshot' ? 'worldwork.backup.private' : backup.pinned ? 'worldwork.backup.protected' :
          backup.kind === 'auto' ? 'worldwork.backup.scheduled' : 'worldwork.backup.manual')}</span>
        <h3>{backup.label ?? new Date(backup.createdAt).toLocaleString(i18n.language)}</h3>
        <p>{combinedHistory && backup.label ? <><time dateTime={backup.createdAt}>{new Date(backup.createdAt).toLocaleString(i18n.language)}</time>{' · '}</> : null}
          {backup.minecraftVersion ?? t('worldwork.backup.unknownVersion')} · {t('worldwork.backup.files', { count: backup.fileCount, formatted: number(backup.fileCount) })} · {formatBytes(backup.sizeBytes)}
          {stageAvailable && backup.scope === 'world-set' ? <> · <code title={backup.id}>{backup.id.slice(0, 8)}</code></> : null}</p>
      </div><span className="phase-badge">{t('worldwork.backup.checksum')}</span>
      <BackupDownload key={`${server.server.id}.${backup.id}`} serverId={server.server.id} backup={backup} />
      {backup.scope === 'world-set' ? <div className="page-stack">
        {stageAvailable ? <button type="button" className="button button--secondary" disabled={!stopped || stageLegacy.isPending}
          onClick={() => stageLegacy.mutate({ serverId: server.server.id, backupId: backup.id })}>{t('worldwork.backup.stageLegacy')}</button> : null}
        {directRestoreBlocked ? <p>{t(stageAvailable ? 'worldwork.backup.stagedRestoreRequired' : 'worldwork.backup.restoreUnavailable')}</p> :
          stageAvailable ? <details>
          <summary>{t('worldwork.backup.directLegacy')}</summary>
          <RestoreAction serverId={server.server.id} resourceId={backup.id} />
        </details> : <RestoreAction serverId={server.server.id} resourceId={backup.id} />}
      </div> : null}
    </section>,
  })) : [];
  const legacyNotice = !server ? <EmptyState title={t('worldwork.noServer')} description={t('worldwork.selectServer')} /> :
    list.isPending ? <p className="muted">{t('worldwork.backup.loading')}</p> :
    list.isError ? <ErrorState description={errorMessage(list.error)} retry={() => void list.refetch()} /> :
    legacyRows.length ? null : combinedHistory ? <p>{t('worldwork.backup.legacyNone')}</p> :
    <EmptyState title={t('worldwork.backup.empty')} description={t('worldwork.backup.emptyHelp')} />;
  const refreshLegacy = () => void list.refetch();
  const stageErrorKey = restoreStagingErrorKey(stageLegacy.error);
  return <div className="page-stack">
    {!embedded ? <PageHeading title={t('nav.backups')} description={t('worldwork.backup.description')} /> : null}
    {showRestic && server
      ? <ResticBackups key={`restic-${server.server.id}`} serverId={server.server.id}
        section={embedded ? 'snapshots' : 'all'}
        {...(combinedHistory ? { legacyHistory: { rows: legacyRows, notice: legacyNotice, fetching: list.isFetching, refresh: refreshLegacy } } : {})}
        {...(onInspectStaging ? { onInspectStaging } : {})}
        stopped={stopped} /> : null}
    {stageLegacy.isPending ? <p role="status">{t('worldv2.checking')}</p> : null}
    {stageLegacy.isError && stageLegacy.variables?.serverId === server?.server.id ?
      <div className="page-stack"><p role="alert">{stageErrorKey ? t(stageErrorKey) : errorMessage(stageLegacy.error)}</p>
        {onInspectStaging ? <button type="button" className="button button--secondary" onClick={onInspectStaging}>{t('worldwork.backup.inspectStaging')}</button> : null}
      </div> : null}
    {server && localWorkspace ? <WorldOperationQueue key={`backup-queue-${server.server.id}`} serverId={server.server.id}
      {...(server.status.recoveryRequired && server.capabilities.worlds && onInspectStaging ? { onInspectWorldRecovery: onInspectStaging } : {})} /> : null}
    {embedded && server?.server.type === 'vanilla' ?
      <BackupSchedule key={`schedule-history-${server.server.id}`} serverId={server.server.id} historyOnly /> : null}
    {!embedded && server && list.data?.meta.mode === 'local' ? <BackupSchedule key={`schedule-${server.server.id}`} serverId={server.server.id}
      resticSupported={server.server.type === 'vanilla' && server.server.minecraftVersion === '26.3'} status={server.status} /> : null}
    {!embedded && server && list.data?.meta.mode === 'local' ? <BackupRetention key={`retention-${server.server.id}`} serverId={server.server.id} /> : null}
    <section className="resource-card backup-create">
      <div className="resource-card__heading"><h2><DatabaseBackup size={19} /> {t('worldwork.backup.title')}</h2></div>
      <label className="field-label">{t('worldwork.backup.label')}<input value={label} maxLength={128} disabled={Boolean(pendingSubmission)} placeholder={t('worldwork.backup.placeholder')} onChange={(event) => setLabel(event.target.value)} /></label>
      {expiredPending ? <p className="inline-warning"><AlertTriangle size={16} />{t('worldwork.backup.expired')}</p> : null}
      {isRunning ? <label className="checkbox-line"><input type="checkbox" checked={allowStop} onChange={(event) => setAllowStop(event.target.checked)} />{t('worldwork.backup.allowStop')}</label> : null}
      {backupDisabledReason || server?.status.recoveryRequired ? <p className="inline-warning"><AlertTriangle size={16} />{backupDisabledReason ?? t('readiness.recovery-required')}</p> : null}
      <button className="button button--primary" disabled={!server || mutation.isPending || (Boolean(backupDisabledReason) && !hasPendingForSelected) || (Boolean(server.status.recoveryRequired) && !hasPendingForSelected) || (isRunning && !allowStop && !hasPendingForSelected)} onClick={startBackup}><Archive size={16} />{t(mutation.isPending ? 'worldwork.backup.submitting' : hasPendingForSelected ? 'worldwork.backup.retry' : 'worldwork.backup.create')}</button>
      {mutation.isError ? <p className="inline-warning">{errorMessage(mutation.error)}</p> : null}
      {mutation.isError && hasPendingForSelected ? <button className="button button--secondary" onClick={() => {
        if (!pendingSubmission) return;
        if (!window.confirm(t('worldwork.backup.discardConfirm'))) return;
        sessionStorage.removeItem(`mcsm.pendingBackup.${pendingSubmission.serverId}`); setPendingSubmission(null);
      }}>{t('worldwork.backup.discard')}</button> : null}
      {operation ? <p className="muted" role="status">{operation.step === 'waiting' ? t('restic.waiting') :
        t('worldwork.backup.status', { state: t(`worldv2.state.${operation.state}`) })}</p> : null}
      {operationError ? <p className="inline-warning" role="alert">{operationError}</p> : null}
      <p className="muted">{t('worldwork.backup.restoreHelp')}</p>
    </section>
    {!combinedHistory ? <>
      <div className="resource-card__heading"><h2>{t('worldwork.backup.history')}</h2><button className="button button--secondary" onClick={refreshLegacy} disabled={!server || list.isFetching}><RefreshCw size={15} />{t('common.refresh')}</button></div>
      {legacyNotice}
      {legacyRows.map(row => <Fragment key={row.id}>{row.content}</Fragment>)}
    </> : null}
    {server ? <RestoreHistory key={`restore-history-${server.server.id}`} serverId={server.server.id} /> : null}
  </div>;
}
