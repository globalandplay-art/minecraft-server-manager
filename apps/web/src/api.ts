import { localizeClientError } from './i18n/error-presentation';
import {
  registrationCatalogResponseSchema, registrationPreviewResponseSchema, registrationSaveResponseSchema,
  registrationRemoveResponseSchema, type RegistrationRemoveResponse,
  type RegistrationCatalogResponse, type RegistrationPreviewResponse, type RegistrationSaveResponse, type RegistrationDraft,
  tailscaleStatusResponseSchema, type TailscaleStatusResponse,
  tailscaleControlResponseSchema, type TailscaleControlResponse,
  accessOperationResponseSchema, type AccessOperationResponse, type AccessMutationRequest,
  authStatusResponseSchema, authSessionResponseSchema, authLogoutResponseSchema, authWsTicketResponseSchema,
  type AuthStatusResponse, type AuthSessionResponse, type AuthLogoutResponse, type AuthWsTicketResponse,
  type AuthCredentialsRequest,
  performanceResponseSchema, type PerformanceResponse,
  crashAnalysisResponseSchema, type CrashAnalysisResponse,
  propertiesResponseSchema, propertiesWriteResponseSchema,
  type PropertiesResponse, type PropertiesWriteRequest, type PropertiesWriteResponse,
  playersResponseSchema, type PlayersResponse,
  whitelistResponseSchema, type WhitelistResponse, type WhitelistMemberRequest,
  whitelistMutationResponseSchema, type WhitelistMutationResponse, whitelistCandidatesResponseSchema, type WhitelistCandidatesResponse,
  backupScheduleResponseSchema, type BackupScheduleResponse, type BackupScheduleUpdate,
  backupRetentionResponseSchema, type BackupRetentionResponse, type BackupRetentionUpdate,
  resticStatusResponseSchema, resticSnapshotsResponseSchema, resticQueueResponseSchema,
  resticExportResponseSchema, type ResticExportResponse, resticExportQuarantineResponseSchema, type ResticExportQuarantineResponse,
  worldOperationQueueResponseSchema, type WorldOperationQueueResponse,
  resticMaintenanceResponseSchema, type ResticMaintenanceRequest, type ResticMaintenanceResponse,
  type ResticStatusResponse, type ResticSnapshotsResponse, type ResticBackupRequest, type ResticConnectRequest, type ResticDisconnectRequest, type ResticQueueResponse,
  worldImportUploadResponseSchema,
  type WorldImportUploadResponse,
  worldImportUploadsResponseSchema, worldImportDiscardResponseSchema,
  type WorldImportUploadsResponse, type WorldImportDiscardResponse, type WorldImportDiscardRequest,
  worldImportPlanResponseSchema, worldImportRecoveryPlanResponseSchema,
  type WorldImportPlanResponse, type WorldImportRecoveryPlanResponse, type WorldImportRequest, type WorldImportRecoveryRequest,
  worldLibraryResponseSchema, worldLibraryImportPlanResponseSchema, worldActivationPlanResponseSchema,
  type WorldActivationPlanResponse, type WorldActivationApproval,
  worldReplacementPlanResponseSchema, type WorldReplacementPlanResponse, type WorldReplacementApproval,
  worldReplacementInspectionResponseSchema, type WorldReplacementInspectionResponse,
  type WorldReplacementRollbackRequest,
  pendingReplacementInspectionResponseSchema, type PendingReplacementInspectionResponse,
  pendingRollbackPredecessorResponseSchema, type PendingRollbackPredecessorResponse,
  type WorldLibraryResponse, type WorldLibraryImportPlanResponse, type WorldLibraryImportRequest,
  healthResponseSchema,
  overviewResponseSchema,
  lifecycleActionResponseSchema,
  operationResponseSchema,
  logsResponseSchema,
  commandResponseSchema,
  worldsResponseSchema,
  worldCreatePlanResponseSchema,
  type WorldCreatePlanRequest,
  type WorldCreatePlanResponse,
  type WorldCreateRequest,
  worldGenerationTargetResponseSchema, worldGenerationFinalizeResponseSchema, worldStoppedRevisionResponseSchema, type WorldStoppedRevisionResponse,
  type WorldGenerationTarget, type WorldGenerationTargetResponse, type WorldGenerationFinalizeResponse,
  firstManagedWorldSettlementResponseSchema, type FirstManagedWorldSettlementResponse,
  type WorldArchiveRequest, type WorldArchivesResponse, worldArchivesResponseSchema,
  backupsResponseSchema,
  backupExportResponseSchema,
  type BackupExportResponse,
  type BackupCreateRequest,
  type WorldsResponse,
  type BackupsResponse,
  serverResponseSchema,
  serversResponseSchema,
  type HealthResponse,
  type OverviewResponse,
  type LifecycleActionResponse,
  type OperationResponse,
  type LogsResponse,
  type CommandResponse,
  type ServerResponse,
  type ServersResponse,
  restorePlanResponseSchema,
  restoreHistoryResponseSchema,
  type RestorePlanResponse,
  type RestoreHistoryResponse,
  type RestoreRequest,
  type RollbackRequest,
  addonsResponseSchema,
  addonTrashResponseSchema,
  addonUploadResponseSchema,
  type AddonsResponse,
  type AddonTrashResponse,
  type AddonUploadResponse,
  type AddonInstallRequest,
  type AddonLifecycleRequest,
} from '@mcsm/contracts';
import { FormatRegistry } from '@sinclair/typebox';
import { Value } from '@sinclair/typebox/value';
import { authenticatedFetch, authState } from './authState';

if (!FormatRegistry.Has('uuid')) {
  FormatRegistry.Set('uuid', (value) => /^[0-9a-f]{8}-[0-9a-f]{4}-[1-8][0-9a-f]{3}-[89ab][0-9a-f]{3}-[0-9a-f]{12}$/iu.test(value));
}

