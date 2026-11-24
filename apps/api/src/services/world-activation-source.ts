import { DomainError } from "./domain-errors.js";
import { orderedActivationHistory, type GenerationActivationOrigin } from "./world-activation-history.js";
import { generationTransitionSeed, orderedWorldTransitionRecords } from "./world-transition-records.js";
import type { TransactionJournalRecord } from "./transaction-journal.js";
import type { inspectGenerationGenesisSnapshot } from "./world-library-store.js";
import { createHash } from "node:crypto";

export type ActivationSourceEvidence =
  | { kind: "import"; transactionId: string; checksum: string }
  | { kind: "activation-guard"; transactionId: string; guardBackupId: string; checksum: string }
  | { kind: "generation-guard"; transactionId: string; guardBackupId: string; checksum: string; genesisDigest: string; genesisRevision: string };

/** Backend-only structural candidate. The checksum must come from a separately
 * verified pinned guard payload; this function never authenticates that payload. */
export type GenerationSourceCandidate = { genesis: ReturnType<typeof inspectGenerationGenesisSnapshot>; checksum: string };
type Target = { worldId: string; catalogId: string; rootIdentity: string; levelName: string; directoryIdentity: string;
  origin: "legacy-observation" | "import" | "generation"; operationId: string | null };
const fail = () => new DomainError(409, "RECOVERY_REQUIRED", "World source evidence requires inspection", "world-activation-source-unverified", true);

/** The executable mixed profile currently owns a single first replacement. */
export function orderedActivationTransitions(serverId: string, records: readonly TransactionJournalRecord[], generation?: GenerationActivationOrigin) {
  const replacements = records.filter(record => record.intent.serverId === serverId && record.intent.worldReplacement);
  if (!replacements.length) return orderedActivationHistory(serverId, records, generation);
  if (!generation || replacements.length !== 1 || replacements[0]!.schemaVersion !== 13 ||
      replacements[0]!.intent.worldReplacement!.sequence !== 1) throw fail();
  return orderedWorldTransitionRecords(serverId, records, generationTransitionSeed(generation), generation);
}

/** Selects evidence to verify, not permission to activate. Callers must validate
 * the durable history head and physically verify the returned source and live
 * content before recording any new intent. Never treats a guard as an import. */
export function activationSourceEvidence(serverId: string, target: Target,
  records: readonly TransactionJournalRecord[], generation?: GenerationSourceCandidate): ActivationSourceEvidence {
  const history = orderedActivationTransitions(serverId, records, generation?.genesis);
  const bindingOf = (record: TransactionJournalRecord) => record.intent.worldActivation ?? record.intent.worldReplacement!;
  if (history.some(record => bindingOf(record).catalogId !== target.catalogId || bindingOf(record).rootIdentity !== target.rootIdentity)) throw fail();
  const head = history.at(-1);
  if (head && bindingOf(head).worldId === target.worldId) throw fail();
  // The last departure captures the last accepted contents of this now-inactive
  // world. Earlier birth/import hashes need not describe later Minecraft saves.
  const departure = [...history].reverse().find(record => bindingOf(record).previousWorldId === target.worldId);
  if (departure) {
    const value = departure.intent.worldActivation;
    if (!value) throw fail(); // A displaced (retired) UUID cannot be reactivated.
    if (value.previousName !== target.levelName || value.currentDirectoryIdentity !== target.directoryIdentity) throw fail();
    return { kind: "activation-guard", transactionId: departure.transactionId,
      guardBackupId: value.guardBackupId, checksum: value.currentContentChecksum };
  }
  if (generation && target.worldId === generation.genesis.previousWorldId) {
    const seed = generation.genesis;
    const parents = records.filter(record => record.intent.serverId === serverId && record.transactionId === seed.preparationTransactionId);
    const parent = parents[0], reservation = parent?.intent.worldChange?.generation;
    if (parents.length !== 1 || parent?.schemaVersion !== 14 || parent.state !== "committed" ||
        parent.intent.operationId !== seed.preparationOperationId ||
        createHash("sha256").update(JSON.stringify(parent)).digest("hex") !== seed.recordDigest ||
        seed.serverId !== serverId || seed.catalogId !== target.catalogId || seed.rootIdentity !== target.rootIdentity ||
        seed.previousLevelName !== target.levelName || seed.previousDirectoryIdentity !== target.directoryIdentity ||
        reservation?.guardBackupId !== seed.guardBackupId || reservation.previousWorldId !== target.worldId ||
        !/^[0-9a-f]{64}$/u.test(generation.checksum)) throw fail();
    return { kind: "generation-guard", transactionId: parent.transactionId, guardBackupId: seed.guardBackupId,
      checksum: generation.checksum, genesisDigest: seed.seedDigest, genesisRevision: seed.catalogRevision };
  }
  if (target.origin === "legacy-observation" || !target.operationId) throw fail();
  const owners = records.filter(record => record.intent.serverId === serverId && record.intent.operationId === target.operationId);
  if (owners.length !== 1) throw fail();
  const record = owners[0]!, imported = record.intent.worldLibraryImport;
  if (record.state !== "committed" || !imported || imported.worldId !== target.worldId ||
      imported.rootIdentity !== target.rootIdentity || imported.targetName !== target.levelName) throw fail();
  return { kind: "import", transactionId: record.transactionId, checksum: imported.importedChecksum };
}
