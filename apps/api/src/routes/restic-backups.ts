import path from "node:path";
import { emptyRequestSchema, lifecycleActionResponseSchema, operationParamsSchema, operationResponseSchema, resticConnectSchema, resticDisconnectSchema, resticQueueResponseSchema, resticRestoreRequestSchema, resticRestoreStageSchema,
  resticBackupRequestSchema, resticSnapshotsResponseSchema, resticStatusResponseSchema, resticWorldRequestSchema, serverParamsSchema,
  resticMaintenanceRequestSchema, resticMaintenanceResponseSchema, resticExportParamsSchema, resticExportResponseSchema,
  resticExportQuarantineRequestSchema, resticExportQuarantineResponseSchema, worldImportUploadResponseSchema,
  type ResticBackupRequest, type ResticConnectRequest, type ResticDisconnectRequest, type ResticMaintenanceRequest, type ResticRestoreRequest, type ServerParams } from "@mcsm/contracts";
import type { FastifyInstance } from "fastify";
import { isLocalAdapter } from "../adapters/contract.js";
import type { AdapterRegistry } from "../adapters/registry.js";
import type { HttpAuthentication } from "../auth/http-auth.js";
import type { Clock } from "../clock.js";
import { installWriteRequestGuard, responseMeta } from "../infra/http.js";
import type { ActiveWorldStateStore } from "../services/active-world-state-store.js";
import { DomainError } from "../services/domain-errors.js";
import type { OperationService } from "../services/operation-service.js";
import { ResticAdapter } from "../services/restic-adapter.js";
import { ResticBackupProvider } from "../services/restic-backup-provider.js";
import { ResticWorldService } from "../services/restic-world-service.js";
import { ResticSnapshotExport } from "../services/restic-snapshot-export.js";
import type { WorldImportUploadService } from "../services/world-import-upload-service.js";
import type { WorldLibraryStore } from "../services/world-library-store.js";

