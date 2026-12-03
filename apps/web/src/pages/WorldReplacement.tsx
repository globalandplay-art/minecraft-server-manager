import { worldOperationDidNotStart } from './world-operation-status';
import { useEffect, useRef, useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useTranslation } from 'react-i18next';
import { Value } from '@sinclair/typebox/value';
import { worldReplacementApprovalSchema, worldReplacementRollbackRequestSchema, type WorldReplacementApproval, type WorldReplacementRollbackRequest } from '@mcsm/contracts';
import { api, ApiClientError, errorMessage, shouldRetry } from '../api';

type Pending = { version: 1; serverId: string; key: string; body: WorldReplacementApproval; operationId?: string; rollbackApproval?: WorldReplacementRollbackRequest };
type VerificationTarget = { operationId: string; previousWorldId: string; worldName: string; worldId?: string };
const uuid = /^[0-9a-f]{8}-[0-9a-f]{4}-4[0-9a-f]{3}-[89ab][0-9a-f]{3}-[0-9a-f]{12}$/iu;
const runningSteps = new Map([
  ['replacement-preparing-guard', 'worldv2.replacement.preparingGuard'],
  ['replacement-staging-world', 'worldv2.replacement.stagingWorld'],
  ['replacement-installing-world', 'worldv2.replacement.installingWorld'],
  ['replacement-verifying-files', 'worldv2.replacement.verifyingFiles'],
]);
function read(key: string, serverId: string): { pending: Pending | null; blocked: boolean } {
  try {
    const raw = sessionStorage.getItem(key); if (raw === null) return { pending: null, blocked: false };
    const value = JSON.parse(raw) as Pending;
    if (!value || value.version !== 1 || value.serverId !== serverId || typeof value.key !== 'string' || !uuid.test(value.key) ||
        !Value.Check(worldReplacementApprovalSchema, value.body) ||
        (value.operationId !== undefined && (typeof value.operationId !== 'string' || !uuid.test(value.operationId)))) return { pending: null, blocked: true };
    const approval = value.rollbackApproval;
    if (approval !== undefined && (!Value.Check(worldReplacementRollbackRequestSchema, approval) ||
        approval.operationId !== value.operationId || approval.originalWorldId !== value.body.currentWorldId ||
        approval.worldName !== value.body.confirmWorldName)) return { pending: null, blocked: true };
    return { pending: value, blocked: false };
  } catch { return { pending: null, blocked: true }; }
}
function readDiscoveredRollback(key: string): WorldReplacementRollbackRequest | null {
  try {
    const value: unknown = JSON.parse(sessionStorage.getItem(key) ?? 'null');
    return Value.Check(worldReplacementRollbackRequestSchema, value) ? value : null;
  } catch { return null; }
}
type Props = { serverId: string; uploadId: string | null; recoveryRequired?: boolean; onLifecycle?: () => void; onAcknowledged?: () => void };
export function WorldReplacement(props: Props) { return <ReplacementInstance key={props.serverId} {...props} />; }
function ReplacementInstance({ serverId, uploadId, recoveryRequired = false, onLifecycle, onAcknowledged }: Props) {
  const { t } = useTranslation(), client = useQueryClient(), storageKey = `lt.pendingWorldReplacement.${serverId}`;
  const rollbackKey = `lt.discoveredWorldRollback.${serverId}`;
  const [initial] = useState(() => read(storageKey, serverId));
  const [pending, setPending] = useState(initial.pending), [blocked, setBlocked] = useState(initial.blocked);
  const [savedRollback, setSavedRollback] = useState(() => readDiscoveredRollback(rollbackKey));
  const [confirmation, setConfirmation] = useState('');
  const mounted = useRef(true), sending = useRef(false), verifying = useRef(false), rollingBack = useRef(false);
  const notified = useRef<string | null>(null), epoch = useRef(0), request = useRef<AbortController | null>(null);
  useEffect(() => { mounted.current = true; return () => { mounted.current = false; epoch.current++; request.current?.abort(); }; }, []);
  const plan = useMutation({ retry: false, mutationFn: async (id: string) => {
    request.current?.abort(); const abort = new AbortController(); request.current = abort; const current = ++epoch.current;
    const result = await api.worldReplacementPlan(serverId, id, abort.signal);
    if (abort.signal.aborted || epoch.current !== current) throw new Error(t('worldv2.activationDiscarded'));
    return result;
  } });
  useEffect(() => { epoch.current++; request.current?.abort(); setConfirmation(''); plan.reset(); }, [uploadId, plan.reset]);
  const submit = useMutation({ retry: false, mutationFn: async (value: Pending) => {
    const response = await api.replaceWorld(value.serverId, value.body, value.key), operation = response.data.operation;
    if (operation.serverId !== value.serverId || operation.kind !== 'world-replace' || !uuid.test(operation.id)) throw new Error(t('worldv2.inspect'));
    return operation;
  }, onSuccess: (operation, value) => {
    const next = { ...value, operationId: operation.id };
    try {
      const saved = read(storageKey, value.serverId);
      if (saved.blocked || saved.pending?.key !== value.key || JSON.stringify(saved.pending.body) !== JSON.stringify(value.body) ||
          saved.pending.operationId !== undefined && saved.pending.operationId !== operation.id) throw new Error('pending-request-changed');
      sessionStorage.setItem(storageKey, JSON.stringify(next));
    } catch { if (mounted.current) setBlocked(true); }
    if (mounted.current) { setPending(next); onLifecycle?.(); }
  }, onSettled: () => { sending.current = false; } });
  const send = (value: Pending) => { if (!sending.current) { sending.current = true; submit.mutate(value); } };
  const observedId = pending?.operationId ?? savedRollback?.operationId;
  const operation = useQuery({ queryKey: ['replacement-operation', serverId, observedId],
    queryFn: ({ signal }) => api.operation(observedId!, signal), enabled: Boolean(observedId), retry: shouldRetry,
    staleTime: 0, refetchOnMount: 'always',
    refetchInterval: query => {
      const status = query.state.data?.data;
      if (!status) return 1000;
      if (['succeeded', 'failed', 'interrupted'].includes(status.state)) return false;
      // Read active transitions promptly so that the confirmation control
      // becomes available as soon as the operation reaches a terminal state.
      return status.step !== 'waiting' && Date.now() - submit.submittedAt < 10_000 && submit.submittedAt > 0 ? 250 : 1000;
    } });
  const observed = operation.data?.data;
  const bound = observed?.id === observedId && observed?.serverId === serverId && observed?.kind === 'world-replace';
  const fresh = operation.isSuccess && operation.isFetchedAfterMount && !operation.isFetching;
  const notStarted = fresh && bound && worldOperationDidNotStart(observed);
  const runningStep = bound && observed?.state === 'running'
    ? runningSteps.get(observed.step) ?? 'worldv2.checking'
    : undefined;
  useEffect(() => {
    if (!fresh || !bound || !observed || !['succeeded', 'failed', 'interrupted'].includes(observed.state) || notified.current === observed.id) return;
    notified.current = observed.id; onLifecycle?.();
  }, [fresh, bound, observed, onLifecycle]);
  const verify = useMutation({ retry: false, mutationFn: (target: VerificationTarget) => api.verifyWorldReplacement(serverId, target.operationId),
    onSettled: () => { verifying.current = false; } });
  const startVerification = (target: VerificationTarget) => {
    if (!verifying.current && !rollingBack.current) { verifying.current = true; verify.mutate(target); }
  };
  const inspection = useMutation({ retry: false, mutationFn: (id: string) => api.inspectWorldReplacement(serverId, id) });
  const retained = inspection.isSuccess && pending && inspection.data.data.operationId === pending.operationId &&
    inspection.data.data.originalWorldId === pending.body.currentWorldId && inspection.data.data.worldName === pending.body.confirmWorldName
    ? inspection.data.data : undefined;
  const rollbackTarget = retained?.state === 'original-in-place' ? undefined : pending?.rollbackApproval ?? retained;
  const rollback = useMutation({ retry: false, mutationFn: async (body: WorldReplacementRollbackRequest) => {
    const result = await api.rollbackWorldReplacement(serverId, body);
    const receipt = result.data;
    if (receipt.id !== body.operationId || receipt.serverId !== serverId || receipt.kind !== 'world-replace' ||
        receipt.state !== 'failed' || receipt.step !== 'rollback-verified' || receipt.result?.resourceId !== body.originalWorldId ||
        receipt.result.rollbackAvailable !== false) throw new Error(t('worldv2.inspect'));
    return result;
  },
    onSettled: async () => {
      try {
        if (!mounted.current) return;
        if (pending?.operationId || savedRollback) await operation.refetch();
        if (mounted.current) onLifecycle?.();
      } finally { rollingBack.current = false; }
    } });
  const rolledBack = fresh && bound && observed?.state === 'failed' && observed.step === 'rollback-verified' &&
    observed.result?.resourceId === pending?.body.currentWorldId && observed.result?.rollbackAvailable === false;
  const discoveredRolledBack = rollback.isSuccess || Boolean(savedRollback && fresh && bound &&
    observed?.state === 'failed' && observed.step === 'rollback-verified' &&
    observed.result?.resourceId === savedRollback.originalWorldId && observed.result?.rollbackAvailable === false);
  useEffect(() => {
    if (pending || !savedRollback || !discoveredRolledBack) return;
    void client.invalidateQueries({ queryKey: ['pending-replacement-inspection', serverId] });
    void client.invalidateQueries({ queryKey: ['pending-rollback-predecessor', serverId] });
    void client.invalidateQueries({ queryKey: ['world-library', serverId] });
    void client.invalidateQueries({ queryKey: ['servers'] });
  }, [client, discoveredRolledBack, pending, savedRollback, serverId]);
  const recoveryKey = ['pending-rollback-predecessor', serverId];
  const recovery = useQuery({ queryKey: recoveryKey, enabled: recoveryRequired && !pending, retry: false, refetchOnMount: 'always',
    queryFn: ({ signal }) => api.pendingRollbackPredecessor(serverId, signal) });
  const discovered = recoveryRequired && !pending && recovery.isSuccess && recovery.isFetchedAfterMount && !recovery.isFetching ? recovery.data.data : null;
  const inspectionDiscovery = useQuery({ queryKey: ['pending-replacement-inspection', serverId], enabled: recoveryRequired && !pending,
    retry: false, refetchOnMount: 'always', queryFn: ({ signal }) => api.pendingReplacementInspection(serverId, signal) });
  const waitingInspection = recoveryRequired && !pending && inspectionDiscovery.isSuccess &&
    inspectionDiscovery.isFetchedAfterMount && !inspectionDiscovery.isFetching ? inspectionDiscovery.data.data : null;
  const discoveredInspection = waitingInspection && inspection.data?.data.operationId === waitingInspection.operationId
    ? inspection.data.data : null;
  const discoveryFailed = recoveryRequired && !pending && recovery.error &&
    !(recovery.error instanceof ApiClientError && recovery.error.status === 404);
  const verifyPredecessor = useMutation({
    retry: false,
    mutationFn: async (target: { operationId: string; worldId: string }) => {
      const { data } = await api.verifyWorldReplacement(serverId, target.operationId, 'confirm-rollback-predecessor');
      if (data.serverId !== serverId || data.kind !== 'world-replace' || data.result?.resourceId !== target.worldId ||
          !(data.state === 'succeeded' || (data.id === target.operationId && data.state === 'failed' && data.step === 'rollback-verified'))) {
        throw new Error(t('worldv2.inspect'));
      }
    },
    onSuccess: () => {
      void client.invalidateQueries({ queryKey: recoveryKey });
      void client.invalidateQueries({ queryKey: ['servers'] });
      if (mounted.current) onLifecycle?.();
    },
    onSettled: () => { verifying.current = false; },
  });
  const beginRollback = () => {
    const target = pending ? rollbackTarget : savedRollback ?? (discoveredInspection?.state === 'preserved-before-install' ? discoveredInspection : null);
    if (!target || blocked || rollingBack.current || verifying.current ||
        !window.confirm(t('worldv2.replacement.rollbackConfirm', { name: target.worldName }))) return;
    const { operationId, originalWorldId, worldName, guardBackupId } = target;
    const approval = { operationId, originalWorldId, worldName, guardBackupId };
    if (!pending) {
      try { sessionStorage.setItem(rollbackKey, JSON.stringify(approval)); }
      catch { setBlocked(true); return; }
      setSavedRollback(approval);
      rollingBack.current = true;
      rollback.mutate(approval);
      return;
    }
    const next = { ...pending, rollbackApproval: approval };
    try {
      const saved = read(storageKey, serverId);
      if (saved.blocked || JSON.stringify(saved.pending) !== JSON.stringify(pending)) throw new Error('pending-request-changed');
      sessionStorage.setItem(storageKey, JSON.stringify(next));
    } catch { setBlocked(true); return; }
    rollingBack.current = true;
    setPending(next);
    rollback.mutate(approval);
  };
  const receipt = verify.data?.data, verificationTarget = verify.variables;
  const proofBound = verify.isSuccess && verificationTarget && (!pending || pending.operationId === verificationTarget.operationId) &&
    receipt?.id === verificationTarget.operationId && receipt.serverId === serverId &&
    receipt.kind === 'world-replace' && receipt.state === 'succeeded' && receipt.result?.resourceId?.startsWith('worldv2-') &&
    receipt.result.resourceId !== verificationTarget.previousWorldId && (!verificationTarget.worldId || receipt.result.resourceId === verificationTarget.worldId);
  const final = useQuery({ queryKey: ['replacement-final-list', serverId, verificationTarget?.operationId, verify.submittedAt],
    queryFn: ({ signal }) => api.worldLibrary(serverId, signal), enabled: Boolean(proofBound), retry: shouldRetry, staleTime: 0, refetchOnMount: 'always' });
  const verified = proofBound && final.isSuccess && final.isFetchedAfterMount && !final.isFetching && final.data.data.serverId === serverId &&
    final.data.data.state === 'ready' && final.data.data.activeWorldId === receipt.result?.resourceId &&
    final.data.data.items.some(item => item.worldId === receipt.result?.resourceId && item.state === 'present' && item.levelName === verificationTarget.worldName) &&
    final.data.data.items.some(item => item.worldId === verificationTarget.previousWorldId && item.state === 'retired');
  const current = plan.data?.data.uploadId === uploadId ? plan.data.data : undefined;
  const begin = () => {
    if (!current?.executionAvailable || current.unavailableReason !== null || pending || blocked || verifying.current || confirmation !== current.currentWorldName ||
        !window.confirm(t('worldv2.replacement.confirm', { name: current.currentWorldName }))) return;
    const value: Pending = { version: 1, serverId, key: crypto.randomUUID(), body: {
      uploadId: current.uploadId, uploadRevision: current.uploadRevision, libraryRevision: current.libraryRevision,
      currentWorldId: current.currentWorldId, currentWorldRevision: current.currentWorldRevision, currentContentRevision: current.currentContentRevision,
      propertiesRevision: current.propertiesRevision, confirmWorldName: confirmation } };
    try {
      if (sessionStorage.getItem(storageKey) !== null) throw new Error('pending-request-exists');
      sessionStorage.setItem(storageKey, JSON.stringify(value));
    } catch { setBlocked(true); return; }
    verify.reset(); verifyPredecessor.reset(); setPending(value); send(value);
  };
  const error = plan.error ?? submit.error ?? operation.error ?? (rolledBack || discoveredRolledBack ? null : rollback.error) ?? verifyPredecessor.error ?? verify.error ?? final.error;
  return <details open={pending || savedRollback || discovered || waitingInspection || discoveryFailed || verified || verifyPredecessor.isSuccess ? true : undefined} className="page-stack">
    <summary>{t('worldv2.replacement.title')}</summary><p>{t('worldv2.replacement.help')}</p>
    {!pending ? <>
      {waitingInspection?.completion && !savedRollback && !verified ? <div className="inline-warning">
        <p>{t('worldv2.replacement.completionFound')}</p>
        <button className="button button--secondary" disabled={verify.isPending}
          onClick={() => startVerification({ operationId: waitingInspection.operationId, ...waitingInspection.completion! })}>
          {t(verify.isPending ? 'worldv2.checking' : 'worldv2.replacement.verify')}
        </button>
      </div> : null}
      {verified ? <>
        <p role="status">{t('worldv2.replacement.success')}</p>
        <button className="button button--secondary" onClick={() => {
          verify.reset(); onLifecycle?.(); onAcknowledged?.();
          for (const key of [['pending-replacement-inspection', serverId], ['world-library', serverId], ['worlds', serverId], ['servers']]) {
            void client.invalidateQueries({ queryKey: key });
          }
        }}>{t('worldv2.done')}</button>
      </> : null}
      {waitingInspection && !waitingInspection.completion && !savedRollback ? <div className="inline-warning">
        <p>{t('worldv2.replacement.inspectionFound')}</p>
        <button className="button button--secondary" disabled={inspection.isPending || rollback.isPending}
          onClick={() => inspection.mutate(waitingInspection.operationId)}>{t('worldv2.replacement.inspectFiles')}</button>
        {discoveredInspection ? <p role="status">{t(discoveredInspection.state === 'original-in-place'
          ? 'worldv2.replacement.originalInPlace' : 'worldv2.replacement.filesPreserved', { name: discoveredInspection.worldName })}{' '}
          <code>{discoveredInspection.guardBackupId}</code></p> : null}
        {discoveredInspection?.state === 'preserved-before-install' ? <button className="button button--danger"
          disabled={blocked || inspection.isPending || rollback.isPending} onClick={beginRollback}>
          {t(rollback.isPending ? 'worldv2.replacement.rollingBack' : 'worldv2.replacement.rollback')}</button> : null}
        {inspection.isError ? <p role="alert">{t('worldv2.replacement.inspectUnavailable')}</p> : null}
      </div> : null}
      {savedRollback ? discoveredRolledBack ? <>
        <p role="status">{t('worldv2.replacement.rolledBack')}</p>
        <button className="button button--secondary" onClick={() => {
          try { sessionStorage.removeItem(rollbackKey); } catch { setBlocked(true); return; }
          setSavedRollback(null); rollback.reset(); inspection.reset();
        }}>{t('worldv2.done')}</button>
      </> : <>
        <button className="button button--danger" disabled={blocked || !fresh || !bound || observed?.state !== 'interrupted' || rollback.isPending}
          onClick={beginRollback}>{t(rollback.isPending ? 'worldv2.replacement.rollingBack' : 'worldv2.replacement.resumeRollback')}</button>
        <button className="button button--secondary" disabled={operation.isFetching || rollback.isPending}
          onClick={() => void operation.refetch()}>{t('worldv2.replacement.checkRollback')}</button>
      </> : null}
      {discovered ? <div className="inline-warning">
        <p>{t('worldv2.replacement.recoveryFound')}</p>
        <button className="button button--secondary" disabled={verifyPredecessor.isPending} onClick={() => {
          if (!verifying.current) { verifying.current = true; verifyPredecessor.mutate(discovered); }
        }}>{t(verifyPredecessor.isPending ? 'worldv2.checking' : 'worldv2.replacement.verifyPredecessor')}</button>
      </div> : null}
      {discoveryFailed ? <div role="alert" className="inline-warning">
        <p>{errorMessage(recovery.error)}</p>
        <button className="button button--secondary" disabled={recovery.isFetching} onClick={() => void recovery.refetch()}>
          {t('worldv2.replacement.checkRollback')}
        </button>
      </div> : null}
      {verifyPredecessor.isSuccess && !discovered && !discoveryFailed ? <p role="status">{t('worldv2.replacement.predecessorVerified')}</p> : null}
      <button className="button button--secondary" disabled={!uploadId || blocked || recoveryRequired || savedRollback !== null || plan.isPending || rollback.isPending || verifyPredecessor.isPending} onClick={() => plan.mutate(uploadId!)}>{t('worldv2.replacement.check')}</button>
      {current ? <div role="status"><p>{t('worldv2.activationFrom', { name: current.currentWorldName })}</p>
        {!current.executionAvailable ? <p>{t('worldv2.replacement.unavailable')}</p> : <>
          <label>{t('worldv2.replacement.name')}<input value={confirmation} maxLength={128} onChange={event => setConfirmation(event.target.value)} /></label>
          <button className="button button--danger" disabled={blocked || confirmation !== current.currentWorldName || submit.isPending} onClick={begin}>{t('worldv2.replacement.submit')}</button>
        </>}
      </div> : null}
    </> : <div className="page-stack"><strong>{pending.body.confirmWorldName}</strong>
      {!pending.operationId ? <><p role="status">{t(submit.isPending ? 'worldv2.submitting' : 'worldv2.unknown')}</p>
        <button className="button button--secondary" disabled={blocked || submit.isPending} onClick={() => send(pending)}>{t('worldv2.confirmOriginal')}</button></> : <>
        <p style={{ overflowWrap: 'anywhere' }}>{t('worldv2.operationId')}: <code>{pending.operationId}</code></p>
        {!verified && !rolledBack ? <p role="status">{t(notStarted ? 'worldqueue.notStarted' :
          bound && observed?.step === 'waiting' ? 'restic.waiting' : runningStep ?? 'worldv2.replacement.awaitVerification')}</p> : null}
        {fresh && bound && ['succeeded', 'interrupted'].includes(observed!.state) && !verified && !notStarted ?
          <button className="button button--secondary" disabled={blocked || verify.isPending || rollback.isPending} onClick={() => {
            startVerification({ operationId: pending.operationId!, previousWorldId: pending.body.currentWorldId, worldName: pending.body.confirmWorldName });
          }}>{t(verify.isPending ? 'worldv2.checking' : 'worldv2.replacement.verify')}</button> : null}
        {fresh && bound && observed?.state === 'interrupted' && !notStarted && !verified ? <>
          <button className="button button--secondary" disabled={blocked || inspection.isPending || verify.isPending || rollback.isPending}
            onClick={() => inspection.mutate(observed.id)}>{t('worldv2.replacement.inspectFiles')}</button>
          {retained ? <p role="status">{t(retained.state === 'original-in-place' ? 'worldv2.replacement.originalInPlace' : 'worldv2.replacement.filesPreserved',
            { name: retained.worldName })}{' '}<code>{retained.guardBackupId}</code></p> : null}
          {rollbackTarget ? <button className="button button--danger" disabled={blocked || rollback.isPending || verify.isPending || inspection.isPending}
            onClick={beginRollback}>{t(rollback.isPending ? 'worldv2.replacement.rollingBack' :
              pending.rollbackApproval ? 'worldv2.replacement.resumeRollback' : 'worldv2.replacement.rollback')}</button> : null}
          {inspection.isError ? <p role="alert">{t('worldv2.replacement.inspectUnavailable')}</p> : null}
        </> : null}
        {fresh && !notStarted && !rolledBack && (!bound || observed?.state === 'failed') ? <p role="alert">{t('worldv2.inspect')}</p> : null}
        {rollback.isError && !rolledBack ? <button className="button button--secondary" disabled={operation.isFetching}
          onClick={() => void operation.refetch()}>{t('worldv2.replacement.checkRollback')}</button> : null}
        {rolledBack ? verifyPredecessor.isSuccess
          ? <p role="status">{t('worldv2.replacement.predecessorVerified')}</p>
          : <button className="button button--secondary" disabled={blocked || verifyPredecessor.isPending} onClick={() => {
            if (!verifying.current) {
              verifying.current = true;
              verifyPredecessor.mutate({ operationId: pending.operationId!, worldId: pending.body.currentWorldId });
            }
          }}>{t(verifyPredecessor.isPending ? 'worldv2.checking' : 'worldv2.replacement.verifyPredecessor')}</button> : null}
        {verified || notStarted || rolledBack ? <>{verified || rolledBack ? <p role="status">{t(rolledBack ? 'worldv2.replacement.rolledBack' : 'worldv2.replacement.success')}</p> : null}<button className="button button--secondary" disabled={rolledBack && !verifyPredecessor.isSuccess} onClick={() => {
          try {
            const saved = read(storageKey, serverId);
            if (saved.blocked || JSON.stringify(saved.pending) !== JSON.stringify(pending)) throw new Error('pending-request-changed');
            sessionStorage.removeItem(storageKey);
          } catch { setBlocked(true); return; }
          setPending(null); setConfirmation(''); plan.reset(); submit.reset(); verify.reset(); inspection.reset(); rollback.reset(); verifyPredecessor.reset(); onLifecycle?.();
          if (verified) onAcknowledged?.();
          for (const key of [['world-library', serverId], ['worlds', serverId], ['servers']]) void client.invalidateQueries({ queryKey: key });
        }}>{t('worldv2.done')}</button></> : null}
      </>}
    </div>}
    {blocked ? <p role="alert">{t('worldv2.activationStorage')}</p> : null}
    {verify.isSuccess && !proofBound || final.isSuccess && !final.isFetching && !verified ? <p role="alert">{t('worldv2.inspect')}</p> : null}
    {error ? <p role="alert">{errorMessage(error)}</p> : null}
  </details>;
}
