import type { AdapterRegistry } from "../adapters/registry.js";
import { backupDirectoryIdentity, directoryObjectIdentity } from "./backup-identity.js";
import type { BackupService } from "./backup-service.js";
import { DomainError } from "./domain-errors.js";
import { verifyActivationProtection } from "./world-activation-protection.js";
import type { TransactionJournalStore } from "./transaction-journal.js";
import type { WorldLibraryStore } from "./world-library-store.js";
import { activationSourceEvidence, orderedActivationTransitions } from "./world-activation-source.js";
import { inventoryRestoreTree, restoreFilesChecksum } from "./restore-files.js";
import path from "node:path";
import type { verifyGenerationActivationHistoryProtection } from "./world-generation-activation-source.js";
import type { WorldImportUploadService } from "./world-import-upload-service.js";
import { verifyReplacementProtection } from "./world-replacement-protection.js";
import { verifyReplacementApprovalSnapshots } from "./world-replacement-approval.js";
import { readReplacementSource } from "./world-replacement-installed.js";

const fail = () => new DomainError(409, "RECOVERY_REQUIRED", "Historical activation protection requires inspection", "world-activation-history-protection-unverified", true);

/** Backend-only read-only protection pass. Does NOT accept active state, live
 * world contents, import birth evidence or clear operation recovery causes.
 * Caller owns instance admission; repeated execution/recovery needs all four. */
export class WorldActivationHistoryProtection {
  constructor(private readonly registry: AdapterRegistry, private readonly journal: TransactionJournalStore,
    private readonly library: WorldLibraryStore, private readonly backups: Pick<BackupService, "exportSource">,
    private readonly managerRoot: string,
    private readonly generationProtection?: (serverId: string) => Promise<Awaited<ReturnType<typeof verifyGenerationActivationHistoryProtection>> | undefined>,
    private readonly replacementUploads?: Pick<WorldImportUploadService, "withLease" | "validatedSource">) {}

  /** Inactive target content binding for a plan under the instance lease.
   * Returns import provenance when the caller must additionally verify its
   * original upload/birth evidence. Does not accept it on the caller's behalf. */
  async verifyTarget(serverId: string, worldId: string, revision: string) {
    const history = await this.verify(serverId), adapter = this.registry.getLocal(serverId)!;
    const binding = { serverId, rootPath: adapter.plan.rootPath };
    const target = await this.library.activationBinding(binding, worldId, revision);
    const scan = await this.journal.scan();
    if (scan.issues.some(issue => !issue.serverId || issue.serverId === serverId) ||
        JSON.stringify(orderedActivationTransitions(serverId, scan.records, history.generationCandidate?.genesis)) !== JSON.stringify(history.records)) throw fail();
    const evidence = activationSourceEvidence(serverId, { ...target, worldId, rootIdentity: history.rootIdentity }, scan.records, history.generationCandidate);
    if (restoreFilesChecksum(await inventoryRestoreTree(path.join(binding.rootPath, target.levelName))) !== evidence.checksum) throw fail();
    await this.library.activationBinding(binding, worldId, revision);
    return { ...evidence, historyProof: history };
  }

