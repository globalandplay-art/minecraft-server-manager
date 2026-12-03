import { createHash } from "node:crypto";
import { lstat } from "node:fs/promises";
import path from "node:path";
import type { LocalMinecraftServerAdapter } from "../adapters/contract.js";
import type { Operation } from "@mcsm/contracts";
import type { AdapterRegistry } from "../adapters/registry.js";
import type { BackupService } from "./backup-service.js";
import { DomainError } from "./domain-errors.js";
import type { OperationAdmission, OperationService } from "./operation-service.js";
import { missingFile } from "./restore-files.js";
import type { TransactionJournalStore } from "./transaction-journal.js";
import type { WorldImportUploadService } from "./world-import-upload-service.js";
import type { WorldLibraryStore } from "./world-library-store.js";
import { verifyReplacementCurrentState } from "./world-replacement-live.js";
import { finalizeDisplacedReplacement, inspectDisplacedReplacement, restoreDisplacedReplacementFiles, settleDisplacedReplacementCatalog,
  verifyAcceptedDisplacedRollback } from "./world-replacement-displaced.js";
import { replacementRollbackSteps } from "./world-transition-records.js";

/** App-owned first-replacement recovery. Startup may revalidate an already
 * accepted rollback. Interrupted and staged outcomes keep their gates. */
export class WorldReplacementRecovery {
  #closing = false;
  readonly #owners = new Set<Promise<void>>();
  constructor(private readonly registry: AdapterRegistry, private readonly operations: OperationService,
    private readonly journal: TransactionJournalStore, private readonly library: WorldLibraryStore,
    private readonly uploads: Pick<WorldImportUploadService, "withLease" | "validatedSource">,
    private readonly backups: Pick<BackupService, "exportSource">, private readonly managerRoot: string,
    private readonly admission: OperationAdmission) {}

