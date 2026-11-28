import path from "node:path";
import { isLocalAdapter } from "../adapters/contract.js";
import type { AdapterRegistry } from "../adapters/registry.js";
import type { RuntimeOperationContext } from "../infra/runtime-contract.js";
import type { ActiveWorldStateStore } from "./active-world-state-store.js";
import { DomainError } from "./domain-errors.js";
import type { OperationAdmission, OperationService } from "./operation-service.js";
import type { ResticBackupProvider } from "./restic-backup-provider.js";
import { BACKUP_RESTORE_STAGING_LIMITS, type WorldImportUploadService } from "./world-import-upload-service.js";
import type { WorldLibraryStore } from "./world-library-store.js";
import { readWorldRevision } from "./world-inventory-service.js";

export function resticBackupRequestBody(worldId: string, repositoryId: string, automatic: boolean): string {
  return JSON.stringify({ engine: "restic", worldId, repositoryId, automatic });
}

export class ResticWorldService {
  constructor(private readonly registry: AdapterRegistry, private readonly operations: OperationService,
    private readonly states: Pick<ActiveWorldStateStore, "snapshot">, private readonly library: WorldLibraryStore,
    private readonly provider: ResticBackupProvider) {}

  private async resolveWorld(serverId: string, worldId: string, use: "backup" | "list" | "restore" | "independent") {
    const adapter = this.registry.get(serverId);
    if (!adapter || !isLocalAdapter(adapter) || adapter.plan.serverInfo.type !== "vanilla" ||
        adapter.plan.serverInfo.minecraftVersion !== "26.3") {
      throw new DomainError(409, "CAPABILITY_UNSUPPORTED", "Restic world backup supports local Vanilla 26.3.");
    }
    if (use !== "list") {
      const status = await adapter.getStatus();
      if (status.state !== "stopped" || status.ownership !== "none" || status.recoveryRequired) {
        throw new DomainError(409, "SERVER_MUST_BE_STOPPED", "Stop the server before using restic.");
      }
    }
    const rootPath = adapter.plan.rootPath;
    const catalog = await this.library.list({ serverId, rootPath }, this.states.snapshot(serverId));
    const entry = catalog.items.find(item => item.worldId === worldId);
    if (catalog.state !== "ready" || !entry || (use === "backup" && entry.state !== "present")) {
      throw new DomainError(409, "RECOVERY_REQUIRED", "The selected world identity could not be verified.");
    }
    if (use === "restore" && catalog.activeWorldId !== worldId) {
      const active = catalog.items.find(item => item.state === "present" && item.worldId === catalog.activeWorldId);
      if (entry.state !== "retired" || active?.levelName !== entry.levelName) {
        throw new DomainError(409, "WORLD_REVISION_CONFLICT", "In-place restore requires a snapshot of the current world slot.");
      }
    }
    return { serverId, worldId, levelName: entry.levelName, directory: path.join(rootPath, entry.levelName) };
  }

  create(serverId: string, worldId: string, key: string, admission?: OperationAdmission,
    scheduledCheck?: () => Promise<void>) {
    const repositoryId = this.provider.binding.repositoryId;
    let revision: string | undefined;
    let target: Awaited<ReturnType<ResticWorldService["resolveWorld"]>> | undefined;
    const check = async () => {
      this.provider.assertWorkAvailable();
      await scheduledCheck?.();
      const world = await this.resolveWorld(serverId, worldId, "backup");
      const current = await readWorldRevision(serverId, world.levelName, world.directory);
      if (revision !== undefined && revision !== current) {
        throw new DomainError(409, "WORLD_REVISION_CONFLICT", "The world changed while the backup was waiting.");
      }
      revision = current;
      target = world;
    };
    const fingerprint = resticBackupRequestBody(worldId, repositoryId, Boolean(scheduledCheck));
    const run = async (context: RuntimeOperationContext) => {
      if (!target || this.operations.getServerState(serverId).recoveryRequired) {
        throw new DomainError(409, "RECOVERY_REQUIRED", "The selected world identity could not be verified.");
      }
      await scheduledCheck?.();
      await context.onStep("restic-backup");
      const start = performance.now();
      const result = await this.provider.backup(target, context.operationId, context.signal, scheduledCheck ? "automatic" : "manual");
      await context.onResult?.({ resourceId: result.snapshotId, rollbackAvailable: false, resticMetrics: {
        durationMs: Math.round(performance.now() - start), processedBytes: result.processedBytes, transferredBytes: result.transferredBytes,
      }, ...(scheduledCheck ? { automaticResticTarget: { worldId, repositoryId,
        directoryIdentity: this.provider.binding.directoryIdentity } } : {}) });
    };
    return this.operations.requestQueuedBackup(serverId, key, fingerprint, run, check, admission);
  }

