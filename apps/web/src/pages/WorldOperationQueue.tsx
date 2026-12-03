import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useTranslation } from 'react-i18next';
import type { WorldTask } from '@mcsm/contracts';
import { api, errorMessage } from '../api';
import { formatBytes } from '../format';
import { number } from '../i18n';
import { localizeClientError } from '../i18n/error-presentation';

function TaskStatus({ task, onInspectWorldRecovery }: { task: WorldTask; onInspectWorldRecovery?: () => void }) {
  const { t, i18n } = useTranslation();
  const status = task.step === 'cancelled' ? t('worldqueue.cancelled') : task.step === 'waiting-rejected' ||
    task.error?.code === 'WORLD_QUEUE_RESTARTED' || task.error?.code === 'BACKUP_QUEUE_RESTARTED' ?
      t('worldqueue.notStarted') : t(`worldv2.state.${task.state}`);
  return <li>
    <strong>{t(`worldqueue.kind.${task.kind}`)}</strong>{' · '}{status}{' · '}<code>{task.id.slice(0, 8)}</code>
    <div className="muted"><time dateTime={task.updatedAt}>{new Date(task.updatedAt).toLocaleString(i18n.language)}</time>{' · '}<code>{task.step}</code></div>
    {task.state === 'running' && task.progress !== null ?
      <progress max={100} value={task.progress} aria-label={t('worldqueue.progress')} /> : null}
    {task.metrics ? <p className="muted">
      {t('backup.schedule.duration', { seconds: number(task.metrics.durationMs / 1000, { maximumFractionDigits: 1 }) })}{' · '}
      {t('restic.transferred', { size: formatBytes(task.metrics.transferredBytes) })}
    </p> : null}
    {task.legacyMetrics ? <p className="muted">
      {t('backup.schedule.duration', { seconds: number(task.legacyMetrics.durationMs / 1000, { maximumFractionDigits: 1 }) })}{' · '}
      {t('backup.schedule.copied', { size: formatBytes(task.legacyMetrics.sizeBytes) })}
    </p> : null}
    {task.error ? <p className="inline-warning"><code>{task.error.code}</code>{' · '}
      {localizeClientError(task.error.message, task.error.code)}</p> : null}
    {task.kind === 'world-replace' && onInspectWorldRecovery &&
      (task.state === 'interrupted' && task.error?.code === 'RECOVERY_REQUIRED' || task.state === 'succeeded' && task.step === 'completed') ?
      <button type="button" className="button button--secondary" onClick={onInspectWorldRecovery}>
        {t('worldqueue.inspectRecovery')}
      </button> : null}
  </li>;
}

export function WorldOperationQueue({ serverId, onInspectWorldRecovery }: { serverId: string; onInspectWorldRecovery?: () => void }) {
  const { t } = useTranslation();
  const client = useQueryClient();
  const key = ['world-operation-queue', serverId];
  const queue = useQuery({ queryKey: key, queryFn: ({ signal }) => api.worldOperationQueue(serverId, signal),
    retry: false, refetchInterval: 3000 });
  const cancel = useMutation({ mutationFn: (id: string) => api.cancelWorldOperation(serverId, id),
    onSettled: () => { void client.invalidateQueries({ queryKey: key }); } });
  const tasks = queue.data?.data;
  const items = tasks?.items;
  const error = queue.error ?? cancel.error;
  return <section className="resource-card page-stack">
    {tasks?.active ? <>
      <h3>{t('worldqueue.active')}</h3>
      <ul aria-label={t('worldqueue.active')}><TaskStatus task={tasks.active} /></ul>
    </> : null}
    <h3>{items ? t('restic.queue', { count: items.length }) : t('worldqueue.title')}</h3>
    {error ? <p role="alert" className="inline-warning">{errorMessage(error)}</p> : null}
    {items?.length ? <ol>{items.map(item => <li key={item.id}>
      <span>{t(`worldqueue.kind.${item.kind}`)}</span>{' · '}<code>{item.id.slice(0, 8)}</code>{' '}
      <button type="button" className="button button--secondary" disabled={cancel.isPending}
        onClick={() => cancel.mutate(item.id)}>{t(item.kind === 'backup' ? 'restic.cancelWaiting' : 'worldqueue.cancel')}</button>
    </li>)}</ol> : null}
    {tasks?.recent?.length ? <details>
      <summary>{t('worldqueue.recent')}</summary>
      <ol aria-label={t('worldqueue.recent')}>{tasks.recent.map(task =>
        <TaskStatus key={task.id} task={task} {...(onInspectWorldRecovery ? { onInspectWorldRecovery } : {})} />)}</ol>
    </details> : null}
  </section>;
}