export type ApiFailureKind = 'network' | 'http' | 'schema';

export class ApiClientError extends Error {
  constructor(
    message: string,
    readonly kind: ApiFailureKind,
    readonly status?: number,
    readonly code?: string,
    readonly requestId?: string,
  ) {
    super(message);
    this.name = 'ApiClientError';
  }
}

function readError(value: unknown) {
  if (!value || typeof value !== 'object') return {};
  const payload = value as {
    error?: { code?: unknown; message?: unknown };
    meta?: { requestId?: unknown };
  };
  return {
    code: typeof payload.error?.code === 'string' ? payload.error.code : undefined,
    message: typeof payload.error?.message === 'string' ? payload.error.message : undefined,
    requestId:
      typeof payload.meta?.requestId === 'string' ? payload.meta.requestId : undefined,
  };
}

async function getJson<T>(path: string, schema: unknown, signal?: AbortSignal): Promise<T> {
  return requestJson<T>(path, schema, { signal });
}

interface RequestOptions {
  endSession?: boolean;
  signal?: AbortSignal | undefined;
  method?: 'GET' | 'POST' | 'PATCH' | 'DELETE' | undefined;
  body?: unknown | undefined;
  headers?: Record<string, string> | undefined;
  expectedStatus?: number | undefined;
  timeoutMs?: number | undefined;
}

async function requestJson<T>(path: string, schema: unknown, options: RequestOptions = {}): Promise<T> {
  let authGeneration = authState.snapshot().generation;
  const timeout = new AbortController();
  const timeoutId = window.setTimeout(() => timeout.abort(), options.timeoutMs ?? 5_000);
  const combinedSignal = options.signal
    ? AbortSignal.any([options.signal, timeout.signal])
    : timeout.signal;

  try {
    let response: Response;
    try {
      const requestInit: RequestInit = {
        method: options.method ?? 'GET',
        headers: {
          Accept: 'application/json',
          ...(options.body === undefined ? {} : { 'Content-Type': 'application/json' }),
          ...options.headers,
        },
        signal: combinedSignal,
      };
      if (options.body !== undefined) requestInit.body = JSON.stringify(options.body);
      if (options.endSession) {
        // Clear views/streams now, retaining only the captured CSRF for this bounded logout.
        requestInit.headers = { ...requestInit.headers, ...authState.headers('POST') };
        requestInit.credentials = 'same-origin';
        authGeneration = authState.checking();
        response = await fetch(`/api/v1${path}`, requestInit);
        authState.assert(authGeneration);
      } else response = await authenticatedFetch(`/api/v1${path}`, requestInit);
    } catch (error) {
      if (options.signal?.aborted) throw error;
      throw new ApiClientError(
        error instanceof DOMException && error.name === 'AbortError'
          ? '请求超时，管理器 API 暂时没有响应。'
          : '无法连接管理器 API。',
        'network',
      );
    }

    let payload: unknown;
    try {
      payload = await response.json();
    } catch {
      throw new ApiClientError('后端返回了无法读取的响应。', 'schema', response.status);
    }

    if (!response.ok) {
      const apiError = readError(payload);
      throw new ApiClientError(
        apiError.message ?? `请求失败（HTTP ${response.status}）。`,
        'http',
        response.status,
        apiError.code,
        apiError.requestId,
      );
    }

    authState.assert(authGeneration);
    if (options.expectedStatus !== undefined && response.status !== options.expectedStatus) {
      throw new ApiClientError(
        `后端返回了意外的状态码（HTTP ${response.status}）。`,
        'schema',
        response.status,
        'UNEXPECTED_STATUS',
        readError(payload).requestId,
      );
    }

    if (!Value.Check(schema as Parameters<typeof Value.Check>[0], payload)) {
      const requestId = readError(payload).requestId;
      throw new ApiClientError(
        '后端响应格式异常。',
        'schema',
        response.status,
        'SCHEMA_INVALID',
        requestId,
      );
    }

    return payload as T;
  } finally {
    window.clearTimeout(timeoutId);
  }
}

