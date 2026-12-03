import { createHash } from "node:crypto";
import { readdir } from "node:fs/promises";
import path from "node:path";
import type { LocalMinecraftServerAdapter } from "../adapters/contract.js";
import type { BackupService } from "./backup-service.js";
import { backupDirectoryIdentity, directoryObjectIdentity } from "./backup-identity.js";
import { DomainError } from "./domain-errors.js";
import { readPrivatePropertiesFile } from "./properties-private-file.js";
import { editablePropertyEntries } from "./properties-grammar.js";
import { plainRestoreDirectory, restoreFilesChecksum, verifyRestoreTree } from "./restore-files.js";
import type { TransactionJournalRecord } from "./transaction-journal.js";
import { assessWorldCompatibility } from "./world-compatibility.js";
import { readWorldMetadata } from "./world-inventory-service.js";
import { replacementTransitionEvent, verifyDisplacedRollbackPrefix } from "./world-transition-records.js";

const fail = () => new DomainError(409, "RECOVERY_REQUIRED", "Replacement protection requires inspection", "world-replacement-protection-unverified", true);

/** Verifies ONLY immutable old-world protection. Does not validate new/live
 * world contents, catalog/head approval copies, upload provenance or active state;
 * does not clear recovery, rename, delete, replay, stop or start anything.
 * Backend-only return paths/proof must never be serialized into REST responses.
 */
export async function verifyReplacementProtection(original: TransactionJournalRecord, adapter: LocalMinecraftServerAdapter,
  managerRoot: string, backups: Pick<BackupService, "exportSource">, check: () => void = () => {}) {
  return verifyProtection(original, adapter, managerRoot, backups, check, "committed");
}

/** The pending move must have stopped after displacement and before install intent. */
export function verifyDisplacedReplacementProtection(original: TransactionJournalRecord, adapter: LocalMinecraftServerAdapter,
  managerRoot: string, backups: Pick<BackupService, "exportSource">, check: () => void, withIntent = false) {
  return verifyProtection(original, adapter, managerRoot, backups, check, withIntent ? "displaced-intent" : "displaced");
}

export function verifyReturnedReplacementProtection(original: TransactionJournalRecord, adapter: LocalMinecraftServerAdapter,
  managerRoot: string, backups: Pick<BackupService, "exportSource">, check: () => void) {
  return verifyProtection(original, adapter, managerRoot, backups, check, "returned");
}

export function verifyUndisplacedReplacementProtection(original: TransactionJournalRecord, adapter: LocalMinecraftServerAdapter,
  managerRoot: string, backups: Pick<BackupService, "exportSource">, check: () => void) {
  return verifyProtection(original, adapter, managerRoot, backups, check, "before-displacement");
}

export function verifyAcceptedRollbackProtection(original: TransactionJournalRecord, adapter: LocalMinecraftServerAdapter,
  managerRoot: string, backups: Pick<BackupService, "exportSource">, check: () => void) {
  return verifyProtection(original, adapter, managerRoot, backups, check, "accepted-rollback");
}

