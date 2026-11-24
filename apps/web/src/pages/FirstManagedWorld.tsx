import { useEffect, useRef, useState } from 'react';
import { useMutation } from '@tanstack/react-query';
import { useTranslation } from 'react-i18next';
import { api, errorMessage } from '../api';

type Pending = { phase: 'start-sent' | 'running' | 'stop-sent' | 'stopped' | 'settled'; key: string;
  startOperationId?: string; stopOperationId?: string };
const uuid = /^[0-9a-f]{8}-[0-9a-f]{4}-4[0-9a-f]{3}-[89ab][0-9a-f]{3}-[0-9a-f]{12}$/iu;

export function FirstManagedWorld({ serverId, executionOperationId, worldId, resumeOnly = false, onComplete }: {
  serverId: string; executionOperationId: string; worldId?: string; resumeOnly?: boolean; onComplete?: () => void;
}) {
  const { t } = useTranslation();
  const storageKey = `lt.firstManagedWorld.${serverId}.${executionOperationId}`;
  const [blocked, setBlocked] = useState(false);
  const [pending, setPending] = useState<Pending | null>(() => {
    try {
      const raw = sessionStorage.getItem(storageKey);
      if (!raw) return null;
      const value = JSON.parse(raw) as Pending;
      if (!value || !['start-sent', 'running', 'stop-sent', 'stopped', 'settled'].includes(value.phase) || !uuid.test(value.key) ||
          value.phase !== 'start-sent' && (typeof value.startOperationId !== 'string' || !uuid.test(value.startOperationId)) ||
          value.stopOperationId !== undefined && !uuid.test(value.stopOperationId) || value.phase === 'settled' && !value.stopOperationId) {
        return { phase: 'start-sent', key: '' };
      }
      return value;
    } catch { return { phase: 'start-sent', key: '' }; }
  });
  const sending = useRef(false), mounted = useRef(true);
  useEffect(() => { mounted.current = true; return () => { mounted.current = false; }; }, []);
  const save = (value: Pending) => {
    try {
      sessionStorage.setItem(storageKey, JSON.stringify(value));
      if (sessionStorage.getItem(storageKey) !== JSON.stringify(value)) throw new Error('readback');
      setPending(value);
      return true;
    } catch { setBlocked(true); return false; }
  };
  const action = useMutation({ retry: false, mutationFn: async (request: Pending) => {
    const starting = request.phase === 'start-sent';
    const response = starting
      ? await api.startFirstManagedWorld(serverId, executionOperationId, request.key)
      : await api.stopFirstManagedWorld(serverId, request.startOperationId!, request.key);
    const operation = response.data.operation;
    if (operation.serverId !== serverId || operation.kind !== (starting ? 'start' : 'stop') || !uuid.test(operation.id)) {
      throw new Error(t('worldv2.firstManaged.unknown'));
    }
    return { request, operation };
  }, onSuccess: ({ request, operation }) => {
    if (!mounted.current) return;
    if (request.phase === 'start-sent') save({ phase: 'running', key: request.key, startOperationId: operation.id });
    else save({ ...request, phase: 'stopped', stopOperationId: operation.id });
  }, onSettled: () => { sending.current = false; } });
  const settlement = useMutation({ retry: false, mutationFn: async (request: Pending) => {
    const { data } = await api.settleFirstManagedWorld(serverId, request.stopOperationId!);
    if (data.serverId !== serverId || data.worldId !== worldId || data.stopOperationId !== request.stopOperationId || data.recoveryRequired !== false) {
      throw new Error(t('worldv2.firstManaged.unknown'));
    }
    return { ...request, phase: 'settled' as const };
  }, onSuccess: value => { if (mounted.current) save(value); }, onSettled: () => { sending.current = false; } });
  const submit = (phase: 'start-sent' | 'stop-sent') => {
    if (sending.current || blocked || action.isPending) return;
    if (phase === 'start-sent' ? pending !== null : pending?.phase !== 'running') return;
    const next: Pending = { phase, key: crypto.randomUUID(),
      ...(phase === 'stop-sent' ? { startOperationId: pending!.startOperationId } : {}) };
    if (!save(next)) return;
    sending.current = true;
    action.mutate(next);
  };
  const unknown = pending?.phase === 'start-sent' || pending?.phase === 'stop-sent';
  return <div className="page-stack">
    <p className="muted">{t('worldv2.firstManaged.help')}</p>
    {!pending && !resumeOnly ? <button className="button button--secondary" disabled={blocked || action.isPending}
      onClick={() => submit('start-sent')}>{t('worldv2.firstManaged.start')}</button> : null}
    {pending?.phase === 'running' ? <>
      <p role="status">{t('worldv2.firstManaged.running')}</p>
      <button className="button button--secondary" disabled={blocked || action.isPending}
        onClick={() => submit('stop-sent')}>{t('worldv2.firstManaged.stop')}</button>
    </> : null}
    {pending?.phase === 'stopped' ? <>
      <p role="status">{t('worldv2.firstManaged.stopped')}</p>
      {worldId && pending.stopOperationId ? <button className="button button--secondary" disabled={blocked || settlement.isPending}
        onClick={() => {
          if (blocked || sending.current) return;
          sending.current = true;
          settlement.mutate(pending);
        }}>{t('worldv2.firstManaged.settle')}</button> : null}
    </> : null}
    {pending?.phase === 'settled' ? <>
      <p role="status">{t('worldv2.firstManaged.settled')}</p>
      {onComplete ? <button className="button button--secondary" onClick={onComplete}>{t('worldv2.done')}</button> : null}
    </> : null}
    {action.isPending || settlement.isPending ? <p role="status">{t('worldv2.checking')}</p> : null}
    {unknown && !action.isPending || blocked ? <p role="alert">{t('worldv2.firstManaged.unknown')}</p> : null}
    {action.error ? <p role="alert" className="inline-warning">{errorMessage(action.error)}</p> : null}
    {settlement.error ? <p role="alert" className="inline-warning">{errorMessage(settlement.error)}</p> : null}
  </div>;
}