  async verify(serverId: string) {
    const adapter = this.registry.getLocal(serverId);
    if (!adapter || adapter.plan.serverInfo.type !== "vanilla" || adapter.plan.serverInfo.minecraftVersion !== "26.3") throw fail();
    const binding = { serverId, rootPath: adapter.plan.rootPath }, rootIdentity = await backupDirectoryIdentity(binding.rootPath);
    const stopped = async () => {
      const state = await adapter.getStatus();
      if (state.state !== "stopped" || state.ownership !== "none" || state.recoveryRequired ||
          await backupDirectoryIdentity(binding.rootPath) !== rootIdentity) throw fail();
    };
    const read = async () => {
      const scan = await this.journal.scan();
      if (scan.issues.some(issue => !issue.serverId || issue.serverId === serverId) ||
          scan.records.some(record => record.intent.serverId === serverId && (record.intent.worldArchive ||
            ["active", "recovery-required"].includes(record.state)))) throw fail();
      return scan.records.filter(record => record.intent.serverId === serverId);
    };
    await stopped();
    const generation = this.generationProtection ? await this.generationProtection(serverId) : undefined;
    const records = await read(), history = orderedActivationTransitions(serverId, records, generation?.candidate.genesis);
    if ((!history.length && !generation) || history.some(record => (record.intent.worldActivation ?? record.intent.worldReplacement)?.rootIdentity !== rootIdentity)) throw fail();
    for (const record of history) {
      const source = record.intent.worldActivation?.sourceGeneration;
      if (source && (!generation || source.checksum !== generation.candidate.checksum)) throw fail();
    }
    const hasReplacement = history.some(record => record.intent.worldReplacement);
    const seed = hasReplacement ? await this.library.generationHistoryForReplacement(binding, records) : undefined;
    if (!hasReplacement) await this.library.auditActivationHead(binding, records);
    const snapshot = JSON.stringify(records);
    const protection: Array<{ recheck: () => Promise<void> }> = [];
    for (const record of history) {
      await stopped();
      if (!record.intent.worldReplacement) {
        protection.push(await verifyActivationProtection(record, binding.rootPath, this.managerRoot, this.backups));
      } else {
        const uploads = this.replacementUploads;
        if (!uploads || !generation || !seed) throw fail();
        const replaced = record.intent.worldReplacement;
        const retained = await verifyReplacementProtection(record, adapter, this.managerRoot, this.backups);
        const approval = await verifyReplacementApprovalSnapshots(record, binding.rootPath, [], undefined, seed);
        const claim = await uploads.withLease(() => readReplacementSource(record, this.managerRoot, uploads));
        const installed = record.checkpoints.find(point => point.name === "replacement-world-installed")?.details?.filesystemIdentity;
        if (!installed) throw fail();
        protection.push({ recheck: async () => {
          await stopped();
          // These readers validate separate immutable evidence. Join both
          // before advancing so a failure cannot leave a detached verifier.
          const immutable = await Promise.allSettled([retained.recheck(), approval.recheck()]);
          if (immutable.some(result => result.status === "rejected")) throw fail();
          await uploads.withLease(async () => {
            const current = await readReplacementSource(record, this.managerRoot, uploads);
            if (current.claimIdentity !== claim.claimIdentity || current.claimChecksum !== claim.claimChecksum ||
                JSON.stringify(current.source) !== JSON.stringify(claim.source)) throw fail();
            await claim.recheckClaim();
          });
          if (await directoryObjectIdentity(path.join(binding.rootPath, replaced.levelName)) !== installed) throw fail();
        } });
      }
    }
    // Later guards may have awaited I/O. Revalidate earlier immutable evidence
    // before a caller consumes it; never cache a successful pass across calls.
    await this.library.auditActivationHead(binding, records);
    await stopped();
    if (JSON.stringify(await read()) !== snapshot) throw fail();
    for (const proof of protection) await proof.recheck();
    if (generation) await generation.recheckProtection();
    if (await backupDirectoryIdentity(binding.rootPath) !== rootIdentity) throw fail();
    const recheckProtection = async () => {
      // Used while a new pending head exists: do not accept or clear that head.
      // Every old journal and immutable protection must remain exactly bound.
      for (const record of history) {
        if (JSON.stringify(await this.journal.get(serverId, record.transactionId)) !== JSON.stringify(record)) throw fail();
      }
      for (const proof of protection) await proof.recheck();
      if (generation) await generation.recheckProtection();
      if (await backupDirectoryIdentity(binding.rootPath) !== rootIdentity) throw fail();
    };
    return { records: structuredClone(history), rootIdentity, recheckProtection, generationCandidate: generation?.candidate };
  }
}

export type WorldActivationHistoryProof = Awaited<ReturnType<WorldActivationHistoryProtection["verify"]>>;
