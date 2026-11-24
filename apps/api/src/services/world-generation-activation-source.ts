import { createHash } from "node:crypto";
import path from "node:path";
import type { LocalMinecraftServerAdapter } from "../adapters/contract.js";
import { backupDirectoryIdentity } from "./backup-identity.js";
import type { BackupService } from "./backup-service.js";
import { DomainError } from "./domain-errors.js";
import { inventoryRestoreTree, restoreFilesChecksum, verifyRestoreTree } from "./restore-files.js";
import type { TransactionJournalStore } from "./transaction-journal.js";
import { activationSourceEvidence } from "./world-activation-source.js";
import { inspectGenerationGenesisSnapshot, type WorldLibraryStore } from "./world-library-store.js";
import { readPrivatePropertiesFile } from "./properties-private-file.js";

const fail = () => new DomainError(409, "RECOVERY_REQUIRED", "Generation activation source requires inspection", "world-generation-activation-source-unverified", true);
const hash = (value: unknown) => createHash("sha256").update(JSON.stringify(value)).digest("hex");

/** Read-only pre-intent pass under the existing instance lease. No journal,
 * slot, launch or recovery mutation. Callers must repeat this pass before intent;
 * after reserving a head they need the owning transaction's separate verifier. */
export async function verifyGenerationActivationSource(adapter: LocalMinecraftServerAdapter, managerRoot: string,
  library: Pick<WorldLibraryStore, "generationHistoryForReplacement" | "activationBinding">,
  journal: Pick<TransactionJournalStore, "scan">, backups: Pick<BackupService, "exportSource">,
  worldId: string, revision: string, check: () => undefined) {
  const proof = await verifyGenerationProtection(adapter, managerRoot, library, journal, backups, check, "source", worldId, revision);
  if (!proof.source) throw fail();
  return { ...proof, source: proof.source };
}

/** Historical immutable protection only. Deliberately does not attest current
 * live-world bytes, source eligibility, pending heads or recovery readiness.
 * A live world may have legitimate later saves; every transaction's guard and
 * the actual active/inactive state must be verified by the history consumer. */
export async function verifyGenerationActivationHistoryProtection(adapter: LocalMinecraftServerAdapter, managerRoot: string,
  library: Pick<WorldLibraryStore, "generationHistoryForReplacement" | "activationBinding">,
  journal: Pick<TransactionJournalStore, "scan">, backups: Pick<BackupService, "exportSource">, check: () => undefined) {
  const proof = await verifyGenerationProtection(adapter, managerRoot, library, journal, backups, check, "history");
  return { candidate: proof.candidate, recheckProtection: proof.recheckProtection, inspectionOnly: true as const };
}

