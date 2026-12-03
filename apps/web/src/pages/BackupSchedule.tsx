import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import type { BackupScheduleResponse, ServerStatus } from '@mcsm/contracts';
import { api, errorMessage, shouldRetry } from '../api';
import { formatBytes } from '../format';

const scheduleAdvice: Readonly<Partial<Record<string, string>>> = Object.freeze({
  BACKUP_SCHEDULE_OVERRUN: 'backup.schedule.overrun',
  BACKUP_STORAGE_LOW: 'error.backupStorageLow',
  BACKUP_CREDENTIAL_UNAVAILABLE: 'backup.schedule.credentialUnavailable',
  BACKUP_REPOSITORY_UNAVAILABLE: 'backup.schedule.repositoryUnavailable',
  BACKUP_REPOSITORY_LOCKED: 'backup.schedule.repositoryLocked',
  SERVER_MUST_BE_STOPPED: 'backup.schedule.serverRunning',
  NO_ACTIVE_WORLD: 'backup.schedule.noActiveWorld',
  RECOVERY_REQUIRED: 'backup.schedule.recoveryRequired',
  SCHEDULE_INTERRUPTED: 'backup.schedule.interrupted',
});

export function BackupSchedule({ serverId, resticSupported = false, historyOnly = false, status }: {
  serverId: string; resticSupported?: boolean; historyOnly?: boolean; status?: ServerStatus;
}) {
  const { t, i18n } = useTranslation();
  const client = useQueryClient();
  const queryKey = ['backup-schedule', serverId];
  const query = useQuery({ queryKey, queryFn: ({ signal }) => api.backupSchedule(serverId, signal), retry: shouldRetry, refetchInterval: 15_000 });
  const connection = useQuery({ queryKey: ['restic-status'], queryFn: ({ signal }) => api.resticStatus(signal),
    enabled: resticSupported && !historyOnly, retry: false });
  const repositoryId = connection.data?.data.repositoryId;
  const directoryIdentity = connection.data?.data.directoryIdentity;
  const catalog = useQuery({ queryKey: ['restic-world-library', serverId], queryFn: ({ signal }) => api.worldLibrary(serverId, signal),
    enabled: resticSupported && !historyOnly });
  const worlds = catalog.data?.data.state === 'ready' ? catalog.data.data.items.filter(item => item.state === 'present') : [];
  const [draft, setDraft] = useState<BackupScheduleResponse['data'] | null>(null);
  const [custom, setCustom] = useState(false);
  const value = draft ?? query.data?.data;
  const mutation = useMutation({ mutationFn: () => api.saveBackupSchedule(serverId, { revision: value!.revision, settings: value!.settings }),
    onSuccess: (result) => { client.setQueryData(queryKey, result); setDraft(null); } });
  const review = useMutation({ retry: false, mutationFn: (revision: string) => api.reviewBackupRetention(serverId, revision),
    onSuccess: result => { client.setQueryData(queryKey, result); } });
  const change = (patch: Partial<BackupScheduleResponse['data']['settings']>) => { if (value) setDraft({ ...value, settings: { ...value.settings, ...patch } }); };
  const presets = [15, 30, 60, 120];
  const interval = value?.settings.intervalMinutes;
  const mode = interval === undefined ? 'daily' : custom || !presets.includes(interval) ? 'custom' : String(interval);
  const restic = value?.settings.restic;
  const saved = query.data?.data.settings;
  const nextSlot = query.data?.data.nextSlot;
  const savedRestic = saved?.restic;
  const matchesConnection = Boolean(restic && connection.isSuccess && connection.data?.data.connected &&
    repositoryId === restic.repositoryId && directoryIdentity === restic.directoryIdentity);
  const bindingChanged = Boolean(restic && (restic.worldId !== savedRestic?.worldId ||
    restic.repositoryId !== savedRestic?.repositoryId || restic.directoryIdentity !== savedRestic?.directoryIdentity));
  const knownResticTarget = Boolean(restic && catalog.isSuccess && worlds.some(item => item.worldId === restic.worldId));
  const retainCount = value?.settings.resticRetainCount;
  const runs = query.data?.data.runs ?? [];
  const activeWorldId = catalog.isSuccess && catalog.data.data.state === 'ready' ? catalog.data.data.activeWorldId : null;
  let savedWarning: string | undefined;
  if (saved?.enabled && status?.recoveryRequired) savedWarning = 'backup.schedule.recoveryRequired';
  else if (saved?.enabled && savedRestic && resticSupported) {
    if (connection.isSuccess && !connection.data.data.connected) savedWarning = 'backup.schedule.savedDisconnected';
    else if (connection.isSuccess && (repositoryId !== savedRestic.repositoryId || directoryIdentity !== savedRestic.directoryIdentity)) {
      savedWarning = 'backup.schedule.savedRepositoryMismatch';
    } else if (catalog.isSuccess && (!activeWorldId || !worlds.some(item => item.worldId === savedRestic.worldId))) {
      savedWarning = 'backup.schedule.savedWorldUnavailable';
    } else if (status && (status.state !== 'stopped' || status.ownership !== 'none')) savedWarning = 'backup.schedule.serverRunning';
  }
  const comparable = runs.flatMap(run => {
    if (run.state !== 'succeeded') return [];
    const metrics = restic
      ? run.restic?.worldId === restic.worldId && run.restic.repositoryId === restic.repositoryId &&
        run.restic.directoryIdentity === restic.directoryIdentity ? run.resticMetrics : undefined
      : activeWorldId && !value?.settings.allowStop && !run.restic && run.legacyMetrics?.worldId === activeWorldId &&
        !run.legacyMetrics.wasRunning ? run.legacyMetrics : undefined;
    return metrics && metrics.durationMs > 0 ? [metrics.durationMs] : [];
  }).slice(0, 10);
  const format = new Intl.NumberFormat(i18n.language, { maximumFractionDigits: 1 });
  const history = runs.length ? runs.map(run => <p key={run.id}>{run.localDate} {run.localTime} · {run.timezone} · {t(
    ['claimed', 'submitted', 'skipped'].includes(run.state) ? `worldwork.schedule.state.${run.state}` : `worldv2.state.${run.state}`)}
    {run.code === 'BACKUP_SCHEDULE_MISSED' ? ` · ${t('backup.schedule.missed', {
      count: run.missedSlots ?? 1, formatted: format.format(run.missedSlots ?? 1),
    })}` : ''}
    {run.code && Object.hasOwn(scheduleAdvice, run.code) ? ` · ${t(scheduleAdvice[run.code]!)}` : ''}
    {run.code ? ` · ${run.code}` : ''}{run.resticMetrics || run.legacyMetrics ? ` · ${t('backup.schedule.duration', {
      seconds: format.format((run.resticMetrics ?? run.legacyMetrics!).durationMs / 1000),
    })}` : ''}
    {run.legacyMetrics ? ` · ${t('backup.schedule.copied', { size: formatBytes(run.legacyMetrics.sizeBytes) })}` : ''}
    {run.resticMetrics ? ` · ${t('restic.transferred', { size: formatBytes(run.resticMetrics.transferredBytes) })}` : ''}
    {run.resticRetention?.state === 'completed' ? ` · ${t('backup.schedule.retentionResult', { removed: run.resticRetention.removed })}` :
      run.resticRetention?.code ? ` · ${run.resticRetention.code}` : ''}</p>) : <p className="muted">{t('worldwork.schedule.noRuns')}</p>;
  if (historyOnly) return <details className="resource-card">
    <summary>{t('worldwork.schedule.recent')}</summary>
    {query.isError ? <p role="alert">{errorMessage(query.error)}</p> : null}
    {query.data ? history : query.isPending ? <p>{t('worldwork.schedule.loading')}</p> : null}
  </details>;
  return <section className="resource-card backup-create">
    <h2>{t('worldwork.schedule.title')}</h2>
    <p className="muted">{t('worldwork.schedule.help')}</p>
    {saved ? <p>{saved.enabled ? t('worldwork.schedule.savedSummary', {
      engine: savedRestic ? 'restic' : t('backup.schedule.legacy'),
      timing: saved.intervalMinutes === undefined
        ? t('worldwork.schedule.dailySummary', { time: saved.localTime, timezone: saved.timezone })
        : t('worldwork.schedule.intervalSummary', { count: saved.intervalMinutes, minutes: format.format(saved.intervalMinutes) }),
    }) : t('worldwork.schedule.savedDisabled')}</p> : null}
    {saved?.enabled && nextSlot ? <p>{t('worldwork.schedule.nextSlot', {
      date: nextSlot.localDate, time: nextSlot.localTime, timezone: saved.timezone,
    })}</p> : null}
    {savedWarning ? <p className="inline-warning">{t(savedWarning)}</p> : null}
    {query.isError ? <p role="alert">{errorMessage(query.error)}</p> : null}
    {value ? <>
      <label className="checkbox-line"><input type="checkbox" checked={value.settings.enabled} disabled={mutation.isPending} onChange={(event) => change({ enabled: event.target.checked })} />{t('backup.interval.enabled')}</label>
      {resticSupported || restic ? <label className="field-label">{t('backup.schedule.engine')}
        <select value={restic ? 'restic' : 'legacy'} disabled={mutation.isPending} onChange={event => {
          if (event.target.value === 'legacy') {
            const settings = { ...value.settings };
            delete settings.restic;
            delete settings.resticRetainCount;
            setDraft({ ...value, settings });
          } else if (repositoryId && directoryIdentity && worlds.length) {
            const worldId = (worlds.find(item => item.worldId === catalog.data?.data.activeWorldId) ?? worlds[0]!).worldId;
            change({ restic: { repositoryId, directoryIdentity, worldId }, allowStop: false });
          }
        }}>
          <option value="legacy">{t('backup.schedule.legacy')}</option>
          <option value="restic" disabled={!repositoryId || !directoryIdentity || !worlds.length}>restic</option>
        </select>
      </label> : null}
      {restic ? <p className="muted">{t('backup.schedule.reconnect')}</p> : null}
      {resticSupported || restic ? <p className="muted">{comparable.length < 5
        ? t(restic ? 'backup.schedule.noEstimate' : 'backup.schedule.noLegacyEstimate') : t('backup.schedule.recommendation', {
          minutes: format.format(Math.ceil(Math.max(...comparable) * 1.5 / 60_000)),
        })}</p> : null}
      {restic ? <>
        {connection.data?.data.connected && !matchesConnection ? <div className="page-stack">
          {savedWarning !== 'backup.schedule.savedRepositoryMismatch' ? <p className="inline-warning">{t('backup.schedule.repositoryMismatch')}</p> : null}
          <button type="button" className="button button--secondary"
            disabled={!connection.isSuccess || !repositoryId || !directoryIdentity || !knownResticTarget || mutation.isPending || review.isPending}
            onClick={() => {
              if (!repositoryId || !directoryIdentity || !window.confirm(t('backup.schedule.confirmRebindRepository'))) return;
              change({ restic: { ...restic, repositoryId, directoryIdentity } });
            }}>{t('backup.schedule.rebindRepository')}</button>
        </div> : null}
        {matchesConnection && worlds.length ? <label className="field-label">{t('restic.world')}
          <select value={restic.worldId} disabled={mutation.isPending}
            onChange={event => change({ restic: { ...restic, worldId: event.target.value } })}>
            {worlds.some(item => item.worldId === restic.worldId) ? null : <option value={restic.worldId}>{restic.worldId}</option>}
            {worlds.map(item => <option key={item.worldId} value={item.worldId}>{item.levelName}</option>)}
          </select>
        </label> : null}
        <label className="checkbox-line"><input type="checkbox" checked={retainCount !== undefined} disabled={mutation.isPending}
          onChange={event => {
            const settings = { ...value.settings };
            if (event.target.checked) settings.resticRetainCount = 5;
            else delete settings.resticRetainCount;
            setDraft({ ...value, settings });
          }} />{t('backup.schedule.retention')}</label>
        {retainCount !== undefined ? <label className="field-label">{t('backup.schedule.retainCount')}
          <input type="number" min={1} max={100} value={retainCount || ''} disabled={mutation.isPending}
            onChange={event => change({ resticRetainCount: Number(event.target.value) })} />
        </label> : null}
        <p className="muted">{t('backup.schedule.retentionHelp')}</p>
      </> : null}
      {query.data?.data.resticRetentionReviewRequired ? <div className="page-stack">
        <p role="alert">{t('backup.schedule.retentionReview')}</p>
        <p>{t('backup.schedule.retentionReviewHelp')}</p>
        <button type="button" className="button button--secondary"
          disabled={Boolean(draft) || mutation.isPending || review.isPending || !connection.data?.data.connected}
          onClick={() => {
            if (window.confirm(t('backup.schedule.confirmRetentionReview'))) review.mutate(query.data!.data.revision);
          }}>{t(review.isPending ? 'worldv2.checking' : 'backup.schedule.reviewRepository')}</button>
        {review.isError ? <p role="alert">{errorMessage(review.error)}</p> : null}
      </div> : null}
      {review.isSuccess && !query.data?.data.resticRetentionReviewRequired ? <p role="status">{t('backup.schedule.retentionReviewComplete')}</p> : null}
      <label className="field-label">{t('backup.interval.mode')}<select value={mode} disabled={mutation.isPending} onChange={event => {
        const next = event.target.value;
        setCustom(next === 'custom');
        if (next === 'daily') {
          const settings = { ...value.settings };
          delete settings.intervalMinutes;
          setDraft({ ...value, settings });
        } else change({ intervalMinutes: next === 'custom' ? interval ?? 15 : Number(next) });
      }}>
        <option value="daily">{t('backup.interval.daily')}</option>
        {presets.map(minutes => <option key={minutes} value={minutes}>{t('backup.interval.minutes', { count: minutes })}</option>)}
        <option value="custom">{t('backup.interval.custom')}</option>
      </select></label>
      {mode === 'custom' ? <label className="field-label">{t('backup.interval.custom')}
        <input type="number" min={1} max={1440} value={interval || ''} disabled={mutation.isPending}
          onChange={event => change({ intervalMinutes: Number(event.target.value) })} /></label> : null}
      {mode === 'daily' ? <label className="field-label">{t('worldwork.schedule.dailyTime')}<input type="time" value={value.settings.localTime} disabled={mutation.isPending} onChange={(event) => change({ localTime: event.target.value })} /></label> : null}
      <label className="field-label">{t('worldwork.schedule.timezone')}<input value={value.settings.timezone} maxLength={64} disabled={mutation.isPending} placeholder="Asia/Shanghai" onChange={(event) => change({ timezone: event.target.value })} /></label>
      {!restic ? <label className="checkbox-line"><input type="checkbox" checked={value.settings.allowStop} disabled={mutation.isPending} onChange={(event) => change({ allowStop: event.target.checked })} />{t('worldwork.schedule.allowStop')}</label> : null}
      <button className="button button--primary" disabled={!draft || mutation.isPending || review.isPending || !value.settings.localTime || !value.settings.timezone ||
        (bindingChanged && (!matchesConnection || !knownResticTarget)) ||
        (retainCount !== undefined && (!Number.isInteger(retainCount) || retainCount < 1 || retainCount > 100)) ||
        (interval !== undefined && (!Number.isInteger(interval) || interval < 1 || interval > 1440))} onClick={() => {
        if (value.settings.enabled && value.settings.allowStop && !window.confirm(t('worldwork.schedule.confirmStop'))) return;
        mutation.mutate();
      }}>{t(mutation.isPending ? 'worldwork.schedule.saving' : 'worldwork.schedule.save')}</button>
      <button className="button button--secondary" disabled={mutation.isPending || query.isFetching} onClick={async () => {
        const result = await query.refetch();
        if (result.isSuccess) { setDraft(null); setCustom(false); mutation.reset(); }
      }}>{t('worldwork.schedule.reload')}</button>
      {mutation.isError ? <p role="alert">{errorMessage(mutation.error)} {t('worldwork.schedule.retryHelp')}</p> : null}
      {mutation.isSuccess ? <p role="status">{t('worldwork.schedule.saved')}</p> : null}
      <h3>{t('worldwork.schedule.recent')}</h3>
      {history}
    </> : query.isPending ? <p>{t('worldwork.schedule.loading')}</p> : null}
  </section>;
}