  private check = () => {
    if (this.#closing) throw new DomainError(503, "ACTION_UNAVAILABLE", "Manager is closing", "manager-closing");
  };

  async reconcileStartup(check: () => void = () => {}): Promise<ReadonlySet<string>> {
    this.check(); check();
    const scan = await this.journal.scan(); this.check(); check();
    const servers = new Set<string>();
    for (const record of scan.records) {
      if (!record.intent.worldReplacement) continue;
      servers.add(record.intent.serverId);
      this.operations.requireTransactionRecovery(record.intent.serverId, record.intent.operationId);
    }
    return servers;
  }

  /** Discovery only. The explicit confirmation still runs the full proof. */
  async pendingRollbackPredecessor(serverId: string) {
    this.check(); this.admission();
    if (!this.registry.getLocal(serverId)) throw new DomainError(404, "SERVER_NOT_FOUND", "Server not found");
    if (!this.operations.getServerState(serverId).recoveryRequired) return null;
    const scan = await this.journal.scan();
    this.check(); this.admission();
    if (scan.issues.some(issue => !issue.serverId || issue.serverId === serverId)) return null;
    const scoped = scan.records.filter(record => record.intent.serverId === serverId);
    const latest = scoped.filter(item => item.state === "committed" && item.intent.worldReplacement)
      .sort((a, b) => b.intent.worldReplacement!.sequence - a.intent.worldReplacement!.sequence)[0];
    if (!latest || this.operations.get(latest.intent.operationId)?.step !== "recovery-required") return null;
    const matches = scoped.flatMap(record => {
      const intent = record.intent.worldReplacement;
      if (record.state !== "rolled-back" || !intent || intent.predecessorTransactionId !== latest.transactionId ||
          intent.previousWorldId !== latest.intent.worldReplacement!.worldId) return [];
      const receipt = this.operations.get(record.intent.operationId);
      return receipt?.serverId === serverId && receipt.kind === "world-replace" && receipt.state === "failed" &&
        receipt.step === "rollback-verified" && receipt.result?.resourceId === intent.previousWorldId
        ? [{ operationId: receipt.id, worldId: intent.previousWorldId }] : [];
    });
    return matches.length === 1 ? matches[0]! : null;
  }

  /** Discovery only. Inspection must still verify the world and its protection. */
  async pendingReplacementInspection(serverId: string) {
    this.check(); this.admission();
    if (!this.registry.getLocal(serverId)) throw new DomainError(404, "SERVER_NOT_FOUND", "Server not found");
    if (!this.operations.getServerState(serverId).recoveryRequired) return null;
    const scan = await this.journal.scan();
    this.check(); this.admission();
    const state = this.operations.getServerState(serverId);
    if (!state.recoveryRequired || state.activeOperationId ||
        scan.issues.some(issue => !issue.serverId || issue.serverId === serverId)) return null;
    const scoped = scan.records.filter(record => record.intent.serverId === serverId);
    const unfinished = scoped.filter(record => record.state !== "committed" && record.state !== "rolled-back");
    if (!unfinished.length) {
      const [latest, second] = scoped.filter(record => record.state === "committed" && record.intent.worldReplacement)
        .sort((a, b) => b.intent.worldReplacement!.sequence - a.intent.worldReplacement!.sequence);
      const value = latest?.intent.worldReplacement;
      if (latest?.schemaVersion !== 13 || !value || second?.intent.worldReplacement?.sequence === value.sequence ||
          scoped.some(item => item.state === "rolled-back" && item.intent.worldReplacement?.predecessorTransactionId === latest.transactionId)) return null;
      const operation = this.operations.get(latest.intent.operationId);
      if (operation?.serverId !== serverId || operation.kind !== "world-replace" ||
          !(operation.state === "interrupted" && operation.error?.code === "RECOVERY_REQUIRED" ||
            operation.state === "succeeded" && operation.step === "completed" && operation.result?.resourceId === value.worldId)) return null;
      return { operationId: operation.id, completion: { worldId: value.worldId, previousWorldId: value.previousWorldId, worldName: value.levelName } };
    }
    const [record] = unfinished;
    const checkpoint = record?.checkpoints.at(-1)?.name;
    if (unfinished.length !== 1 || record?.schemaVersion !== 13 || record.state !== "recovery-required" ||
        !record.intent.worldReplacement || (checkpoint !== "replacement-displace-intent" && checkpoint !== "replacement-old-world-preserved")) return null;
    const operation = this.operations.get(record.intent.operationId);
    return operation?.kind === "world-replace" && operation.serverId === serverId && operation.state === "interrupted"
      ? { operationId: operation.id } : null;
  }

  async verify(serverId: string, operationId: string, authorize: OperationAdmission, explicitRecovery = false, fromRollback = false) {
    const admit = () => { this.check(); this.admission(); authorize(); return undefined; };
    admit();
    // Register before the first await, including any wait for operation admission.
    let release!: () => void;
    const owner = new Promise<void>(resolve => { release = resolve; }); this.#owners.add(owner);
    try {
      let rollback: { worldId: string; digest: string } | undefined;
      if (fromRollback) {
        const fail = () => new DomainError(409, "RECOVERY_REQUIRED", "Rollback predecessor requires inspection");
        const scan = await this.journal.scan();
        admit();
        const scoped = scan.records.filter(record => record.intent.serverId === serverId);
        const record = scoped.find(item => item.intent.operationId === operationId);
        const intent = record?.intent.worldReplacement, receipt = this.operations.get(operationId);
        if (scan.issues.some(issue => !issue.serverId || issue.serverId === serverId) || record?.state !== "rolled-back" || !intent ||
            receipt?.serverId !== serverId || receipt.kind !== "world-replace" || receipt.state !== "failed" ||
            receipt.step !== "rollback-verified" || receipt.result?.resourceId !== intent.previousWorldId) throw fail();
        if (!intent.predecessorTransactionId) return receipt;
        const previous = scoped.find(item => item.transactionId === intent.predecessorTransactionId);
        if (previous?.state !== "committed" || previous.intent.worldReplacement?.worldId !== intent.previousWorldId) throw fail();
        rollback = { worldId: intent.previousWorldId, digest: createHash("sha256").update(JSON.stringify(scoped)).digest("hex") };
        operationId = previous.intent.operationId;
      }
      return await this.operations.verifyReplacementOutcome(serverId, operationId, consume => this.uploads.withLease(async () => {
        admit(); const adapter = this.registry.getLocal(serverId);
        if (!adapter) throw new DomainError(404, "SERVER_NOT_FOUND", "Server not found", "replacement-server-unavailable");
        const check = () => {
          this.check(); this.admission();
          if (this.registry.getLocal(serverId) !== adapter) throw new DomainError(409, "RECOVERY_REQUIRED", "Instance identity changed", "replacement-instance-changed", true);
        };
        check();
        const proof = await verifyReplacementCurrentState(adapter, this.managerRoot, this.journal, this.library, this.backups, this.uploads, check);
        if (rollback && (rollback.worldId !== proof.worldId || rollback.digest !== proof.journalDigest)) {
          throw new DomainError(409, "RECOVERY_REQUIRED", "Rollback predecessor requires inspection");
        }
        admit(); await consume(proof); admit();
      }), admit, explicitRecovery);
    } finally { this.#owners.delete(owner); release(); }
  }

  async inspect(serverId: string, operationId: string, authorize: OperationAdmission) {
    return this.withInterruptedReplacement(serverId, operationId, authorize, (adapter, check) =>
      inspectDisplacedReplacement(adapter, operationId, this.managerRoot, this.journal, this.backups, this.uploads, check));
  }

  /** Trusted backend only until catalog and outcome settlement are connected. */
  async restoreDisplacedWorld(serverId: string, operationId: string,
    approval: { originalWorldId: string; worldName: string; guardBackupId: string }, authorize: OperationAdmission, now: () => string) {
    const confirmed = structuredClone(approval);
    return this.withInterruptedReplacement(serverId, operationId, authorize, (adapter, check) =>
      restoreDisplacedReplacementFiles(adapter, operationId, confirmed, this.managerRoot, this.journal, this.backups, this.uploads, now, check));
  }

  /** Trusted backend catalog settlement before any public outcome is accepted. */
  async settleDisplacedCatalog(serverId: string, operationId: string, authorize: OperationAdmission, now: () => string) {
    return this.withInterruptedReplacement(serverId, operationId, authorize, (adapter, check) =>
      settleDisplacedReplacementCatalog(adapter, operationId, this.managerRoot, this.journal, this.library, this.backups, this.uploads, now, check));
  }

  async finalizeDisplacedRollback(serverId: string, operationId: string, authorize: OperationAdmission, now: () => string) {
    return this.withInterruptedReplacement(serverId, operationId, authorize, async (adapter, check) =>
      (await finalizeDisplacedReplacement(adapter, operationId, this.managerRoot, this.journal, this.backups, this.uploads, now, check)).journal);
  }

  /** Execute one explicitly approved rollback under a single instance/upload
   * lease. A missing completion receipt is reconciled by observing the move. */
  async rollbackDisplacedWorld(serverId: string, operationId: string,
    approval: { originalWorldId: string; worldName: string; guardBackupId: string }, authorize: OperationAdmission, now: () => string) {
    const confirmed = structuredClone(approval);
    return this.withInterruptedReplacement(serverId, operationId, authorize, async (adapter, check) => {
      const scan = await this.journal.scan();
      const records = scan.records.filter(item => item.intent.operationId === operationId);
      const record = records[0], value = record?.intent.worldReplacement;
      if (scan.issues.some(issue => !issue.serverId || issue.serverId === serverId) ||
          records.length !== 1 || record?.intent.serverId !== serverId || !value) {
        throw new DomainError(409, "RECOVERY_REQUIRED", "Interrupted replacement needs inspection", "replacement-move-unverified", true);
      }
      if (confirmed.originalWorldId !== value.previousWorldId || confirmed.worldName !== value.levelName || confirmed.guardBackupId !== value.guardBackupId) {
        throw new DomainError(409, "WORLD_REVISION_CONFLICT", "The rollback approval does not match the interrupted replacement");
      }
      const checkpoint = record.checkpoints.at(-1)?.name, hasIntent = checkpoint === replacementRollbackSteps[0];
      const unresolvedMove = hasIntent && !await lstat(path.join(adapter.plan.rootPath, value.levelName)).catch((error: unknown) => {
        if (!missingFile(error)) throw error;
        return undefined;
      });
      if (checkpoint === "replacement-old-world-preserved" || unresolvedMove) {
        await restoreDisplacedReplacementFiles(adapter, operationId, confirmed, this.managerRoot, this.journal, this.backups, this.uploads, now, check, hasIntent);
      }
      if (record.state !== "rolled-back") {
        await settleDisplacedReplacementCatalog(adapter, operationId, this.managerRoot, this.journal, this.library, this.backups, this.uploads, now, check);
      }
      const proof = await finalizeDisplacedReplacement(adapter, operationId, this.managerRoot, this.journal, this.backups, this.uploads, now, check);
      return this.operations.persistReplacementRollback(serverId, operationId, proof.journal, proof.recheck, check, "accept");
    });
  }

  async persistDisplacedRollback(serverId: string, operationId: string, authorize: OperationAdmission, now: () => string) {
    return this.finishDisplacedRollback(serverId, operationId, authorize, now, false);
  }

  /** Backend only until post-use restart admission is independently verified. */
  async acceptDisplacedRollback(serverId: string, operationId: string, authorize: OperationAdmission, now: () => string) {
    return this.finishDisplacedRollback(serverId, operationId, authorize, now, true);
  }

  private async finishDisplacedRollback(serverId: string, operationId: string, authorize: OperationAdmission, now: () => string, releaseRecovery: boolean) {
    return this.withInterruptedReplacement(serverId, operationId, authorize, async (adapter, check) => {
      const proof = await finalizeDisplacedReplacement(adapter, operationId, this.managerRoot, this.journal, this.backups, this.uploads, now, check);
      return this.operations.persistReplacementRollback(serverId, operationId, proof.journal, proof.recheck, check, releaseRecovery ? "accept" : "stage");
    });
  }

  async reconcileAcceptedRollbacks(outcomes: readonly Operation[], check: OperationAdmission): Promise<number> {
    let blocked = 0;
    for (const outcome of outcomes) {
      if (outcome.kind !== "world-replace" || outcome.state !== "failed" || outcome.step !== "rollback-verified") continue;
      check();
      try {
        await this.withInterruptedReplacement(outcome.serverId, outcome.id, check, async (adapter, admit) => {
          const proof = await verifyAcceptedDisplacedRollback(adapter, outcome.id, this.managerRoot, this.journal, this.backups, this.uploads, admit);
          return this.operations.persistReplacementRollback(outcome.serverId, outcome.id, proof.journal, proof.recheck, admit, "reopen");
        }, check);
      }
      catch { check(); blocked++; }
    }
    return blocked;
  }

  private async withInterruptedReplacement<T>(serverId: string, operationId: string, authorize: OperationAdmission,
    action: (adapter: LocalMinecraftServerAdapter, check: OperationAdmission) => Promise<T>, admission = this.admission): Promise<T> {
    const admit = () => { this.check(); admission(); authorize(); return undefined; };
    admit();
    let release!: () => void;
    const owner = new Promise<void>(resolve => { release = resolve; }); this.#owners.add(owner);
    try {
      return await this.operations.runInterruptedReplacement(serverId, operationId, admit, () => this.uploads.withLease(async () => {
        admit();
        const adapter = this.registry.getLocal(serverId);
        if (!adapter) throw new DomainError(404, "SERVER_NOT_FOUND", "Server not found");
        const check = () => {
          admit();
          if (this.registry.getLocal(serverId) !== adapter) throw new DomainError(409, "RECOVERY_REQUIRED", "Instance identity changed");
          return undefined;
        };
        return action(adapter, check);
      }));
    } finally { this.#owners.delete(owner); release(); }
  }

  async close(): Promise<void> {
    this.#closing = true;
    if (!this.#owners.size) return;
    let timer: ReturnType<typeof setTimeout> | undefined;
    try {
      await Promise.race([Promise.all([...this.#owners]), new Promise<never>((_, reject) => {
        timer = setTimeout(() => reject(new DomainError(409, "CLEANUP_BLOCKED", "Replacement verification cleanup is not confirmed", "replacement-recovery-close-deadline", true)), 5000);
      })]);
    } finally { if (timer) clearTimeout(timer); }
  }
}
