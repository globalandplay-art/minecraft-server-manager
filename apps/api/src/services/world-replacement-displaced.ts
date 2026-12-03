import { lstat, rename } from "node:fs/promises";
import path from "node:path";
import type { LocalMinecraftServerAdapter } from "../adapters/contract.js";
import { backupDirectoryIdentity, directoryObjectIdentity } from "./backup-identity.js";
import type { BackupService } from "./backup-service.js";
import { DomainError } from "./domain-errors.js";
import { readPrivatePropertiesFile } from "./properties-private-file.js";
import { missingFile, syncRestoreDirectory, verifyRestoreTree } from "./restore-files.js";
import type { TransactionJournalStore } from "./transaction-journal.js";
import type { WorldImportUploadService } from "./world-import-upload-service.js";
import { verifyDisplacedReplacementCatalog, type WorldLibraryStore } from "./world-library-store.js";
import { verifyReplacementApprovalFiles } from "./world-replacement-approval.js";
import { readReplacementSource } from "./world-replacement-installed.js";
import { verifyAcceptedRollbackProtection, verifyDisplacedReplacementProtection, verifyReturnedReplacementProtection, verifyUndisplacedReplacementProtection } from "./world-replacement-protection.js";
import { replacementRollbackSteps, verifyDisplacedRollbackPrefix } from "./world-transition-records.js";