export const api = {
  registrationCatalog: (signal?: AbortSignal) => requestJson<RegistrationCatalogResponse>('/server-registrations', registrationCatalogResponseSchema, { signal }),
  registrationRemove: (id: string) => requestJson<RegistrationRemoveResponse>(`/server-registrations/${encodeURIComponent(id)}`, registrationRemoveResponseSchema,
    { method: 'DELETE', body: { confirm: true }, headers: { 'X-Manager-Intent': 'local-ui' }, timeoutMs: 30_000 }),
  registrationPreview: (body: RegistrationDraft) => requestJson<RegistrationPreviewResponse>('/server-registrations/preflight', registrationPreviewResponseSchema,
    { method: 'POST', body, headers: { 'X-Manager-Intent': 'local-ui' }, timeoutMs: 30_000 }),
  registrationSave: (token: string) => requestJson<RegistrationSaveResponse>('/server-registrations', registrationSaveResponseSchema,
    { method: 'POST', body: { token, confirm: true }, headers: { 'X-Manager-Intent': 'local-ui' }, expectedStatus: 201, timeoutMs: 30_000 }),
  tailscaleStatus: (signal?: AbortSignal) => requestJson<TailscaleStatusResponse>('/access/tailscale', tailscaleStatusResponseSchema, { signal }),
  tailscalePreflight: () => requestJson<TailscaleStatusResponse>('/access/tailscale/preflight', tailscaleStatusResponseSchema, { method: 'POST', body: {}, headers: { 'X-Manager-Intent': 'local-ui' }, timeoutMs: 120_000 }),
  tailscaleControl: (signal?: AbortSignal) => requestJson<TailscaleControlResponse>('/access/tailscale/control', tailscaleControlResponseSchema, { signal }),
  tailscaleMutate: (action: 'enable' | 'disable', body: AccessMutationRequest, key: string) => requestJson<AccessOperationResponse>(`/access/tailscale/${action}`, accessOperationResponseSchema,
    { method: 'POST', body, headers: { 'Idempotency-Key': key, 'X-Manager-Intent': 'local-ui' }, timeoutMs: 120_000 }),
  accessOperation: (id: string) => requestJson<AccessOperationResponse>(`/access/operations/${encodeURIComponent(id)}`, accessOperationResponseSchema),
  accessRecover: (id: string, body: AccessMutationRequest) => requestJson<AccessOperationResponse>(`/access/operations/${encodeURIComponent(id)}/recover`, accessOperationResponseSchema,
    { method: 'POST', body, headers: { 'X-Manager-Intent': 'local-ui' }, timeoutMs: 120_000 }),
  authStatus: () => getJson<AuthStatusResponse>('/auth/status', authStatusResponseSchema),
  authSession: () => getJson<AuthSessionResponse>('/auth/session', authSessionResponseSchema),
  authLogin: (body: AuthCredentialsRequest) => requestJson<AuthSessionResponse>('/auth/login', authSessionResponseSchema,
    { method: 'POST', body, headers: { 'X-Manager-Intent': 'local-ui' }, timeoutMs: 30_000 }),
  authReauthenticate: (body: AuthCredentialsRequest) => requestJson<AuthSessionResponse>('/auth/reauth', authSessionResponseSchema,
    { method: 'POST', body, headers: { 'X-Manager-Intent': 'local-ui' }, timeoutMs: 30_000 }),
  authLogout: () => requestJson<AuthLogoutResponse>('/auth/logout', authLogoutResponseSchema,
    { method: 'POST', body: {}, headers: { 'X-Manager-Intent': 'local-ui' }, timeoutMs: 30_000, endSession: true }),
  authWsTicket: (serverId: string, signal?: AbortSignal) => requestJson<AuthWsTicketResponse>('/auth/ws-ticket', authWsTicketResponseSchema,
    { method: 'POST', body: { serverId }, headers: { 'X-Manager-Intent': 'local-ui' }, signal, timeoutMs: 30_000 }),
  performance: (serverId: string, signal?: AbortSignal) =>
    getJson<PerformanceResponse>(`/servers/${encodeURIComponent(serverId)}/performance`, performanceResponseSchema, signal),
  crashAnalysis: (serverId: string, signal?: AbortSignal) =>
    getJson<CrashAnalysisResponse>(`/servers/${encodeURIComponent(serverId)}/crash-analysis`, crashAnalysisResponseSchema, signal),
  properties: (serverId: string, signal?: AbortSignal) =>
    getJson<PropertiesResponse>(`/servers/${encodeURIComponent(serverId)}/properties`, propertiesResponseSchema, signal),
  saveProperties: (serverId: string, body: PropertiesWriteRequest, revision: string, key: string) =>
    requestJson<PropertiesWriteResponse>(`/servers/${encodeURIComponent(serverId)}/properties`, propertiesWriteResponseSchema,
      { method: 'PATCH', body, headers: { 'X-Manager-Intent': 'local-ui', 'If-Match': `"${revision}"`, 'Idempotency-Key': key }, expectedStatus: 202 }),
  players: (serverId: string, signal?: AbortSignal) =>
    getJson<PlayersResponse>(`/servers/${encodeURIComponent(serverId)}/players`, playersResponseSchema, signal),
  whitelist: (serverId: string, signal?: AbortSignal) =>
    getJson<WhitelistResponse>(`/servers/${encodeURIComponent(serverId)}/whitelist`, whitelistResponseSchema, signal),
  whitelistCandidates: (serverId: string, signal?: AbortSignal) =>
    getJson<WhitelistCandidatesResponse>(`/servers/${encodeURIComponent(serverId)}/whitelist/candidates`, whitelistCandidatesResponseSchema, signal),
  mutateWhitelistMember: (serverId: string, body: WhitelistMemberRequest, key: string) =>
    requestJson<WhitelistMutationResponse>(`/servers/${encodeURIComponent(serverId)}/whitelist/members`, whitelistMutationResponseSchema,
      { method: 'POST', body, headers: { 'X-Manager-Intent': 'local-ui', 'Idempotency-Key': key }, expectedStatus: 200, timeoutMs: 30_000 }),
  changeWhitelistMember: (serverId: string, body: WhitelistMemberRequest, key: string) =>
    requestJson<LifecycleActionResponse>(`/servers/${encodeURIComponent(serverId)}/whitelist/members`, lifecycleActionResponseSchema,
      { method: 'POST', body, headers: { 'X-Manager-Intent': 'local-ui', 'Idempotency-Key': key }, expectedStatus: 202 }),
  recoverWhitelist: (serverId: string, operationId: string) =>
    requestJson<LifecycleActionResponse>(`/servers/${encodeURIComponent(serverId)}/whitelist/recover`, lifecycleActionResponseSchema,
      { method: 'POST', body: { operationId, confirm: true }, headers: { 'X-Manager-Intent': 'local-ui' }, expectedStatus: 200 }),
  worldLibrary: (serverId: string, signal?: AbortSignal) =>
    getJson<WorldLibraryResponse>(`/servers/${encodeURIComponent(serverId)}/world-library`, worldLibraryResponseSchema, signal),
  worldActivationPlan: (serverId: string, worldId: string, signal?: AbortSignal) =>
    requestJson<WorldActivationPlanResponse>(`/servers/${encodeURIComponent(serverId)}/world-library/activation-plan`, worldActivationPlanResponseSchema,
      { method: 'POST', body: { worldId }, signal, headers: { 'X-Manager-Intent': 'local-ui' }, expectedStatus: 200, timeoutMs: 120_000 }),
  activateWorld: (serverId: string, body: WorldActivationApproval, key: string) =>
    requestJson<LifecycleActionResponse>(`/servers/${encodeURIComponent(serverId)}/world-library/activate`, lifecycleActionResponseSchema,
      { method: 'POST', body, headers: { 'X-Manager-Intent': 'local-ui', 'Idempotency-Key': key }, expectedStatus: 202, timeoutMs: 120_000 }),
  worldReplacementPlan: (serverId: string, uploadId: string, signal?: AbortSignal) =>
    requestJson<WorldReplacementPlanResponse>(`/servers/${encodeURIComponent(serverId)}/world-library/replacement-plan`, worldReplacementPlanResponseSchema,
      { method: 'POST', body: { uploadId }, signal, headers: { 'X-Manager-Intent': 'local-ui' }, expectedStatus: 200, timeoutMs: 120_000 }),
  replaceWorld: (serverId: string, body: WorldReplacementApproval, key: string) =>
    requestJson<LifecycleActionResponse>(`/servers/${encodeURIComponent(serverId)}/world-library/replace`, lifecycleActionResponseSchema,
      { method: 'POST', body, headers: { 'X-Manager-Intent': 'local-ui', 'Idempotency-Key': key }, expectedStatus: 202, timeoutMs: 120_000 }),
  inspectWorldReplacement: (serverId: string, operationId: string) =>
    requestJson<WorldReplacementInspectionResponse>(`/servers/${encodeURIComponent(serverId)}/world-library/replacement-inspection`,
      worldReplacementInspectionResponseSchema, { method: 'POST', body: { operationId }, headers: { 'X-Manager-Intent': 'local-ui' }, timeoutMs: 120_000 }),
  rollbackWorldReplacement: (serverId: string, body: WorldReplacementRollbackRequest) =>
    requestJson<OperationResponse>(`/servers/${encodeURIComponent(serverId)}/world-library/replacement-rollback`, operationResponseSchema,
      { method: 'POST', body, headers: { 'X-Manager-Intent': 'local-ui' }, expectedStatus: 200, timeoutMs: 120_000 }),
  verifyWorldReplacement: (serverId: string, operationId: string, intent: 'confirm-current-state' | 'confirm-rollback-predecessor' = 'confirm-current-state') =>
    requestJson<OperationResponse>(`/servers/${encodeURIComponent(serverId)}/world-library/replacement-verification`, operationResponseSchema,
      { method: 'POST', body: { operationId, intent }, headers: { 'X-Manager-Intent': 'local-ui' }, expectedStatus: 200, timeoutMs: 120_000 }),
  pendingRollbackPredecessor: (serverId: string, signal?: AbortSignal) =>
    requestJson<PendingRollbackPredecessorResponse>(`/servers/${encodeURIComponent(serverId)}/world-library/pending-rollback-predecessor`,
      pendingRollbackPredecessorResponseSchema, { signal }),
  pendingReplacementInspection: (serverId: string, signal?: AbortSignal) =>
    getJson<PendingReplacementInspectionResponse>(`/servers/${encodeURIComponent(serverId)}/world-library/pending-replacement-inspection`,
      pendingReplacementInspectionResponseSchema, signal),
  worldLibraryImportPlan: (serverId: string, body: { uploadId: string; name: string }, signal?: AbortSignal) =>
    requestJson<WorldLibraryImportPlanResponse>(`/servers/${encodeURIComponent(serverId)}/world-library/import-plan`, worldLibraryImportPlanResponseSchema,
      { method: 'POST', body, signal, headers: { 'X-Manager-Intent': 'local-ui' }, expectedStatus: 200, timeoutMs: 120_000 }),
  importIndependentWorld: (serverId: string, body: WorldLibraryImportRequest, key: string) =>
    requestJson<LifecycleActionResponse>(`/servers/${encodeURIComponent(serverId)}/world-library/import`, lifecycleActionResponseSchema,
      { method: 'POST', body, headers: { 'X-Manager-Intent': 'local-ui', 'Idempotency-Key': key }, expectedStatus: 202, timeoutMs: 120_000 }),
  worldImportPlan: (serverId: string, body: { uploadId: string; name: string }) =>
    requestJson<WorldImportPlanResponse>(`/servers/${encodeURIComponent(serverId)}/worlds/import-plan`, worldImportPlanResponseSchema,
      { method: 'POST', body, headers: { 'X-Manager-Intent': 'local-ui' }, expectedStatus: 200, timeoutMs: 120_000 }),
  importWorld: (serverId: string, body: WorldImportRequest, key: string) =>
    requestJson<LifecycleActionResponse>(`/servers/${encodeURIComponent(serverId)}/worlds/import`, lifecycleActionResponseSchema,
      { method: 'POST', body, headers: { 'X-Manager-Intent': 'local-ui', 'Idempotency-Key': key }, expectedStatus: 202, timeoutMs: 120_000 }),
  worldImportRecoveryPlan: (serverId: string, body: { operationId: string }) =>
    requestJson<WorldImportRecoveryPlanResponse>(`/servers/${encodeURIComponent(serverId)}/worlds/import-recovery-plan`, worldImportRecoveryPlanResponseSchema,
      { method: 'POST', body, headers: { 'X-Manager-Intent': 'local-ui' }, expectedStatus: 200, timeoutMs: 120_000 }),
  recoverWorldImport: (serverId: string, body: WorldImportRecoveryRequest, key: string) =>
    requestJson<LifecycleActionResponse>(`/servers/${encodeURIComponent(serverId)}/worlds/import-recovery`, lifecycleActionResponseSchema,
      { method: 'POST', body, headers: { 'X-Manager-Intent': 'local-ui', 'Idempotency-Key': key }, expectedStatus: 202, timeoutMs: 120_000 }),
  worldImportUploads: (serverId: string, signal?: AbortSignal) =>
    getJson<WorldImportUploadsResponse>(`/servers/${encodeURIComponent(serverId)}/worlds/import-uploads`, worldImportUploadsResponseSchema, signal),
  discardWorldImportUpload: (serverId: string, uploadId: string, body: WorldImportDiscardRequest) =>
    requestJson<WorldImportDiscardResponse>(`/servers/${encodeURIComponent(serverId)}/worlds/import-uploads/${encodeURIComponent(uploadId)}/discard`, worldImportDiscardResponseSchema,
      { method: 'POST', body, headers: { 'X-Manager-Intent': 'local-ui' }, expectedStatus: 200, timeoutMs: 120_000 }),
  uploadWorldZip: async (serverId: string, file: File, signal?: AbortSignal): Promise<WorldImportUploadResponse> => {
    const generation = authState.snapshot().generation;
    const timeout = new AbortController();
    const timer = window.setTimeout(() => timeout.abort(), 120_000);
    try {
      let response: Response;
      try {
        response = await authenticatedFetch(`/api/v1/servers/${encodeURIComponent(serverId)}/worlds/import-uploads`, {
          method: 'POST', body: file, signal: signal ? AbortSignal.any([signal, timeout.signal]) : timeout.signal,
          headers: { Accept: 'application/json', 'Content-Type': 'application/zip',
            'X-Manager-Intent': 'local-ui', 'X-Upload-Filename': encodeURIComponent(file.name) },
        });
      } catch { throw new ApiClientError('上传未确认完成，请勿自动重复上传；已接收的文件可能保留在暂存区。', 'network'); }
      let payload: unknown;
      try { payload = await response.json(); } catch { throw new ApiClientError('上传响应格式异常。', 'schema', response.status); }
      if (!response.ok) {
        const error = readError(payload);
        throw new ApiClientError(error.message ?? '世界上传被拒绝。', 'http', response.status, error.code, error.requestId);
      }
      if (response.status !== 201 || !Value.Check(worldImportUploadResponseSchema, payload)) {
        throw new ApiClientError('上传校验结果格式异常。', 'schema', response.status);
      }
      authState.assert(generation);
      return payload;
    } finally { window.clearTimeout(timer); }
  },
  stageLegacyBackup: (serverId: string, backupId: string) =>
    requestJson<WorldImportUploadResponse>(`/servers/${encodeURIComponent(serverId)}/backups/${encodeURIComponent(backupId)}/stage-world`,
      worldImportUploadResponseSchema, { method: 'POST', body: {}, headers: { 'X-Manager-Intent': 'local-ui' }, timeoutMs: 120_000 }),
  restorePlan: (serverId: string, backupId: string, signal?: AbortSignal) =>
    getJson<RestorePlanResponse>(`/servers/${encodeURIComponent(serverId)}/backups/${encodeURIComponent(backupId)}/restore`, restorePlanResponseSchema, signal),
  rollbackPlan: (serverId: string, operationId: string, signal?: AbortSignal) =>
    getJson<RestorePlanResponse>(`/servers/${encodeURIComponent(serverId)}/operations/${encodeURIComponent(operationId)}/rollback`, restorePlanResponseSchema, signal),
  restoreHistory: (serverId: string, signal?: AbortSignal) =>
    getJson<RestoreHistoryResponse>(`/servers/${encodeURIComponent(serverId)}/restores`, restoreHistoryResponseSchema, signal),
  restore: (serverId: string, backupId: string, body: RestoreRequest, key: string) =>
    requestJson<LifecycleActionResponse>(`/servers/${encodeURIComponent(serverId)}/backups/${encodeURIComponent(backupId)}/restore`, lifecycleActionResponseSchema,
      { method: 'POST', body, headers: { 'X-Manager-Intent': 'local-ui', 'Idempotency-Key': key }, expectedStatus: 202 }),
  rollback: (serverId: string, operationId: string, body: RollbackRequest, key: string) =>
    requestJson<LifecycleActionResponse>(`/servers/${encodeURIComponent(serverId)}/operations/${encodeURIComponent(operationId)}/rollback`, lifecycleActionResponseSchema,
      { method: 'POST', body, headers: { 'X-Manager-Intent': 'local-ui', 'Idempotency-Key': key }, expectedStatus: 202 }),
  health: (signal?: AbortSignal) =>
    getJson<HealthResponse>('/health', healthResponseSchema, signal),
  servers: (signal?: AbortSignal) =>
    getJson<ServersResponse>('/servers', serversResponseSchema, signal),
  server: (serverId: string, signal?: AbortSignal) =>
    getJson<ServerResponse>(`/servers/${encodeURIComponent(serverId)}`, serverResponseSchema, signal),
  overview: (serverId: string, signal?: AbortSignal) =>
    getJson<OverviewResponse>(
      `/servers/${encodeURIComponent(serverId)}/overview`,
      overviewResponseSchema,
      signal,
    ),
  lifecycle: (
    serverId: string,
    action: 'start' | 'stop' | 'restart',
    idempotencyKey: string,
    signal?: AbortSignal,
  ) => requestJson<LifecycleActionResponse>(
    `/servers/${encodeURIComponent(serverId)}/actions/${action}`,
    lifecycleActionResponseSchema,
    {
      method: 'POST',
      body: {},
      headers: {
        'X-Manager-Intent': 'local-ui',
        'Idempotency-Key': idempotencyKey,
      },
      expectedStatus: 202,
      signal,
    },
  ),
  operation: (operationId: string, signal?: AbortSignal) =>
    getJson<OperationResponse>(`/operations/${encodeURIComponent(operationId)}`, operationResponseSchema, signal),
  logs: (serverId: string, after?: string, signal?: AbortSignal) => {
    const query = new URLSearchParams({ limit: '200' });
    if (after) query.set('after', after);
    return getJson<LogsResponse>(`/servers/${encodeURIComponent(serverId)}/logs?${query}`, logsResponseSchema, signal);
  },
  command: (serverId: string, command: string, signal?: AbortSignal) =>
    requestJson<CommandResponse>(
      `/servers/${encodeURIComponent(serverId)}/commands`,
      commandResponseSchema,
      {
        method: 'POST',
        body: { command },
        headers: { 'X-Manager-Intent': 'local-ui' },
        expectedStatus: 200,
        signal,
      },
    ).then((response) => {
      const { status, transport, output } = response.data;
      const isRconResult = status === 'executed' && transport === 'rcon';
      const isStdinSubmission = status === 'submitted' && transport === 'stdin' && output === null;
      if (!isRconResult && !isStdinSubmission) {
        throw new ApiClientError(
          '后端返回了不一致的命令执行状态。',
          'schema',
          200,
          'SCHEMA_INVALID',
          response.meta.requestId,
        );
      }
      return response;
    }),
  worlds: (serverId: string, signal?: AbortSignal) =>
    getJson<WorldsResponse>(`/servers/${encodeURIComponent(serverId)}/worlds`, worldsResponseSchema, signal),
  worldArchives: (serverId: string, signal?: AbortSignal) =>
    getJson<WorldArchivesResponse>(`/servers/${encodeURIComponent(serverId)}/worlds/archives`, worldArchivesResponseSchema, signal),
  archiveWorld: (serverId: string, body: WorldArchiveRequest, key: string) =>
    requestJson<LifecycleActionResponse>(`/servers/${encodeURIComponent(serverId)}/worlds/archive`, lifecycleActionResponseSchema, {
      method:'POST',body,headers:{ 'X-Manager-Intent':'local-ui','Idempotency-Key':key },expectedStatus:202,
    }),
  worldCreatePlan: (serverId: string, body: WorldCreatePlanRequest) =>
    requestJson<WorldCreatePlanResponse>(`/servers/${encodeURIComponent(serverId)}/worlds/create-plan`, worldCreatePlanResponseSchema, {
      method: 'POST', body, headers: { 'X-Manager-Intent': 'local-ui' }, expectedStatus: 200,
    }),
  createWorld: (serverId: string, body: WorldCreateRequest, key: string) =>
    requestJson<LifecycleActionResponse>(`/servers/${encodeURIComponent(serverId)}/worlds`, lifecycleActionResponseSchema, {
      method: 'POST', body, headers: { 'X-Manager-Intent': 'local-ui', 'Idempotency-Key': key }, expectedStatus: 202,
    }),
  worldGenerationTarget: (serverId: string, signal?: AbortSignal) =>
    requestJson<WorldGenerationTargetResponse>(`/servers/${encodeURIComponent(serverId)}/worlds/generation-target`, worldGenerationTargetResponseSchema, {
      method: 'POST', body: {}, headers: { 'X-Manager-Intent': 'local-ui' }, expectedStatus: 200, signal,
    }),
  generateWorld: (serverId: string, body: WorldGenerationTarget, key: string) =>
    requestJson<LifecycleActionResponse>(`/servers/${encodeURIComponent(serverId)}/worlds/generate`, lifecycleActionResponseSchema, {
      method: 'POST', body, headers: { 'X-Manager-Intent': 'local-ui', 'Idempotency-Key': key }, expectedStatus: 202,
    }),
  // Confirmation is inspection-only; it neither unlocks recovery nor starts Minecraft.
  finalizeWorldGeneration: (serverId: string, executionOperationId: string) =>
    requestJson<WorldGenerationFinalizeResponse>(`/servers/${encodeURIComponent(serverId)}/worlds/generation-finalize`, worldGenerationFinalizeResponseSchema, {
      method: 'POST', body: { executionOperationId }, headers: { 'X-Manager-Intent': 'local-ui' }, expectedStatus: 200,
    }),
  inspectStoppedWorldRevision: (serverId: string, confirmStopOperationId?: string) =>
    requestJson<WorldStoppedRevisionResponse>(`/servers/${encodeURIComponent(serverId)}/worlds/stopped-revision-inspection`, worldStoppedRevisionResponseSchema, {
      method: 'POST', body: confirmStopOperationId === undefined ? {} : { confirmStopOperationId },
      headers: { 'X-Manager-Intent': 'local-ui' }, expectedStatus: 200, timeoutMs: 120_000,
    }),
  startFirstManagedWorld: (serverId: string, executionOperationId: string, key: string) =>
    requestJson<LifecycleActionResponse>(`/servers/${encodeURIComponent(serverId)}/worlds/first-managed-start`, lifecycleActionResponseSchema, {
      method: 'POST', body: { executionOperationId, confirm: true },
      headers: { 'X-Manager-Intent': 'local-ui', 'Idempotency-Key': key }, expectedStatus: 202, timeoutMs: 120_000,
    }),
  stopFirstManagedWorld: (serverId: string, startOperationId: string, key: string) =>
    requestJson<LifecycleActionResponse>(`/servers/${encodeURIComponent(serverId)}/worlds/first-managed-stop`, lifecycleActionResponseSchema, {
      method: 'POST', body: { startOperationId, confirm: true },
      headers: { 'X-Manager-Intent': 'local-ui', 'Idempotency-Key': key }, expectedStatus: 202, timeoutMs: 120_000,
    }),
  settleFirstManagedWorld: (serverId: string, stopOperationId: string) =>
    requestJson<FirstManagedWorldSettlementResponse>(`/servers/${encodeURIComponent(serverId)}/worlds/first-managed-settlement`, firstManagedWorldSettlementResponseSchema, {
      method: 'POST', body: { stopOperationId, confirm: true },
      headers: { 'X-Manager-Intent': 'local-ui' }, expectedStatus: 200, timeoutMs: 120_000,
    }),
  backupRetention: (serverId: string, signal?: AbortSignal) =>
    getJson<BackupRetentionResponse>(`/servers/${encodeURIComponent(serverId)}/backup-retention`, backupRetentionResponseSchema, signal),
  saveBackupRetention: (serverId: string, body: BackupRetentionUpdate) =>
    requestJson<BackupRetentionResponse>(`/servers/${encodeURIComponent(serverId)}/backup-retention`, backupRetentionResponseSchema, {
      method: 'POST', body, headers: { 'X-Manager-Intent': 'local-ui' }, expectedStatus: 200,
    }),
  runBackupRetention: (serverId: string, revision: string) =>
    requestJson<BackupRetentionResponse>(`/servers/${encodeURIComponent(serverId)}/backup-retention/run`, backupRetentionResponseSchema, {
      method: 'POST', body: { revision, intent: 'apply-backup-retention' }, headers: { 'X-Manager-Intent': 'local-ui' }, expectedStatus: 200, timeoutMs: 300_000,
    }),
  backupSchedule: (serverId: string, signal?: AbortSignal) =>
    getJson<BackupScheduleResponse>(`/servers/${encodeURIComponent(serverId)}/backup-schedule`, backupScheduleResponseSchema, signal),
  saveBackupSchedule: (serverId: string, body: BackupScheduleUpdate) =>
    requestJson<BackupScheduleResponse>(`/servers/${encodeURIComponent(serverId)}/backup-schedule`, backupScheduleResponseSchema, {
      method: 'POST', body, headers: { 'X-Manager-Intent': 'local-ui' }, expectedStatus: 200,
    }),
  backups: (serverId: string, signal?: AbortSignal) =>
    getJson<BackupsResponse>(`/servers/${encodeURIComponent(serverId)}/backups`, backupsResponseSchema, signal),
  reviewBackupRetention: (serverId: string, revision: string) =>
    requestJson<BackupScheduleResponse>(`/servers/${encodeURIComponent(serverId)}/backup-schedule/retention-review`, backupScheduleResponseSchema,
      { method: 'POST', body: { revision, confirm: true }, headers: { 'X-Manager-Intent': 'local-ui' }, timeoutMs: 30 * 60_000 }),
  resticStatus: (signal?: AbortSignal) =>
    requestJson<ResticStatusResponse>('/restic', resticStatusResponseSchema, { signal }),
  resticMaintenance: (signal?: AbortSignal) =>
    requestJson<ResticMaintenanceResponse>('/restic/maintenance', resticMaintenanceResponseSchema, { signal }),
  startResticMaintenance: (body: ResticMaintenanceRequest) =>
    requestJson<ResticMaintenanceResponse>('/restic/maintenance', resticMaintenanceResponseSchema,
      { method: 'POST', body, headers: { 'X-Manager-Intent': 'local-ui' }, expectedStatus: 202 }),
  connectRestic: (body: ResticConnectRequest) =>
    requestJson<ResticStatusResponse>('/restic', resticStatusResponseSchema,
      { method: 'POST', body, headers: { 'X-Manager-Intent': 'local-ui' }, timeoutMs: 60_000 }),
  disconnectRestic: (body: ResticDisconnectRequest) =>
    requestJson<ResticStatusResponse>('/restic/disconnect', resticStatusResponseSchema,
      { method: 'POST', body, headers: { 'X-Manager-Intent': 'local-ui' } }),
  resticSnapshots: (serverId: string, worldId: string, signal?: AbortSignal) =>
    requestJson<ResticSnapshotsResponse>(`/servers/${encodeURIComponent(serverId)}/restic/snapshots?worldId=${encodeURIComponent(worldId)}`,
      resticSnapshotsResponseSchema, { signal }),
  createResticBackup: (serverId: string, worldId: string, key: string, expectedRepository?: ResticBackupRequest['expectedRepository']) =>
    requestJson<LifecycleActionResponse>(`/servers/${encodeURIComponent(serverId)}/restic/snapshots`, lifecycleActionResponseSchema,
      { method: 'POST', body: { worldId, ...(expectedRepository ? { expectedRepository } : {}) },
        headers: { 'X-Manager-Intent': 'local-ui', 'Idempotency-Key': key }, expectedStatus: 202 }),
  resticQueue: (serverId: string, signal?: AbortSignal) =>
    requestJson<ResticQueueResponse>(`/servers/${encodeURIComponent(serverId)}/restic/queue`, resticQueueResponseSchema, { signal }),
  cancelResticBackup: (serverId: string, operationId: string) =>
    requestJson<OperationResponse>(`/servers/${encodeURIComponent(serverId)}/restic/queue/${encodeURIComponent(operationId)}/cancel`,
      operationResponseSchema, { method: 'POST', body: {}, headers: { 'X-Manager-Intent': 'local-ui' } }),
  worldOperationQueue: (serverId: string, signal?: AbortSignal) =>
    requestJson<WorldOperationQueueResponse>(`/servers/${encodeURIComponent(serverId)}/world-operations/queue`, worldOperationQueueResponseSchema, { signal }),
  cancelWorldOperation: (serverId: string, operationId: string) =>
    requestJson<OperationResponse>(`/servers/${encodeURIComponent(serverId)}/world-operations/queue/${encodeURIComponent(operationId)}/cancel`,
      operationResponseSchema, { method: 'POST', body: {}, headers: { 'X-Manager-Intent': 'local-ui' } }),
  stageResticRestore: (serverId: string, worldId: string, snapshotId: string, mode: 'replace' | 'independent' = 'replace') =>
    requestJson<WorldImportUploadResponse>(`/servers/${encodeURIComponent(serverId)}/restic/stage-restore`, worldImportUploadResponseSchema,
      { method: 'POST', body: { worldId, snapshotId, mode }, headers: { 'X-Manager-Intent': 'local-ui' }, timeoutMs: 30 * 60_000 }),
  prepareResticExport: (serverId: string, worldId: string, snapshotId: string) =>
    requestJson<ResticExportResponse>(`/servers/${encodeURIComponent(serverId)}/restic/exports`, resticExportResponseSchema,
      { method: 'POST', body: { worldId, snapshotId }, headers: { 'X-Manager-Intent': 'local-ui' }, timeoutMs: 30 * 60_000 }),
  quarantineResticExport: () =>
    requestJson<ResticExportQuarantineResponse>('/restic/exports/quarantine', resticExportQuarantineResponseSchema,
      { method: 'POST', body: { confirm: true }, headers: { 'X-Manager-Intent': 'local-ui' } }),
  resticDownloadUrl: (serverId: string, exportId: string) =>
    `/api/v1/servers/${encodeURIComponent(serverId)}/restic/exports/${encodeURIComponent(exportId)}/download`,
  createBackup: (serverId: string, body: BackupCreateRequest, idempotencyKey: string, signal?: AbortSignal) =>
    requestJson<LifecycleActionResponse>(`/servers/${encodeURIComponent(serverId)}/backups`, lifecycleActionResponseSchema, {
      method: 'POST', body,
      headers: { 'X-Manager-Intent': 'local-ui', 'Idempotency-Key': idempotencyKey },
      expectedStatus: 202, signal,
    }),
  createBackupExport: (serverId: string, backupId: string, idempotencyKey: string) =>
    requestJson<LifecycleActionResponse>(`/servers/${encodeURIComponent(serverId)}/backups/${encodeURIComponent(backupId)}/exports`, lifecycleActionResponseSchema, {
      method: 'POST', body: {}, headers: { 'X-Manager-Intent': 'local-ui', 'Idempotency-Key': idempotencyKey }, expectedStatus: 202,
    }),
  backupExport: (serverId: string, backupId: string, signal?: AbortSignal) =>
    getJson<BackupExportResponse>(`/servers/${encodeURIComponent(serverId)}/backups/${encodeURIComponent(backupId)}/exports`, backupExportResponseSchema, signal),
  backupDownloadUrl: (serverId: string, backupId: string) =>
    `/api/v1/servers/${encodeURIComponent(serverId)}/backups/${encodeURIComponent(backupId)}/download`,
  addons: (serverId: string, signal?: AbortSignal) =>
    getJson<AddonsResponse>(`/servers/${encodeURIComponent(serverId)}/addons`, addonsResponseSchema, signal),
  addonTrash: (serverId: string, signal?: AbortSignal) =>
    getJson<AddonTrashResponse>(`/servers/${encodeURIComponent(serverId)}/addons/trash`, addonTrashResponseSchema, signal),
  uploadAddon: async (serverId: string, file: File): Promise<AddonUploadResponse> => {
    const generation = authState.snapshot().generation;
    const timeout = new AbortController();
    const timer = window.setTimeout(() => timeout.abort(), 120_000);
    try {
      let response: Response;
      try {
        response = await authenticatedFetch(`/api/v1/servers/${encodeURIComponent(serverId)}/addons/uploads`, {
          method: 'POST', body: file,
          headers: { Accept: 'application/json', 'Content-Type': 'application/java-archive',
            'X-Manager-Intent': 'local-ui', 'X-Upload-Filename': encodeURIComponent(file.name) },
          signal: timeout.signal,
        });
      } catch {
        throw new ApiClientError('上传结果未确认；为避免重复暂存，本次不会自动重试。', 'network');
      }
      let payload: unknown;
      try { payload = await response.json(); }
      catch { throw new ApiClientError('扩展上传响应格式异常。', 'schema', response.status); }
      if (!response.ok) {
        const error = readError(payload);
        throw new ApiClientError(error.message ?? '扩展上传被拒绝。', 'http', response.status, error.code, error.requestId);
      }
      if (response.status !== 201 || !Value.Check(addonUploadResponseSchema, payload)) {
        throw new ApiClientError('扩展上传校验结果格式异常。', 'schema', response.status, 'SCHEMA_INVALID', readError(payload).requestId);
      }
      authState.assert(generation);
      return payload;
    } finally { window.clearTimeout(timer); }
  },
  installAddon: (serverId: string, body: AddonInstallRequest, key: string) =>
    requestJson<LifecycleActionResponse>(`/servers/${encodeURIComponent(serverId)}/addons/install`, lifecycleActionResponseSchema, {
      method: 'POST', body, headers: { 'X-Manager-Intent': 'local-ui', 'Idempotency-Key': key }, expectedStatus: 202,
      timeoutMs: 120_000,
    }),
  mutateAddon: (serverId: string, addonId: string, action: 'disable' | 'enable' | 'trash', body: AddonLifecycleRequest, key: string) =>
    requestJson<LifecycleActionResponse>(`/servers/${encodeURIComponent(serverId)}/addons/${encodeURIComponent(addonId)}/${action}`, lifecycleActionResponseSchema, {
      method: 'POST', body, headers: { 'X-Manager-Intent': 'local-ui', 'Idempotency-Key': key }, expectedStatus: 202,
      timeoutMs: 120_000,
    }),
  restoreAddon: (serverId: string, trashId: string, body: AddonLifecycleRequest, key: string) =>
    requestJson<LifecycleActionResponse>(`/servers/${encodeURIComponent(serverId)}/addons/trash/${encodeURIComponent(trashId)}/restore`, lifecycleActionResponseSchema, {
      method: 'POST', body, headers: { 'X-Manager-Intent': 'local-ui', 'Idempotency-Key': key }, expectedStatus: 202,
      timeoutMs: 120_000,
    }),
};

export function shouldRetry(failureCount: number, error: Error) {
  if (failureCount >= 2) return false;
  if (error instanceof ApiClientError && error.kind === 'http' && error.status && error.status < 500) {
    return false;
  }
  return true;
}

export function errorMessage(error: unknown) {
  if (error instanceof ApiClientError) return localizeClientError(error.message, error.code);
  return localizeClientError('发生未知错误，请稍后重试。');
}
