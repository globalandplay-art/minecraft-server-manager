import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import type { Operation, RestoreRequest, RollbackRequest } from '@mcsm/contracts';
import { useEffect, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { ApiClientError, api, errorMessage, shouldRetry } from '../api';
import { formatBytes } from '../format';
import { worldOperationDidNotStart } from './world-operation-status';

type Pending = { key: string; body: RestoreRequest | RollbackRequest; savedAt: number; operationId?: string };
const TTL = 24 * 60 * 60 * 1000;
function readPending(storageKey: string, rollback: boolean): Pending | null {
  try {
    const p = JSON.parse(sessionStorage.getItem(storageKey) ?? 'null') as Pending | null;
    if (!p || !/^[0-9a-f]{8}-[0-9a-f]{4}-4[0-9a-f]{3}-[89ab][0-9a-f]{3}-[0-9a-f]{12}$/iu.test(p.key) ||
      !Number.isFinite(p.savedAt) || p.savedAt > Date.now() || Date.now() - p.savedAt >= TTL || !p.body ||
      typeof p.body.confirmWorldName !== 'string' || p.body.confirmWorldName.length < 1 || p.body.confirmWorldName.length > 128 ||
      !/^[0-9a-f]{64}$/u.test(p.body.worldRevision) ||
      Object.keys(p.body).some((key) => !(rollback ? ['confirmWorldName', 'worldRevision', 'startAfterRollback'] : ['confirmWorldName', 'worldRevision', 'allowStop', 'restoreScope', 'startAfterRestore']).includes(key)) ||
      (rollback ? !('startAfterRollback' in p.body) || typeof p.body.startAfterRollback !== 'boolean' :
        !('restoreScope' in p.body) || p.body.restoreScope !== 'world-set' || p.body.allowStop !== true || typeof p.body.startAfterRestore !== 'boolean') ||
      (p.operationId !== undefined && !/^[0-9a-f-]{36}$/u.test(p.operationId))) return null;
    return p;
  } catch { return null; }
}

export function RestoreAction({ serverId, resourceId, rollback = false }: { serverId: string; resourceId: string; rollback?: boolean }) {
  const { t } = useTranslation();
  const action = rollback ? 'worldwork.restore.rollback' : 'worldwork.restore.restore';
  const storageKey = `mcsm.restore.${serverId}.${rollback ? 'rollback' : 'restore'}.${resourceId}`;
  const [pending, setPending] = useState<Pending | null>(() => readPending(storageKey, rollback));
  const [open, setOpen] = useState(false);
  const [confirmation, setConfirmation] = useState('');
  const [consent, setConsent] = useState(false);
  const [startAfter, setStartAfter] = useState(false);
  const [previousResult, setPreviousResult] = useState<Operation | null>(null);
  const client = useQueryClient();
  const plan = useQuery({ queryKey: ['restore-plan', serverId, resourceId, rollback], enabled: open && !pending,
    queryFn: ({ signal }) => rollback ? api.rollbackPlan(serverId, resourceId, signal) : api.restorePlan(serverId, resourceId, signal), retry: shouldRetry });
  const mutation = useMutation({ mutationFn: (p: Pending) => rollback
    ? api.rollback(serverId, resourceId, p.body as RollbackRequest, p.key) : api.restore(serverId, resourceId, p.body as RestoreRequest, p.key),
    onSuccess: (response, p) => {
      const saved = { ...p, operationId: response.data.operation.id };
      sessionStorage.setItem(storageKey, JSON.stringify(saved)); setPending(saved);
      if (!rollback) void client.invalidateQueries({ queryKey: ['world-operation-queue', serverId] });
    },
    onError: (error) => {
      if (error instanceof ApiClientError && error.kind === 'http' && error.status && error.status < 500 && error.code !== 'OPERATION_CONFLICT') {
        sessionStorage.removeItem(storageKey); setPending(null);
      }
    }
  });
  const operationId = pending?.operationId;
  const operation = useQuery({ queryKey: ['restore-operation', operationId], enabled: Boolean(operationId),
    queryFn: ({ signal }) => api.operation(operationId!, signal), retry: shouldRetry,
    refetchInterval: (query) => ['succeeded', 'failed', 'interrupted'].includes(query.state.data?.data.state ?? '') ? false : 500 });
  const state = operation.data?.data.state;
  const terminal = ['succeeded', 'failed', 'interrupted'].includes(state ?? '');
  const outcome = operation.data?.data;
  const resultText = (result?: Operation) => worldOperationDidNotStart(result) ? t('worldqueue.notStarted') :
    result?.step === 'waiting' ? t('restic.waiting') : result ?
      `${t(`${action}.status`, { state: t(`worldv2.state.${result.state}`) })} · ${result.step}${result.error ? ` · ${result.error.message}` : ''}` : t('worldv2.checking');
  useEffect(() => {
    if (terminal) {
      sessionStorage.removeItem(storageKey);
      void client.invalidateQueries({ queryKey: ['restore-history', serverId] });
      void client.invalidateQueries({ queryKey: ['backups', serverId] });
      void client.invalidateQueries({ queryKey: ['worlds', serverId] });
      void client.invalidateQueries({ queryKey: ['servers'] });
    }
  }, [terminal, client, storageKey, serverId]);
  const submit = () => {
    if (pending) { mutation.mutate(pending); return; }
    if (!plan.data || plan.isFetching || confirmation !== plan.data.data.worldName || !consent) return;
    const body = { confirmWorldName: confirmation, worldRevision: plan.data.data.worldRevision,
      ...(rollback ? { startAfterRollback: startAfter } : { restoreScope: 'world-set' as const, allowStop: true as const, startAfterRestore: startAfter }) };
    const p = { key: crypto.randomUUID(), body, savedAt: Date.now() };
    sessionStorage.setItem(storageKey, JSON.stringify(p)); setPending(p); mutation.mutate(p);
  };
  return <div className="page-stack">
    {!open && !pending ? <button className="button button--secondary" onClick={() => setOpen(true)}>{t(`${action}.open`)}</button> : null}
    {open && !pending ? <section className="resource-card" role="dialog" aria-label={t(`${action}.dialog`)}>
      <h3>{t(`${action}.title`)}</h3>
      <p>{t('worldwork.restore.help')}</p>
      {plan.isPending ? <p>{t('worldwork.restore.loading')}</p> : plan.isError ? <p role="alert">{errorMessage(plan.error)}</p> : plan.data ? <>
        <p>{plan.data.data.worldName} · {plan.data.data.minecraftVersion} · {formatBytes(plan.data.data.sizeBytes)}</p>
        <label className="field-label">{t('worldwork.restore.name')}<input autoFocus value={confirmation} maxLength={128} onChange={(event) => setConfirmation(event.target.value)} /></label>
        <label className="checkbox-line"><input type="checkbox" checked={consent} onChange={(event) => setConsent(event.target.checked)} />{t('worldwork.restore.approve')}</label>
        <label className="checkbox-line"><input type="checkbox" checked={startAfter} onChange={(event) => setStartAfter(event.target.checked)} />{t(`${action}.start`)}</label>
        <button className="button button--primary" disabled={mutation.isPending || plan.isFetching || !consent || confirmation !== plan.data.data.worldName} onClick={submit}>{t(`${action}.confirm`)}</button>
      </> : null}
      <button className="button button--secondary" onClick={() => void plan.refetch()}>{t('worldwork.restore.reload')}</button>
      <button className="button button--secondary" onClick={() => setOpen(false)}>{t('common.cancel')}</button>
    </section> : null}
    {pending && !operationId ? <><p role="status">{t('worldwork.restore.unknown')}</p><button className="button button--secondary" disabled={mutation.isPending} onClick={submit}>{t('worldwork.restore.retry')}</button></> : null}
    {previousResult ? <p>{resultText(previousResult)}</p> : null}
    {operationId ? <p role="status">{resultText(outcome)}</p> : null}
    {worldOperationDidNotStart(outcome) && outcome?.error ? <p role="alert">{outcome.error.message}</p> : null}
    {terminal ? <button className="button button--secondary" onClick={() => {
      setPreviousResult(outcome ?? null); sessionStorage.removeItem(storageKey); setPending(null);
      setConfirmation(''); setConsent(false); setStartAfter(false); mutation.reset(); setOpen(true);
      void plan.refetch();
    }}>{t(`${action}.again`)}</button> : null}
    {mutation.isError ? <p role="alert">{errorMessage(mutation.error)}</p> : null}
    {operation.isError ? <><p role="alert">{errorMessage(operation.error)}</p><button className="button button--secondary" onClick={() => void operation.refetch()}>{t('worldwork.restore.poll')}</button></> : null}
  </div>;
}

export function RestoreHistory({ serverId }: { serverId: string }) {
  const { t, i18n } = useTranslation();
  const history = useQuery({ queryKey: ['restore-history', serverId], queryFn: ({ signal }) => api.restoreHistory(serverId, signal), retry: shouldRetry });
  return <section className="resource-card page-stack"><h2>{t('worldwork.restore.history')}</h2>
    <button className="button button--secondary" onClick={() => void history.refetch()}>{t('worldwork.restore.historyRefresh')}</button>
    {history.isError ? <p role="alert">{errorMessage(history.error)}</p> : null}
    {history.data?.data.items.map((item) => <div key={item.operationId} className="page-stack">
      <p>{t('worldwork.restore.record', { id: item.operationId })} · {i18n.exists(`worldwork.restore.state.${item.state}`) ? t(`worldwork.restore.state.${item.state}`) : item.state}</p>
      {item.rollbackAvailable ? <RestoreAction serverId={serverId} resourceId={item.operationId} rollback /> :
        item.state === 'rolled-back' ? null : <p className="muted">{t('worldwork.restore.noRollback')}</p>}
    </div>)}
  </section>;
}