  retainAutomatic(serverId: string, worldId: string, completedOperationId: string, keep: number, uploads: WorldImportUploadService) {
    return this.operations.runExclusive(serverId, async () => {
      const world = await this.resolveWorld(serverId, worldId, "backup");
      // A staged or ambiguous import is kept independent of retention. The
      // existing instance lease excludes restore staging during the check.
      if ((await uploads.list(serverId)).items.some(upload => upload.state !== "consumed")) {
        throw new DomainError(409, "BACKUP_RETENTION_REFERENCED", "World restore or upload staging needs inspection before cleanup.");
      }
      const confirmed = (operationId: string, snapshotId?: string) => {
        const operation = this.operations.get(operationId);
        const target = operation?.result?.automaticResticTarget;
        return operation?.serverId === serverId && operation.kind === "backup" && operation.state === "succeeded" &&
          target?.worldId === worldId && target.repositoryId === this.provider.binding.repositoryId &&
          target.directoryIdentity === this.provider.binding.directoryIdentity &&
          (snapshotId === undefined || operation.result?.resourceId === snapshotId);
      };
      const newest = this.operations.get(completedOperationId)?.result?.resourceId;
      if (!newest || !confirmed(completedOperationId, newest)) {
        throw new DomainError(409, "BACKUP_INTEGRITY_FAILED", "A completed automatic restic backup could not be verified.");
      }
      return this.provider.retainAutomatic(world, newest, keep, confirmed);
    });
  }

  async list(serverId: string, worldId: string) {
    // Snapshot reads are scoped to an immutable world ID and do not need to
    // take the world write lock from an interactive backup or restore.
    const world = await this.resolveWorld(serverId, worldId, "list");
    const { repositoryId } = this.provider.binding;
    return this.provider.list(world, (operationId, snapshotId, origin) => this.operations.matchesCompletedResticBackup(serverId, operationId,
      snapshotId, resticBackupRequestBody(worldId, repositoryId, origin === "automatic")));
  }

  async stageExport(serverId: string, worldId: string, snapshotId: string, directory: string,
    limits: { bytes: number; entries: number }, signal: AbortSignal, admit: () => void) {
    const world = await this.resolveWorld(serverId, worldId, "list");
    admit();
    return this.provider.restoreToStaging(world, snapshotId, directory, { ...limits, targetName: "world" }, signal);
  }

  stageRestore(serverId: string, worldId: string, snapshotId: string, mode: "replace" | "independent",
    uploads: WorldImportUploadService, signal: AbortSignal, admit: () => void) {
    this.provider.assertWorkAvailable();
    return uploads.stageRestoredWorld(serverId, async stagingRoot => {
      const world = await this.resolveWorld(serverId, worldId, mode === "replace" ? "restore" : "independent");
      admit();
      const restore = await this.provider.prepareRestore(world, snapshotId, stagingRoot, {
        bytes: BACKUP_RESTORE_STAGING_LIMITS.expandedBytes, entries: BACKUP_RESTORE_STAGING_LIMITS.entries, targetName: "world",
      }, signal);
      admit();
      return async target => {
        admit();
        await restore(path.dirname(target));
        admit();
      };
    }, { engine: "restic", worldId, snapshotId });
  }
}
