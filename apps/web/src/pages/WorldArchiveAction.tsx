import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useEffect, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Value } from '@sinclair/typebox/value';
import { worldArchiveRequestSchema, type WorldArchiveRequest, type WorldInfo } from '@mcsm/contracts';
import { api, ApiClientError, errorMessage, shouldRetry } from '../api';
import { formatBytes } from '../format';
import { number } from '../i18n';
import { worldOperationDidNotStart } from './world-operation-status';
type Submission = { key:string; savedAt:number; body:WorldArchiveRequest; operationId?:string };

export function WorldArchiveAction({ serverId, world, running, allowed }: { serverId:string; world:WorldInfo | undefined; running:boolean; allowed:boolean }) {
  const { t } = useTranslation();
  const storageKey = `mcsm.pendingWorldArchive.${serverId}`;
  const [confirmation,setConfirmation] = useState('');
  const [approved,setApproved] = useState(false);
  const [failedMessage,setFailedMessage] = useState<string | null>(null);
  const [submission,setSubmission] = useState<Submission | null>(() => {
    try {
      const saved = JSON.parse(sessionStorage.getItem(storageKey) ?? 'null') as Submission | null;
      if (saved && /^[0-9a-f]{8}-[0-9a-f]{4}-4[0-9a-f]{3}-[89ab][0-9a-f]{3}-[0-9a-f]{12}$/iu.test(saved.key) &&
        Number.isFinite(saved.savedAt) && Date.now() >= saved.savedAt && Date.now() - saved.savedAt < 86400000 && Value.Check(worldArchiveRequestSchema,saved.body) &&
        (saved.operationId === undefined || /^[0-9a-f-]{36}$/iu.test(saved.operationId))) return saved;
    } catch { /* UI storage grants no filesystem authority. */ }
    sessionStorage.removeItem(storageKey); return null;
  });
  const client = useQueryClient();
  const mutation = useMutation({ mutationFn:(request:Submission) => api.archiveWorld(serverId,request.body,request.key),
    onSuccess:(response,request) => {
      const next = { ...request,operationId:response.data.operation.id };
      setSubmission(next); sessionStorage.setItem(storageKey,JSON.stringify(next));
      void client.invalidateQueries({ queryKey:['world-operation-queue',serverId] });
    },
    onError:(error) => {
      if (error instanceof ApiClientError && error.kind === 'http' && error.status && error.status >= 400 && error.status < 500 && error.code !== 'OPERATION_CONFLICT') {
        sessionStorage.removeItem(storageKey); setSubmission(null); setConfirmation(''); setApproved(false);
        void client.invalidateQueries({ queryKey:['worlds',serverId] });
      }
    }
  });
  const operation = useQuery({ queryKey:['world-archive-operation',submission?.operationId],queryFn:({ signal }) => api.operation(submission!.operationId!,signal),
    enabled:Boolean(submission?.operationId),retry:shouldRetry,refetchInterval:(query) => ['succeeded','failed','interrupted'].includes(query.state.data?.data.state ?? '') ? false : 500 });
  const terminal = ['succeeded','failed','interrupted'].includes(operation.data?.data.state ?? '');
  const outcome = operation.data?.data;
  const notStarted = worldOperationDidNotStart(outcome);
  useEffect(() => {
    if (terminal && outcome) {
      const definiteFailure = outcome.state === 'failed' && outcome.error?.code !== 'RECOVERY_REQUIRED' && !notStarted;
      if (outcome.state === 'succeeded' || definiteFailure) sessionStorage.removeItem(storageKey);
      if (definiteFailure) {
        setFailedMessage(outcome.error?.message ?? '');
        setSubmission(null); setConfirmation(''); setApproved(false);
      }
      for (const key of ['worlds','world-archives','backups','servers']) void client.invalidateQueries({ queryKey:key === 'servers' ? [key] : [key,serverId] });
    }
  },[terminal,outcome,notStarted,storageKey,client,serverId]);
  useEffect(() => { setConfirmation(''); setApproved(false); },[world?.worldId,world?.worldRevision]);
  if (!world && !submission) return null;
  return <section className="resource-card page-stack">
    <h3>{t('worldwork.archive.title')}</h3>
    <p className="muted">{t('worldwork.archive.help')}</p>
    <p className="muted">{world?.name.value ?? submission?.body.confirmWorldName} · {world?.minecraftVersion.value ?? t('worldwork.unavailable')} · {t('worldwork.archive.revision')}{' '}
      <span style={{ overflowWrap:'anywhere' }}>{world?.worldRevision ?? submission?.body.worldRevision ?? t('worldwork.unavailable')}</span></p>
    {running ? <p className="inline-warning">{t('worldwork.archive.stop')}</p> : <p className="muted">{t('worldwork.archive.stopped')}</p>}
    {!submission && world ? <>
      <label className="field-label">{t('worldwork.archive.name')}<input value={confirmation} onChange={(event) => setConfirmation(event.target.value)} /></label>
      <label className="checkbox-line"><input type="checkbox" checked={approved} onChange={(event) => setApproved(event.target.checked)} />{t('worldwork.archive.approve')}</label>
      <button className="button button--secondary" disabled={!allowed || mutation.isPending || !approved || confirmation !== world.name.value || !world.worldRevision} onClick={() => {
        const request:Submission = { key:crypto.randomUUID(),savedAt:Date.now(),body:{ worldId:world.worldId,confirmWorldName:confirmation,worldRevision:world.worldRevision!,intent:'archive-world-set',allowStop:approved } };
        setFailedMessage(null);
        setSubmission(request); sessionStorage.setItem(storageKey,JSON.stringify(request)); mutation.mutate(request);
      }}>{t('worldwork.archive.submit')}</button>
    </> : submission && !submission.operationId ? <><p className="muted">{t('worldwork.archive.unknown')}</p><button className="button button--secondary" disabled={mutation.isPending || Date.now() - submission.savedAt >= 86400000} onClick={() => mutation.mutate(submission)}>{t('worldwork.archive.retry')}</button></> : null}
    {mutation.isError ? <p role="alert" className="inline-warning">{errorMessage(mutation.error)}</p> : null}
    {operation.isError ? <p role="alert" className="inline-warning">{errorMessage(operation.error)}</p> : null}
    {failedMessage !== null ? <p role="alert" className="inline-warning">{failedMessage || t('worldwork.archive.failure')}</p> : null}
    {outcome && !notStarted ? <p role="status">{outcome.step === 'waiting' ? t('restic.waiting') :
      outcome.state === 'succeeded' ? t('worldwork.archive.success') :
        <>{t('worldwork.operation.status', { state: t(`worldv2.state.${outcome.state}`) })} · {outcome.step}</>}</p> : null}
    {notStarted ? <>
      <p role="status">{t('worldqueue.notStarted')}</p>
      <button className="button button--secondary" onClick={() => {
        sessionStorage.removeItem(storageKey);
        setSubmission(null); setConfirmation(''); setApproved(false);
      }}>{t('worldv2.done')}</button>
    </> : null}
    {outcome?.error ? <p role="alert" className="inline-warning">{outcome.error.message}</p> : null}
  </section>;
}

export function WorldArchiveList({ serverId }: { serverId:string }) {
  const { t, i18n } = useTranslation();
  const query = useQuery({ queryKey:['world-archives',serverId],queryFn:({ signal }) => api.worldArchives(serverId,signal),retry:shouldRetry });
  return <section className="resource-card page-stack"><h2>{t('worldwork.archive.history')}</h2>
    {query.isPending ? <p className="muted">{t('worldwork.archive.loading')}</p> : query.isError ? <p role="alert" className="inline-warning">{errorMessage(query.error)}</p> : query.data?.data.items.length ? query.data.data.items.map((archive) => <div key={archive.id}>
      <h3>{archive.name}</h3><p>{archive.minecraftVersion} · {t('worldwork.backup.files', { count: archive.fileCount, formatted: number(archive.fileCount) })} · {formatBytes(archive.sizeBytes)}</p>
      <p className="muted">{t('worldwork.archive.verified')} {new Date(archive.createdAt).toLocaleString(i18n.language)}</p>
    </div>) : <p className="muted">{t('worldwork.archive.empty')}</p>}
  </section>;
}