export function registerResticBackupRoutes(app: FastifyInstance, options: {
  executable: string; managerRoot: string; registry: AdapterRegistry; operations: OperationService;
  states: Pick<ActiveWorldStateStore, "snapshot">; library: WorldLibraryStore; uploads: WorldImportUploadService;
  clock: Clock; authentication: HttpAuthentication | undefined;
  assertReady: () => void;
}) {
  const { executable, managerRoot, registry, operations, states, library, uploads, clock, authentication, assertReady } = options;
  const guard = installWriteRequestGuard(clock, "local");
  const base = "/api/v1/restic";
  const worldBase = "/api/v1/servers/:serverId/restic";
  const snapshotExport = new ResticSnapshotExport(managerRoot);
  app.addHook("preClose", () => snapshotExport.close());
  let provider: ResticBackupProvider | undefined, service: ResticWorldService | undefined, engine: Promise<ResticAdapter> | undefined;
  let connecting = false;
  const status = () => ({ configured: true, connected: Boolean(provider), ...(provider ? {
    repositoryId: provider.binding.repositoryId, directoryIdentity: provider.binding.directoryIdentity,
  } : {}) });
  const requireConnection = () => {
    if (!service) throw new DomainError(409, "BACKUP_CREDENTIAL_UNAVAILABLE", "Connect the restic repository for this Manager session.");
    return service;
  };
  app.get(base, { schema: { response: { 200: resticStatusResponseSchema } } }, async (request, reply) => {
    reply.header("Cache-Control", "no-store");
    return { data: status(), meta: responseMeta(request.id, clock, "local") };
  });
  app.post<{ Body: ResticConnectRequest }>(base, { preHandler: guard,
    schema: { body: resticConnectSchema, response: { 200: resticStatusResponseSchema } } }, async (request, reply) => {
    authentication?.assertMutation(request);
    assertReady();
    if (connecting || provider) throw new DomainError(409, "OPERATION_CONFLICT", "A restic repository is already connecting or connected.");
    connecting = true;
    try {
      const { directory, password, initialize } = request.body;
      engine ??= ResticAdapter.prepare(executable, managerRoot).catch(error => { engine = undefined; throw error; });
      provider = await ResticBackupProvider.connect(await engine,
        { directory, storageRoot: path.dirname(directory), protectedRoots: [managerRoot,
        ...registry.list().filter(isLocalAdapter).map(adapter => adapter.plan.rootPath)] }, password, { initialize, managerRoot });
      service = new ResticWorldService(registry, operations, states, library, provider);
      reply.header("Cache-Control", "no-store");
      return { data: status(), meta: responseMeta(request.id, clock, "local") };
    } finally {
      request.body.password = "";
      connecting = false;
    }
  });
  app.post<{ Body: ResticDisconnectRequest }>(`${base}/disconnect`, { preHandler: guard,
    schema: { body: resticDisconnectSchema, response: { 200: resticStatusResponseSchema } } }, async (request, reply) => {
    authentication?.assertMutation(request);
    assertReady();
    if (connecting) throw new DomainError(409, "OPERATION_CONFLICT", "A restic repository is connecting.");
    if (provider) {
      const { repositoryId, directoryIdentity } = request.body;
      if (repositoryId !== provider.binding.repositoryId || directoryIdentity !== provider.binding.directoryIdentity) {
        throw new DomainError(409, "BACKUP_REPOSITORY_UNAVAILABLE", "The selected restic repository changed.");
      }
      provider.disconnect();
      service = undefined;
      provider = undefined;
    }
    return reply.header("Cache-Control", "no-store").send({ data: status(), meta: responseMeta(request.id, clock, "local") });
  });
  app.get(`${base}/maintenance`, { schema: { response: { 200: resticMaintenanceResponseSchema } } }, async (request, reply) => {
    assertReady();
    requireConnection();
    reply.header("Cache-Control", "no-store");
    return { data: await provider!.maintenanceStatus(), meta: responseMeta(request.id, clock, "local") };
  });
  app.post<{ Body: ResticMaintenanceRequest }>(`${base}/maintenance`, { preHandler: guard,
    schema: { body: resticMaintenanceRequestSchema, response: { 202: resticMaintenanceResponseSchema } } }, async (request, reply) => {
    const admit = () => { authentication?.assertMutation(request); assertReady(); };
    admit();
    requireConnection();
    const { action, repositoryId, directoryIdentity } = request.body;
    if (provider!.binding.repositoryId !== repositoryId || provider!.binding.directoryIdentity !== directoryIdentity) {
      throw new DomainError(409, "BACKUP_REPOSITORY_UNAVAILABLE", "The selected restic repository changed.");
    }
    const state = await provider!.startMaintenance(action, admit);
    return reply.code(202).header("Cache-Control", "no-store").send({ data: { state }, meta: responseMeta(request.id, clock, "local") });
  });
  app.post(`${base}/exports/quarantine`, { preHandler: guard,
    schema: { body: resticExportQuarantineRequestSchema, response: { 200: resticExportQuarantineResponseSchema } },
  }, async (request, reply) => {
    const admit = () => { authentication?.assertMutation(request); assertReady(); };
    admit();
    const state = await snapshotExport.quarantine(admit);
    reply.header("Cache-Control", "no-store");
    return { data: { state }, meta: responseMeta(request.id, clock, "local") };
  });
  app.get<{ Params: ServerParams; Querystring: { worldId: string } }>(`${worldBase}/snapshots`, {
    schema: { params: serverParamsSchema, querystring: resticWorldRequestSchema, response: { 200: resticSnapshotsResponseSchema } },
  }, async (request, reply) => {
    assertReady();
    const items = await requireConnection().list(request.params.serverId, request.query.worldId);
    reply.header("Cache-Control", "no-store");
    return { data: { items }, meta: responseMeta(request.id, clock, "local") };
  });
  app.get<{ Params: ServerParams }>(`${worldBase}/queue`, {
    schema: { params: serverParamsSchema, response: { 200: resticQueueResponseSchema } },
  }, async (request, reply) => {
    assertReady();
    reply.header("Cache-Control", "no-store");
    return { data: { items: operations.waitingBackups(request.params.serverId) }, meta: responseMeta(request.id, clock, "local") };
  });
  app.post<{ Params: ServerParams & { operationId: string } }>(`${worldBase}/queue/:operationId/cancel`, {
    preHandler: guard, schema: { params: { type: "object", required: ["serverId", "operationId"], additionalProperties: false,
      properties: { ...serverParamsSchema.properties, ...operationParamsSchema.properties } },
    body: emptyRequestSchema, response: { 200: operationResponseSchema } },
  }, async (request, reply) => {
    const operation = await operations.cancelWaitingBackup(request.params.serverId, request.params.operationId, () => {
      authentication?.assertMutation(request); assertReady(); return undefined;
    });
    reply.header("Cache-Control", "no-store");
    return { data: operation, meta: responseMeta(request.id, clock, "local") };
  });
  app.post<{ Params: ServerParams; Body: ResticBackupRequest }>(`${worldBase}/snapshots`, { preHandler: guard,
    schema: { params: serverParamsSchema, body: resticBackupRequestSchema, response: { 202: lifecycleActionResponseSchema } },
  }, async (request, reply) => {
    const admit = () => { authentication?.assertMutation(request); assertReady(); return undefined; };
    admit();
    const key = request.headers["idempotency-key"];
    if (typeof key !== "string" || !/^[0-9a-f]{8}-[0-9a-f]{4}-4[0-9a-f]{3}-[89ab][0-9a-f]{3}-[0-9a-f]{12}$/iu.test(key)) {
      throw new DomainError(428, "PRECONDITION_REQUIRED", "A UUID Idempotency-Key is required.");
    }
    const connected = requireConnection();
    const { worldId, expectedRepository } = request.body;
    if (expectedRepository && (provider!.binding.repositoryId !== expectedRepository.repositoryId ||
        provider!.binding.directoryIdentity !== expectedRepository.directoryIdentity)) {
      throw new DomainError(409, "BACKUP_REPOSITORY_UNAVAILABLE", "The selected restic repository changed.");
    }
    const operation = await connected.create(request.params.serverId, worldId, key.toLowerCase(), admit);
    return reply.code(202).send({ data: { operation }, meta: responseMeta(request.id, clock, "local") });
  });
  app.post<{ Params: ServerParams; Body: ResticRestoreRequest }>(`${worldBase}/stage-restore`, {
    preHandler: guard, schema: { params: serverParamsSchema, body: resticRestoreRequestSchema, response: { 200: worldImportUploadResponseSchema } },
  }, async (request, reply) => {
    const admit = () => { authentication?.assertMutation(request); assertReady(); };
    admit();
    const { worldId, snapshotId, mode = "replace" } = request.body;
    const controller = new AbortController();
    const close = () => { if (!reply.raw.writableEnded) controller.abort(); };
    reply.raw.once("close", close);
    try {
      const data = await requireConnection().stageRestore(request.params.serverId, worldId, snapshotId, mode, uploads, controller.signal, admit);
      reply.header("Cache-Control", "no-store");
      return { data, meta: responseMeta(request.id, clock, "local") };
    } finally { reply.raw.off("close", close); }
  });
  app.post<{ Params: ServerParams; Body: { worldId: string; snapshotId: string } }>(`${worldBase}/exports`, {
    preHandler: guard, schema: { params: serverParamsSchema, body: resticRestoreStageSchema, response: { 200: resticExportResponseSchema } },
  }, async (request, reply) => {
    const admit = () => { authentication?.assertMutation(request); assertReady(); };
    admit();
    const connected = requireConnection();
    const { serverId } = request.params;
    const { worldId, snapshotId } = request.body;
    const controller = new AbortController();
    const close = () => { if (!reply.raw.writableEnded) controller.abort(); };
    reply.raw.once("close", close);
    try {
      const exportId = await snapshotExport.prepare(serverId, snapshotId,
        (directory, limits, signal) => connected.stageExport(serverId, worldId, snapshotId, directory, limits, signal, admit),
        controller.signal);
      reply.header("Cache-Control", "no-store");
      return { data: { exportId }, meta: responseMeta(request.id, clock, "local") };
    } finally { reply.raw.off("close", close); }
  });
  app.get<{ Params: ServerParams & { exportId: string } }>(`${worldBase}/exports/:exportId/download`, {
    exposeHeadRoute: false, schema: { params: resticExportParamsSchema },
  }, async (request, reply) => {
    assertReady();
    const { serverId, exportId } = request.params;
    const controller = new AbortController();
    const close = () => { if (!reply.raw.writableEnded) controller.abort(); };
    reply.raw.once("close", close);
    try {
      const artifact = await snapshotExport.download(serverId, exportId, controller.signal);
      return reply.type("application/zip").header("Content-Disposition", `attachment; filename="${artifact.filename}"`)
        .header("Content-Length", artifact.sizeBytes).header("Cache-Control", "no-store")
        .header("X-Content-Type-Options", "nosniff").header("X-Archive-SHA256", artifact.checksumSha256).send(artifact.stream);
    } finally { reply.raw.off("close", close); }
  });
  const scheduledConnection = (target: { worldId: string; repositoryId: string; directoryIdentity: string }) => {
    assertReady();
    const connected = requireConnection();
    if (provider?.binding.repositoryId !== target.repositoryId || provider.binding.directoryIdentity !== target.directoryIdentity) {
      throw new DomainError(409, "BACKUP_REPOSITORY_UNAVAILABLE", "The scheduled restic repository is not connected.");
    }
    return connected;
  };
  return {
    submitScheduled: (serverId: string, target: Parameters<typeof scheduledConnection>[0], key: string, check: () => Promise<void>) =>
      scheduledConnection(target).create(serverId, target.worldId, key, undefined, check),
    retainAutomatic: (serverId: string, target: Parameters<typeof scheduledConnection>[0], operationId: string, keep: number) =>
      scheduledConnection(target).retainAutomatic(serverId, target.worldId, operationId, keep, uploads),
    verifyRetention: (target: Parameters<typeof scheduledConnection>[0]) => {
      scheduledConnection(target);
      return provider!.check();
    },
    close: async () => {
      provider?.clearCredential();
      const prepared = await engine?.catch(() => undefined);
      await prepared?.close();
    },
    waitForMaintenance: () => provider?.waitForMaintenance(),
  };
}