// Fixed-role exports above share immutable parent/payload verification. There
// is no request-controlled option to relax the pre-intent source verifier.
async function verifyGenerationProtection(adapter: LocalMinecraftServerAdapter, managerRoot: string,
  library: Pick<WorldLibraryStore, "generationHistoryForReplacement" | "activationBinding">,
  journal: Pick<TransactionJournalStore, "scan">, backups: Pick<BackupService, "exportSource">,
  check: () => undefined, role: "source" | "history", worldId?: string, revision?: string) {
  const identity = adapter.getRegisteredExecutionIdentity?.(); if (!identity) throw fail();
  const serverId = adapter.serverId, root = adapter.plan.rootPath, registered = hash(identity);
  const binding = { serverId, rootPath: root };
  const assertCurrent = () => {
    const result: unknown = check();
    if (result !== undefined) { void Promise.resolve(result).catch(() => undefined); throw fail(); }
  };
  const stopped = async () => {
    assertCurrent(); const state = await adapter.getStatus();
    if (adapter.plan.rootPath !== root || adapter.plan.serverInfo.type !== "vanilla" || adapter.plan.serverInfo.minecraftVersion !== "26.3" ||
        !adapter.getRegisteredExecutionIdentity?.() || hash(adapter.getRegisteredExecutionIdentity()) !== registered ||
        state.state !== "stopped" || state.ownership !== "none" || state.recoveryRequired) throw fail();
    assertCurrent();
  };
  await stopped();
  const context = await library.generationHistoryForReplacement(binding); if (!context) throw fail();
  const seed = inspectGenerationGenesisSnapshot(context.bytes, context.expected);
  const target = role === "source" ? await library.activationBinding(binding, worldId!, revision!) : undefined;
  if (await backupDirectoryIdentity(root) !== seed.rootIdentity || role === "source" &&
      (worldId !== seed.previousWorldId || target?.catalogId !== seed.catalogId || target.levelName !== seed.previousLevelName ||
       target.directoryIdentity !== seed.previousDirectoryIdentity)) throw fail();
  const scan = await journal.scan();
  const scopedRecords = (records: typeof scan.records) => records.filter(record => record.intent.serverId === serverId);
  if (scan.recoveryServerIds.has(serverId) || scan.issues.some(issue => !issue.serverId || issue.serverId === serverId) ||
      scan.records.some(record => record.intent.serverId === serverId && ["active", "recovery-required"].includes(record.state))) throw fail();
  const parent = scan.records.find(record => record.intent.serverId === serverId && record.transactionId === seed.preparationTransactionId);
  if (!parent || parent.schemaVersion !== 14 || parent.state !== "committed" || hash(parent) !== seed.recordDigest ||
      parent.intent.operationId !== seed.preparationOperationId || parent.intent.worldChange?.generation?.guardBackupId !== seed.guardBackupId) throw fail();
  const point = parent?.checkpoints.find(item => item.name === "guard-verified");
  const guard = await backups.exportSource(serverId, seed.guardBackupId), manifest = guard.manifest;
  if (guard.directory !== path.join(managerRoot, "backups", serverId, seed.guardBackupId) || !manifest.pinned ||
      manifest.kind !== "snapshot" || manifest.state !== "complete" || manifest.id !== seed.guardBackupId || manifest.serverId !== serverId ||
      manifest.scope !== "world-set" || manifest.serverType !== "vanilla" || manifest.minecraftVersion !== "26.3" ||
      manifest.includedRoots.length !== 1 || manifest.includedRoots[0] !== seed.previousLevelName ||
      point?.details?.resourceId !== seed.guardBackupId || point.details.checksumSha256 !== manifest.checksumSha256) throw fail();
  const files = manifest.files.map(file => {
    if (!file.path.startsWith(seed.previousLevelName + "/")) throw fail();
    return { ...file, path: file.path.slice(seed.previousLevelName.length + 1) };
  });
  const payload = path.join(guard.directory, "payload", seed.previousLevelName), live = path.join(root, seed.previousLevelName);
  const guardIdentity = await backupDirectoryIdentity(guard.directory), payloadIdentity = await backupDirectoryIdentity(payload);
  const manifestFile = path.join(guard.directory, "manifest.json"), control = await readPrivatePropertiesFile(manifestFile, 64 * 1024 ** 2);
  try { if (hash(JSON.parse(control.bytes.toString("utf8"))) !== hash(manifest)) throw fail(); }
  finally { control.bytes.fill(0); }
  await verifyRestoreTree(payload, files);
  if (role === "source") {
    await verifyRestoreTree(live, files);
    if (restoreFilesChecksum(await inventoryRestoreTree(live)) !== restoreFilesChecksum(files)) throw fail();
  }
  const source = target ? activationSourceEvidence(serverId, { ...target, worldId: worldId!, rootIdentity: seed.rootIdentity }, scan.records,
    { genesis: seed, checksum: restoreFilesChecksum(files) }) : undefined;
  if (role === "source" && source?.kind !== "generation-guard") throw fail(); // No fallback from departure evidence.
  await stopped();
  const final = await library.generationHistoryForReplacement(binding), current = await journal.scan();
  if (!final || !Buffer.from(final.bytes).equals(Buffer.from(context.bytes)) || hash(final.expected) !== hash(context.expected) ||
      current.recoveryServerIds.has(serverId) || current.issues.some(issue => !issue.serverId || issue.serverId === serverId) ||
      current.locationIdentity !== scan.locationIdentity || hash(scopedRecords(current.records)) !== hash(scopedRecords(scan.records)) ||
      target && hash(await library.activationBinding(binding, worldId!, revision!)) !== hash(target)) throw fail();
  const recheckProtection = async () => {
    // This remains usable while the caller owns a new pending head, but does
    // not accept that head or its recovery cause. The owning transaction must
    // separately validate its exact journal set/catalog/approval before commit.
    await stopped();
    const retained = await journal.scan();
    const parents = retained.records.filter(item => item.intent.serverId === serverId && item.transactionId === seed.preparationTransactionId);
    if (retained.issues.some(issue => !issue.serverId || issue.serverId === serverId) ||
        parents.length !== 1 || hash(parents[0]) !== seed.recordDigest) throw fail();
    await verifyRestoreTree(payload, files);
    if (role === "source") await verifyRestoreTree(live, files);
    await stopped();
    const finalManifest = await readPrivatePropertiesFile(manifestFile, 64 * 1024 ** 2); finalManifest.bytes.fill(0);
    if (finalManifest.identity !== control.identity || finalManifest.checksum !== control.checksum ||
        await backupDirectoryIdentity(guard.directory) !== guardIdentity || await backupDirectoryIdentity(payload) !== payloadIdentity ||
        await backupDirectoryIdentity(root) !== seed.rootIdentity || role === "source" && await backupDirectoryIdentity(live) !== seed.previousDirectoryIdentity) throw fail();
    assertCurrent();
  };
  await recheckProtection();
  return { source: source?.kind === "generation-guard" ? Object.freeze({ ...source }) : undefined,
    candidate: Object.freeze({ genesis: seed, checksum: restoreFilesChecksum(files) }),
    recheckProtection, inspectionOnly: true as const };
}