const unavailable = () => new DomainError(409, "RECOVERY_REQUIRED", "Interrupted replacement evidence needs inspection", "replacement-move-unverified", true);
const vanillaPropertiesTimestamp = /^(#Minecraft server properties\r?\n)#(?:Mon|Tue|Wed|Thu|Fri|Sat|Sun) (?:Jan|Feb|Mar|Apr|May|Jun|Jul|Aug|Sep|Oct|Nov|Dec) \d{2} \d{2}:\d{2}:\d{2} [A-Z][A-Za-z0-9+:-]{0,11} \d{4}(?=\r?\n)/u;

/** Read-only inspection at the move boundary, under both leases. */
export async function inspectDisplacedReplacement(adapter: LocalMinecraftServerAdapter, operationId: string, managerRoot: string,
  journal: Pick<TransactionJournalStore, "scan">, backups: Pick<BackupService, "exportSource">,
  uploads: Pick<WorldImportUploadService, "validatedSource">, check: () => void) {
  return (await observeDisplacedReplacement(adapter, operationId, managerRoot, journal, backups, uploads, check, "inspect")).summary;
}

async function observeDisplacedReplacement(adapter: LocalMinecraftServerAdapter, operationId: string, managerRoot: string,
  journal: Pick<TransactionJournalStore, "scan">, backups: Pick<BackupService, "exportSource">,
  uploads: Pick<WorldImportUploadService, "validatedSource">, check: () => void,
  requestedMode: "inspect" | "displaced" | "displaced-intent" | "returned" | "accepted-rollback") {
  try {
    const root = adapter.plan.rootPath, serverId = adapter.serverId;
    const scan = async () => {
      check();
      const observed = await journal.scan();
      if (observed.issues.some(issue => !issue.serverId || issue.serverId === serverId)) throw unavailable();
      return observed.records.filter(item => item.intent.serverId === serverId);
    };
    const scoped = await scan(), owners = scoped.filter(item => item.intent.operationId === operationId);
    const record = owners[0], value = record?.intent.worldReplacement;
    if (owners.length !== 1 || !record || !value?.approval || scoped.some(item => item !== record && item.state !== "committed")) throw unavailable();
    const mode = requestedMode === "inspect"
      ? record.checkpoints.at(-1)?.name === "replacement-displace-intent" ? "before-displacement" : "displaced"
      : requestedMode;
    const returned = mode === "before-displacement" || mode === "returned" || mode === "accepted-rollback";
    const prefix = scoped.filter(item => item !== record);
    // The pending catalog must be exactly the originally approved catalog
    // plus the reservation owned by this journal. Mixed/generation history
    // has separate admission requirements.
    if (prefix.some(item => item.intent.worldActivation || item.intent.worldChange?.generation)) throw unavailable();
    const workspace = path.join(root, value.workspaceName);
    const protection = await (mode === "before-displacement"
      ? verifyUndisplacedReplacementProtection(record, adapter, managerRoot, backups, check)
      : returned
      ? (mode === "accepted-rollback" ? verifyAcceptedRollbackProtection : verifyReturnedReplacementProtection)(record, adapter, managerRoot, backups, check)
      : verifyDisplacedReplacementProtection(record, adapter, managerRoot, backups, check, mode === "displaced-intent"));
    const approval = await verifyReplacementApprovalFiles(record, root, check);
    const retained = await readReplacementSource(record, managerRoot, uploads);
    const stage = path.join(workspace, "world"), stageId = record.checkpoints[9]!.details!.filesystemIdentity;
    const pendingCatalog = path.join(managerRoot, "world-library", serverId, "state.json");
    const target = path.join(root, value.levelName), preserved = path.join(workspace, "previous-world");
    const assertAbsent = async (directory: string) => {
      const live = await lstat(directory).catch((error: unknown) => {
        if (!missingFile(error)) throw error;
        return undefined;
      });
      if (live) throw unavailable();
    };
    const verifyControl = async (file: string, identity: string, checksum: string, bytes: number) => {
      const observed = await readPrivatePropertiesFile(file, bytes);
      try { if (observed.identity !== identity || observed.checksum !== checksum) throw unavailable(); }
      finally { observed.bytes.fill(0); }
    };
    const evidenceFiles = async (expected: typeof record, requiredCatalog?: "pending" | "restored") => {
      const status = await adapter.getStatus();
      if (status.state !== "stopped" || status.ownership !== "none") throw unavailable();
      await assertAbsent(returned ? preserved : target);
      if (!stageId || stageId === value.currentObjectIdentity || await directoryObjectIdentity(stage) !== stageId) throw unavailable();
      await verifyRestoreTree(stage, retained.source.files);
      const properties = path.join(root, "server.properties");
      if (mode === "accepted-rollback") {
        const current = await readPrivatePropertiesFile(properties);
        try {
          if (current.identity !== value.approval!.propertiesIdentity) throw unavailable();
          if (current.checksum !== value.propertiesChecksum) {
            // Vanilla 26.3 rewrites the Properties.store timestamp on boot.
            // Compare all other bytes against the approved private snapshot.
            const original = await readPrivatePropertiesFile(path.join(workspace, "properties.before"));
            try {
              const before = original.bytes.toString("utf8"), after = current.bytes.toString("utf8");
              if (original.checksum !== value.propertiesChecksum || !current.bytes.equals(Buffer.from(after, "utf8")) ||
                  !vanillaPropertiesTimestamp.test(before) || !vanillaPropertiesTimestamp.test(after) ||
                  before.replace(vanillaPropertiesTimestamp, "$1") !== after.replace(vanillaPropertiesTimestamp, "$1")) throw unavailable();
            } finally { original.bytes.fill(0); }
          }
        } finally { current.bytes.fill(0); }
      } else await verifyControl(properties, value.approval!.propertiesIdentity, value.propertiesChecksum, 1024 * 1024);
      await verifyControl(path.join(managerRoot, "active-worlds", `${serverId}.json`), value.approval!.activeStateIdentity, value.approval!.activeStateChecksum, 16 * 1024);
      const before = await readPrivatePropertiesFile(path.join(workspace, "catalog.before"), 1024 * 1024);
      let catalog: "pending" | "restored";
      try {
        const current = await readPrivatePropertiesFile(pendingCatalog, 1024 * 1024);
        try {
          catalog = returned && expected.checkpoints.some(point => point.name === replacementRollbackSteps[2]) &&
            before.bytes.equals(current.bytes) ? "restored" : "pending";
          if ((requiredCatalog && catalog !== requiredCatalog) ||
              (expected.checkpoints.at(-1)?.name === replacementRollbackSteps[3] && catalog !== "restored")) throw unavailable();
          verifyDisplacedReplacementCatalog(before.bytes, current.bytes, record, prefix, catalog);
        } finally { current.bytes.fill(0); }
      } finally { before.bytes.fill(0); }
      await protection.recheck();
      await approval.recheck();
      await retained.recheckClaim();
      return catalog;
    };
    const recheck = async (expected = record, requiredCatalog?: "pending" | "restored") => {
      const catalog = await evidenceFiles(expected, requiredCatalog);
      if (JSON.stringify(await scan()) !== JSON.stringify(scoped.map(item => item === record ? expected : item))) throw unavailable();
      await assertAbsent(returned ? preserved : target);
      check();
      return catalog;
    };
    await recheck();
    return { record, value, root, workspace, target, preserved, prefix, recheck, files: protection.guardFiles,
      summary: { operationId, state: mode === "before-displacement" ? "original-in-place" as const : "preserved-before-install" as const, originalWorldId: value.previousWorldId,
        worldName: value.levelName, guardBackupId: value.guardBackupId } };
  } catch { throw unavailable(); }
}

/** Publish original catalog bytes once the reverse move is proven. No journal
 * terminal state or recovery lock is changed by this step. */
export async function settleDisplacedReplacementCatalog(adapter: LocalMinecraftServerAdapter, operationId: string, managerRoot: string,
  journal: Pick<TransactionJournalStore, "scan" | "appendCheckpoint">, library: Pick<WorldLibraryStore, "restoreDisplacedCatalog">,
  backups: Pick<BackupService, "exportSource">, uploads: Pick<WorldImportUploadService, "validatedSource">, now: () => string, check: () => void) {
  const observed = await observeDisplacedReplacement(adapter, operationId, managerRoot, journal, backups, uploads, check, "returned");
  const { record, value, root, prefix } = observed, serverId = adapter.serverId;
  const step = record.checkpoints.at(-1)?.name;
  if (step === replacementRollbackSteps[3]) return record;
  const marker = { resourceId: value.previousWorldId, filesystemIdentity: value.currentObjectIdentity, checksumSha256: value.currentContentChecksum };
  try {
    if (step === replacementRollbackSteps[0]) {
      // A missing reverse-move receipt is reconciled by observation, never by
      // issuing a second rename. The original object is already verified in place.
      const returned = await journal.appendCheckpoint(serverId, record.transactionId, {
        name: replacementRollbackSteps[1], recordedAt: now(), details: marker,
      });
      await observed.recheck(returned, "pending");
    }
    const intent = step === replacementRollbackSteps[2] ? record : await journal.appendCheckpoint(serverId, record.transactionId, {
      name: replacementRollbackSteps[2], recordedAt: now(), details: marker,
    });
    const catalog = await observed.recheck(intent);
    if (catalog === "pending") await library.restoreDisplacedCatalog({ serverId, rootPath: root }, intent, prefix);
    await observed.recheck(intent, "restored");
    return await journal.appendCheckpoint(serverId, record.transactionId, {
      name: replacementRollbackSteps[3], recordedAt: now(), details: marker,
    });
  } catch { throw unavailable(); }
}

/** Record the verified rollback as terminal in its journal. The operation
 * receipt and recovery causes are owned by the separate settlement consumer. */
export async function finalizeDisplacedReplacement(adapter: LocalMinecraftServerAdapter, operationId: string, managerRoot: string,
  journal: Pick<TransactionJournalStore, "scan" | "setState">, backups: Pick<BackupService, "exportSource">,
  uploads: Pick<WorldImportUploadService, "validatedSource">, now: () => string, check: () => void) {
  const observed = await observeDisplacedReplacement(adapter, operationId, managerRoot, journal, backups, uploads, check, "returned");
  const original = observed.record;
  if (original.checkpoints.at(-1)?.name !== replacementRollbackSteps[3]) throw unavailable();
  try {
    await observed.recheck(original, "restored");
    const terminal = original.state === "rolled-back" ? original : await journal.setState(adapter.serverId, original.transactionId, "rolled-back", now());
    verifyDisplacedRollbackPrefix(terminal, "terminal");
    await observed.recheck(terminal, "restored");
    return { journal: terminal, recheck: () => observed.recheck(terminal, "restored").then(() => undefined) };
  } catch { throw unavailable(); }
}

/** Reopen an accepted rollback without rewriting its transaction or world. */
export async function verifyAcceptedDisplacedRollback(adapter: LocalMinecraftServerAdapter, operationId: string, managerRoot: string,
  journal: Pick<TransactionJournalStore, "scan">, backups: Pick<BackupService, "exportSource">,
  uploads: Pick<WorldImportUploadService, "validatedSource">, check: () => void) {
  const observed = await observeDisplacedReplacement(adapter, operationId, managerRoot, journal, backups, uploads, check, "accepted-rollback");
  return { journal: observed.record, recheck: () => observed.recheck(observed.record, "restored").then(() => undefined) };
}

/** Physical reverse move only. Caller holds instance/upload leases. The
 * pending catalog and recovery causes stay in place until separate settlement. */
export async function restoreDisplacedReplacementFiles(adapter: LocalMinecraftServerAdapter, operationId: string,
  approval: { originalWorldId: string; worldName: string; guardBackupId: string }, managerRoot: string,
  journal: Pick<TransactionJournalStore, "scan" | "appendCheckpoint">, backups: Pick<BackupService, "exportSource">,
  uploads: Pick<WorldImportUploadService, "validatedSource">, now: () => string, check: () => void, resumeIntent = false) {
  const observed = await observeDisplacedReplacement(adapter, operationId, managerRoot, journal, backups, uploads, check,
    resumeIntent ? "displaced-intent" : "displaced");
  const { record, value, root, workspace, target, preserved } = observed;
  if (approval.originalWorldId !== value.previousWorldId || approval.worldName !== value.levelName || approval.guardBackupId !== value.guardBackupId) {
    throw new DomainError(409, "WORLD_REVISION_CONFLICT", "The rollback approval does not match the interrupted replacement");
  }
  const marker = { resourceId: value.previousWorldId, filesystemIdentity: value.currentObjectIdentity, checksumSha256: value.currentContentChecksum };
  try {
    const intent = resumeIntent ? record : await journal.appendCheckpoint(adapter.serverId, record.transactionId, {
      name: "replacement-rollback-intent", recordedAt: now(), details: marker,
    });
    await observed.recheck(intent);
    // This is a same-volume return of the original object, not a copy that
    // would invalidate the directory identity in the pre-replacement catalog.
    await rename(preserved, target);
    await syncRestoreDirectory(root);
    await syncRestoreDirectory(workspace);
    if (await directoryObjectIdentity(target) !== value.currentObjectIdentity ||
        await backupDirectoryIdentity(target) !== value.currentDirectoryIdentity) throw unavailable();
    await verifyRestoreTree(target, observed.files);
    check();
    return await journal.appendCheckpoint(adapter.serverId, record.transactionId, {
      name: "replacement-rollback-world-restored", recordedAt: now(), details: marker,
    });
  } catch { throw unavailable(); }
}