async function verifyProtection(original: TransactionJournalRecord, adapter: LocalMinecraftServerAdapter,
  managerRoot: string, backups: Pick<BackupService, "exportSource">, check: () => void,
  mode: "committed" | "before-displacement" | "displaced" | "displaced-intent" | "returned" | "accepted-rollback") {
  try {
    check(); const record = structuredClone(original), value = record.intent.worldReplacement!;
    if (mode === "committed") replacementTransitionEvent(record);
    else verifyDisplacedRollbackPrefix(record, mode === "accepted-rollback" || (mode === "returned" && record.state === "rolled-back") ? "terminal" : mode);
    if (adapter.serverId !== record.intent.serverId || adapter.plan.serverInfo.type !== "vanilla" ||
        adapter.plan.serverInfo.minecraftVersion !== "26.3") throw fail();
    const root = adapter.plan.rootPath, workspace = path.join(root, value.workspaceName);
    const returned = mode === "before-displacement" || mode === "returned" || mode === "accepted-rollback";
    const world = returned ? path.join(root, value.levelName) : path.join(workspace, "previous-world");
    const details = (name: string) => record.checkpoints.find(point => point.name === name)!.details!;
    const guardProof = details("replacement-guard-verified"), manifestProof = details("replacement-guard-manifest-verified"),
      workspaceIdentity = details("replacement-workspace-created").filesystemIdentity!;
    const guardPath = path.join(managerRoot, "backups", record.intent.serverId, value.guardBackupId);
    const source = await backups.exportSource(record.intent.serverId, value.guardBackupId), manifest = source.manifest;
    if (source.directory !== guardPath || !manifest.pinned || manifest.state !== "complete" || manifest.scope !== "world-set" ||
        manifest.serverType !== "vanilla" || manifest.minecraftVersion !== "26.3" || manifest.includedRoots.length !== 1 ||
        manifest.includedRoots[0] !== value.levelName || manifest.checksumSha256 !== guardProof.checksumSha256) throw fail();
    const files = manifest.files.map(file => {
      if (!file.path.startsWith(`${value.levelName}/`)) throw fail();
      return { ...file, path: file.path.slice(value.levelName.length + 1) };
    });
    if (restoreFilesChecksum(files) !== value.currentContentChecksum) throw fail();
    const verifyManifest = async () => {
      const fresh = await readPrivatePropertiesFile(path.join(guardPath, "manifest.json"), 64 * 1024 ** 2);
      try { if (fresh.identity !== manifestProof.filesystemIdentity || fresh.checksum !== manifestProof.checksumSha256) throw fail(); }
      finally { fresh.bytes.fill(0); }
    };
    const verifyPropertiesBefore = async () => {
      const copy = await readPrivatePropertiesFile(path.join(workspace, "properties.before"));
      try {
        const text = copy.bytes.toString("utf8"), names = editablePropertyEntries(text).filter(([key]) => key === "level-name");
        if (copy.checksum !== value.propertiesChecksum || !copy.bytes.equals(Buffer.from(text, "utf8")) ||
            text.startsWith("\ufeff") || text.includes("\0") || names.length !== 1 || names[0]![1] !== value.levelName) throw fail();
      } finally { copy.bytes.fill(0); }
    };
    const recheck = async () => {
      try {
        check();
        if (await backupDirectoryIdentity(root) !== value.rootIdentity || await directoryObjectIdentity(workspace) !== workspaceIdentity ||
            await directoryObjectIdentity(world) !== value.currentObjectIdentity ||
            (returned && await backupDirectoryIdentity(world) !== value.currentDirectoryIdentity) ||
            await backupDirectoryIdentity(guardPath) !== guardProof.filesystemIdentity) throw fail();
        await verifyManifest(); await verifyPropertiesBefore();
        const payload = path.join(guardPath, "payload"); await plainRestoreDirectory(payload);
        const children = await readdir(payload); if (children.length !== 1 || children[0] !== value.levelName) throw fail();
        const guarded = path.join(payload, value.levelName);
        await verifyRestoreTree(guarded, files, check); check();
        if (mode === "accepted-rollback") {
          // Minecraft can save new contents after acceptance. The live directory
          // must still be the returned object and contain a compatible level.dat.
          const originalMetadata = await readWorldMetadata(guarded);
          if (!originalMetadata.readable || originalMetadata.version !== "26.3" || originalMetadata.dataVersion === null ||
              assessWorldCompatibility(await readWorldMetadata(world),
                { serverType: "vanilla", version: "26.3", dataVersion: originalMetadata.dataVersion }).status !== "compatible") throw fail();
        } else await verifyRestoreTree(world, files, check);
        check();
        await verifyManifest(); await verifyPropertiesBefore(); check();
        if (await directoryObjectIdentity(workspace) !== workspaceIdentity || await directoryObjectIdentity(world) !== value.currentObjectIdentity ||
            await backupDirectoryIdentity(guardPath) !== guardProof.filesystemIdentity || await backupDirectoryIdentity(root) !== value.rootIdentity) throw fail();
      } catch { throw fail(); }
    };
    await recheck(); check();
    return { worldId: value.worldId, previousWorldId: value.previousWorldId, guardFiles: files.map(file => ({ ...file })), recheck,
      recordDigest: createHash("sha256").update(JSON.stringify(record)).digest("hex") };
  } catch { throw fail(); }
}
