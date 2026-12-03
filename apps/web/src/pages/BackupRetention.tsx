import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import type { BackupRetentionResponse } from '@mcsm/contracts';
import { api, errorMessage, shouldRetry } from '../api';
import { number } from '../i18n';

export function BackupRetention({ serverId }: { serverId: string }) {
  const { t } = useTranslation();
  const client = useQueryClient(), queryKey = ['backup-retention', serverId];
  const query = useQuery({ queryKey, queryFn: ({ signal }) => api.backupRetention(serverId, signal), retry: shouldRetry, refetchInterval: 15_000 });
  const [draft, setDraft] = useState<BackupRetentionResponse['data'] | null>(null), value = draft ?? query.data?.data;
  const saved = (result: BackupRetentionResponse) => { client.setQueryData(queryKey, result); setDraft(null); void client.invalidateQueries({ queryKey: ['backups', serverId] }); };
  const mutation = useMutation({ mutationFn: () => api.saveBackupRetention(serverId, { revision: value!.revision, settings: value!.settings }), onSuccess: saved });
  const run = useMutation({ mutationFn: () => api.runBackupRetention(serverId, query.data!.data.revision), onSuccess: saved });
  const busy = mutation.isPending || run.isPending;
  const change = (patch: Partial<BackupRetentionResponse['data']['settings']>) => { if (value) setDraft({ ...value, settings: { ...value.settings, ...patch } }); };
  const valid = value && Number.isInteger(value.settings.retainCount) && value.settings.retainCount >= 1 && value.settings.retainCount <= 100 &&
    Number.isInteger(value.settings.retainDays) && value.settings.retainDays >= 1 && value.settings.retainDays <= 365;
  const lastRun = query.data?.data.lastRun;
  return <section className="resource-card backup-create">
    <h2>{t('worldwork.retention.title')}</h2>
    <p className="muted">{t('worldwork.retention.help')}</p>
    {query.isError ? <p role="alert">{errorMessage(query.error)}</p> : null}
    {value ? <>
      <label className="checkbox-line"><input type="checkbox" checked={value.settings.enabled} disabled={busy} onChange={(event) => change({ enabled: event.target.checked })} />{t('worldwork.retention.enable')}</label>
      <label className="field-label">{t('worldwork.retention.count')}<input type="number" min={1} max={100} value={value.settings.retainCount} disabled={busy} onChange={(event) => change({ retainCount: Number(event.target.value) })} /></label>
      <label className="field-label">{t('worldwork.retention.days')}<input type="number" min={1} max={365} value={value.settings.retainDays} disabled={busy} onChange={(event) => change({ retainDays: Number(event.target.value) })} /></label>
      <button className="button button--primary" disabled={!draft || !valid || busy} onClick={() => {
        if (value.settings.enabled && !window.confirm(t('worldwork.retention.confirmSave'))) return;
        mutation.mutate();
      }}>{t('worldwork.retention.save')}</button>
      <button className="button button--secondary" disabled={busy || Boolean(draft) || !query.data?.data.settings.enabled} onClick={() => {
        if (!window.confirm(t('worldwork.retention.confirmRun'))) return; run.mutate();
      }}>{t(run.isPending ? 'worldwork.retention.running' : 'worldwork.retention.run')}</button>
      <button className="button button--secondary" disabled={busy || query.isFetching} onClick={async () => {
        const result = await query.refetch();
        if (result.isSuccess) { setDraft(null); mutation.reset(); run.reset(); }
      }}>{t('worldwork.retention.reload')}</button>
      {mutation.isError || run.isError ? <p role="alert">{errorMessage(mutation.error ?? run.error)} {t('worldwork.retention.retryHelp')}</p> : null}
      {lastRun ? <div role="status"><p>{t('worldwork.retention.last', { state: t(`worldwork.retention.state.${lastRun.state}`) })}
        {lastRun.code ? ` · ${lastRun.code}` : ''} · {t('worldwork.retention.totals', { removed: number(lastRun.removed.length), retained: number(lastRun.retained.length) })}</p>
        {lastRun.retained.map(({ id, reason }) => <p key={id}>{id} · {t(`worldwork.retention.reason.${reason}`, { defaultValue: reason })}</p>)}</div> : <p className="muted">{t('worldwork.retention.noRun')}</p>}
    </> : query.isPending ? <p>{t('worldwork.retention.loading')}</p> : null}
  </section>;
}
