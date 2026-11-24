import { createHash } from "node:crypto";
import { lstat, open } from "node:fs/promises";
import { closeSync, fstatSync, fsyncSync, lstatSync, openSync, opendirSync, readSync, realpathSync, writeSync, type BigIntStats } from "node:fs";
import path from "node:path";
import { Type, type Static } from "@sinclair/typebox";
import { Value } from "@sinclair/typebox/value";
import { backupDirectoryIdentity } from "./backup-identity.js";
import { DomainError } from "./domain-errors.js";
import { generationReferenceObjectWitness } from "./world-generation-genesis-reference.js";
import { readPrivatePropertiesFile } from "./properties-private-file.js";
import { syncRestoreDirectory } from "./restore-files.js";
import { renameMaturityCatalog } from "./world-generation-maturity-io.js";
import type { StoredOperation } from "./operation-store.js";

const sha = Type.String({ pattern: "^[0-9a-f]{64}$" });
const uuid = Type.String({ pattern: "^[0-9a-f]{8}-[0-9a-f]{4}-4[0-9a-f]{3}-[89ab][0-9a-f]{3}-[0-9a-f]{12}$" });
const fileSchema = Type.Object({ checksum: sha, objectIdentity: sha }, { additionalProperties: false });
const intentSchema = Type.Object({ schemaVersion: Type.Literal(1), phase: Type.Literal("generation-settlement-catalog-publication"),
  serverId: Type.String({ pattern: "^[a-z0-9][a-z0-9-]{0,62}$" }), executionOperationId: uuid, catalogId: uuid,
  rootIdentity: sha, stopOperationId: uuid, settlement: fileSchema, before: fileSchema, candidateDigest: sha,
  afterObjectIdentity: sha, afterFileId: sha, completionObjectIdentity: sha,
  directories: Type.Object({ catalog: sha, active: sha, library: sha, root: sha }, { additionalProperties: false })
}, { additionalProperties: false });
type Intent = Static<typeof intentSchema>;
type Reference = Static<typeof fileSchema>;
const completionSchema = Type.Object({ schemaVersion: Type.Literal(1), phase: Type.Literal("generation-settlement-catalog-complete"),
  intent: fileSchema, catalog: fileSchema, fileId: sha }, { additionalProperties: false });
export type SettlementPublicationCandidate = { schemaVersion: 8; serverId: string; catalogId: string; rootIdentity: string;
  generationGenesis: { executionOperationId: string };
  generationSettlement: Reference & { stopOperationId: string; publication?: Reference } };
const fail = () => new DomainError(409, "RECOVERY_REQUIRED", "Settled catalog publication requires inspection", "generation-settlement-publication-unverified", true);
const hash = (value: string) => createHash("sha256").update(value).digest("hex");
const same = (a: unknown, b: unknown) => JSON.stringify(a) === JSON.stringify(b);
const missing = (error: unknown) => typeof error === "object" && error !== null && "code" in error && error.code === "ENOENT";
async function exists(file: string) { try { await lstat(file); return true; } catch (error) { if (missing(error)) return false; throw error; } }
async function read(file: string, limit: number) {
  const objectIdentity = await generationReferenceObjectWitness(file), saved = await readPrivatePropertiesFile(file, limit);
  try {
    const text = saved.bytes.toString("utf8");
    if (!saved.bytes.equals(Buffer.from(text)) || await generationReferenceObjectWitness(file) !== objectIdentity) throw fail();
    return { text, checksum: saved.checksum, objectIdentity };
  } finally { saved.bytes.fill(0); }
}
function locations(managerRoot: string, serverId: string, executionId: string) {
  if (!Value.Check(intentSchema.properties.serverId, serverId) || !Value.Check(uuid, executionId)) throw fail();
  const active = path.join(path.resolve(managerRoot), "active-worlds"), library = path.join(path.resolve(managerRoot), "world-library");
  const prefix = path.join(active, `${serverId}.${executionId}.generation-settlement`), catalog = path.join(library, serverId);
  return { active, library, catalog, target: path.join(catalog, "state.json"), intent: prefix + ".json", stage: prefix + ".tmp",
    completion: prefix + ".completion.json",
    retained: path.join(active, `${serverId}.${executionId}.generation-settled-before.json`) };
}
async function fileId(file: string) {
  const stat = await lstat(file, { bigint: true });
  if (!stat.isFile() || stat.isSymbolicLink() || stat.nlink !== 1n) throw fail();
  return hash(`${stat.dev}\0${stat.ino}`);
}
function baseOf<T extends SettlementPublicationCandidate>(candidate: T) {
  const base = structuredClone(candidate);
  delete base.generationSettlement.publication;
  return base;
}
async function boundaries(location: ReturnType<typeof locations>, rootPath: string) {
  return { catalog: await backupDirectoryIdentity(location.catalog), active: await backupDirectoryIdentity(location.active),
    library: await backupDirectoryIdentity(location.library), root: await backupDirectoryIdentity(rootPath) };
}

/** Narrow final fence for the known before7/retained7 phases. No await or
 * caller callback between this fence and rename. Like the existing catalog
 * publisher, this is not OS isolation from an administrator bypassing locks. */
function fence(controls: readonly { file: string; limit: number; checksum: string; objectIdentity: string }[],
  directories: readonly { directory: string; identity: string }[], catalog: string, statePresent: boolean, absent: string,
  complete?: (fd: number) => void) {
  const normalized = (file: string) => process.platform === "win32" ? file.toLowerCase() : file;
  const object = (stat: BigIntStats) => hash(`${stat.dev}\0${stat.ino}\0${stat.birthtimeNs}`);
  const version = (a: BigIntStats, b: BigIntStats) => b.isFile() && !b.isSymbolicLink() && b.nlink === 1n &&
    a.dev === b.dev && a.ino === b.ino && a.birthtimeNs === b.birthtimeNs && a.size === b.size && a.mtimeNs === b.mtimeNs && a.ctimeNs === b.ctimeNs;
  const held: { fd: number; file: string; stat: BigIntStats }[] = [];
  try {
    const terminalRead = [9, 10, 11].includes(controls.length) && directories.length === 5 && !complete;
    if (!terminalRead && (![4, 5].includes(controls.length) || (complete && controls.length !== 5) || directories.length !== 4)) throw fail();
    for (const [index, control] of controls.entries()) {
      const stat = lstatSync(control.file, { bigint: true });
      if (!stat.isFile() || stat.isSymbolicLink() || stat.nlink !== 1n || stat.size > BigInt(control.limit) ||
          normalized(realpathSync(control.file)) !== normalized(path.resolve(control.file))) throw fail();
      const fd = openSync(control.file, complete && index === 4 ? "r+" : "r"); held.push({ fd, file: control.file, stat });
      if (!version(stat, fstatSync(fd, { bigint: true }))) throw fail();
      const bytes = Buffer.alloc(Number(stat.size));
      try {
        let offset = 0;
        while (offset < bytes.length) { const count = readSync(fd, bytes, offset, bytes.length - offset, offset); if (!count) throw fail(); offset += count; }
        if (createHash("sha256").update(bytes).digest("hex") !== control.checksum || object(stat) !== control.objectIdentity) throw fail();
      } finally { bytes.fill(0); }
    }
    if (held.some(item => item.stat.dev !== held[0]!.stat.dev)) throw fail();
    for (const entry of directories) {
      const stat = lstatSync(entry.directory, { bigint: true }), canonical = realpathSync(entry.directory);
      if (!stat.isDirectory() || stat.isSymbolicLink() || normalized(canonical) !== normalized(path.resolve(entry.directory)) ||
          hash(`${normalized(canonical)}\0${stat.dev}\0${stat.ino}\0${stat.birthtimeNs}`) !== entry.identity) throw fail();
    }
    const dir = opendirSync(catalog); let count = 0;
    try { for (;;) { const item = dir.readSync(); if (!item) break;
      if (++count > 1 || item.name !== "state.json" || !item.isFile() || item.isSymbolicLink()) throw fail(); }
      if (count !== (statePresent ? 1 : 0)) throw fail();
    } finally { dir.closeSync(); }
    try { lstatSync(absent); throw fail(); } catch (error) { if (!missing(error)) throw error; }
    for (const item of held) if (!version(item.stat, fstatSync(item.fd, { bigint: true })) ||
        !version(item.stat, lstatSync(item.file, { bigint: true }))) throw fail();
    // Only the private completion writer may consume this already verified
    // writable handle. No await or external callback can run in this window.
    if (complete) complete(held[4]!.fd);
  } finally { for (const item of held) closeSync(item.fd); }
}

/** Historical publication proof. The catalog's pinned intent reference is
 * mandatory. Historical initial8 bytes are derived from retained7, not current
 * entries. Successor journal/physical checks remain independently required. */
export async function inspectGenerationSettlementPublication<T extends SettlementPublicationCandidate>(managerRoot: string,
  rootPath: string, current: T, initial: T, expectedBefore: Reference, authorize: () => undefined,
  terminalRecords?: readonly StoredOperation[], terminalActive?: Reference, terminalAdmission?: Reference) {
  const input = structuredClone(current), base = baseOf(initial), beforeProof = structuredClone(expectedBefore);
  const location = locations(managerRoot, input.serverId, input.generationGenesis.executionOperationId);
  const guard = () => { const result: unknown = authorize(); if (result !== undefined) { void Promise.resolve(result).catch(() => undefined); throw fail(); } };
  guard();
  const saved = await read(location.intent, 8192), intent: unknown = JSON.parse(saved.text);
  if (!input.generationSettlement.publication || !Value.Check(intentSchema, intent) || saved.text !== JSON.stringify(intent) + "\n" ||
      !same(input.generationSettlement.publication, { checksum: saved.checksum, objectIdentity: saved.objectIdentity }) ||
      intent.serverId !== input.serverId || intent.executionOperationId !== input.generationGenesis.executionOperationId ||
      intent.catalogId !== input.catalogId || intent.rootIdentity !== input.rootIdentity ||
      intent.stopOperationId !== input.generationSettlement.stopOperationId || !same(intent.before, beforeProof) ||
      !same(intent.settlement, { checksum: input.generationSettlement.checksum, objectIdentity: input.generationSettlement.objectIdentity }) ||
      intent.candidateDigest !== hash(JSON.stringify(base) + "\n") || !same(await boundaries(location, rootPath), intent.directories)) throw fail();
  const before = await read(location.retained, 1024 * 1024);
  if (!same({ checksum: before.checksum, objectIdentity: before.objectIdentity }, beforeProof) || await exists(location.stage)) throw fail();
  const actual = await read(location.target, 1024 * 1024);
  if (actual.text !== JSON.stringify(input) + "\n") throw fail();
  const completed = await read(location.completion, 4096), completion: unknown = JSON.parse(completed.text);
  const initialText = JSON.stringify({ ...base, generationSettlement: { ...base.generationSettlement,
    publication: input.generationSettlement.publication } }) + "\n";
  if (completed.objectIdentity !== intent.completionObjectIdentity || !Value.Check(completionSchema, completion) ||
      completed.text !== JSON.stringify(completion) + "\n" || !same(completion.intent, input.generationSettlement.publication) ||
      completion.catalog.checksum !== hash(initialText) || completion.fileId !== intent.afterFileId) throw fail();
  // An untouched initial8 publication cannot be rebound to a new inode. Legal
  // successor catalogs are instead bound by their original journal head/audit.
  if (same(baseOf(input), base) && (actual.objectIdentity !== completion.catalog.objectIdentity ||
      await fileId(location.target) !== intent.afterFileId)) throw fail();
  const final = await read(location.intent, 8192);
  if (!same(saved, final) || !same(await boundaries(location, rootPath), intent.directories)) throw fail();
  const receipts: { file: string; limit: number; checksum: string; objectIdentity: string }[] = [];
  const receiptDirectory = path.join(path.resolve(managerRoot), "operations");
  let receiptDirectoryIdentity: string | undefined;
  if (terminalRecords) {
    const records = structuredClone(terminalRecords);
    if (records.length !== 4 || new Set(records.map(record => record.operation.id)).size !== 4) throw fail();
    receiptDirectoryIdentity = await backupDirectoryIdentity(receiptDirectory);
    for (const record of records) {
      if (!Value.Check(uuid, record.operation.id) || record.operation.serverId !== input.serverId) throw fail();
      const file = path.join(receiptDirectory, `${record.operation.id}.json`), actual = await read(file, 64 * 1024);
      if (actual.text !== JSON.stringify(record) + "\n") throw fail();
      receipts.push({ file, limit: 64 * 1024, checksum: actual.checksum, objectIdentity: actual.objectIdentity });
    }
    if (terminalActive) {
      if (!Value.Check(fileSchema, terminalActive)) throw fail();
      const file = path.join(location.active, `${input.serverId}.json`), actual = await read(file, 16 * 1024);
      if (actual.checksum !== terminalActive.checksum || actual.objectIdentity !== terminalActive.objectIdentity) throw fail();
      receipts.push({ file, limit: 16 * 1024, ...terminalActive });
    }
    if (terminalAdmission) {
      if (!Value.Check(fileSchema, terminalAdmission)) throw fail();
      const file = path.join(receiptDirectory, `${input.generationSettlement.stopOperationId}.generation-admission.json`);
      const actual = await read(file, 64 * 1024);
      if (actual.checksum !== terminalAdmission.checksum || actual.objectIdentity !== terminalAdmission.objectIdentity) throw fail();
      receipts.push({ file, limit: 64 * 1024, ...terminalAdmission });
    }
  }
  const close = () => {
    guard();
    fence([{ file: location.retained, limit: 1024 * 1024, ...beforeProof },
    { file: location.target, limit: 1024 * 1024, checksum: actual.checksum, objectIdentity: actual.objectIdentity },
    { file: location.intent, limit: 8192, checksum: saved.checksum, objectIdentity: saved.objectIdentity },
    { file: path.join(path.resolve(managerRoot), "operations", `${intent.stopOperationId}.generation-settlement.json`), limit: 8192, ...intent.settlement },
    { file: location.completion, limit: 4096, checksum: completed.checksum, objectIdentity: completed.objectIdentity }, ...receipts],
  [{ directory: location.catalog, identity: intent.directories.catalog }, { directory: location.active, identity: intent.directories.active },
    { directory: location.library, identity: intent.directories.library }, { directory: rootPath, identity: intent.directories.root },
    ...(receiptDirectoryIdentity ? [{ directory: receiptDirectory, identity: receiptDirectoryIdentity }] : [])],
    location.catalog, true, location.stage);
  };
  close();
  return { publicationVerified: true as const, intent: structuredClone(intent), close,
    catalog: { checksum: actual.checksum, objectIdentity: actual.objectIdentity },
    initialCatalog: structuredClone(completion.catalog),
    completion: { checksum: completed.checksum, objectIdentity: completed.objectIdentity } };
}

/** Dedicated instance lease/owner required. No startup replay, deletion or
 * rollback. Exact explicit continuation handles the two-rename gap. Unknown
 * combinations remain on disk and fail closed. Does not clear recovery. */
export async function publishGenerationSettlementCatalog<T extends SettlementPublicationCandidate>(managerRoot: string,
  rootPath: string, candidate: T, expectedBefore: Reference, authorize: () => undefined,
  verifyStopped: (phase: "before" | "retained" | "published") => Promise<void>) {
  const base = baseOf(candidate), executionId = base.generationGenesis.executionOperationId;
  const location = locations(managerRoot, base.serverId, executionId);
  const guard = () => { const result: unknown = authorize(); if (result !== undefined) { void Promise.resolve(result).catch(() => undefined); throw fail(); } };
  if (base.schemaVersion !== 8 || !Value.Check(uuid, base.catalogId) || !Value.Check(sha, base.rootIdentity) ||
      !Value.Check(uuid, base.generationSettlement.stopOperationId) || !Value.Check(fileSchema, expectedBefore) ||
      !Value.Check(fileSchema, { checksum: base.generationSettlement.checksum, objectIdentity: base.generationSettlement.objectIdentity }) ||
      Buffer.byteLength(JSON.stringify(base)) > 1024 * 1024 - 1024) throw fail();
  guard(); const directories = await boundaries(location, rootPath);
  if (directories.root !== base.rootIdentity) throw fail();
  let intent: Intent;
  if (!await exists(location.intent)) {
    if (await exists(location.stage) || await exists(location.retained) || await exists(location.completion)) throw fail();
    await verifyStopped("before"); guard();
    const original = await read(location.target, 1024 * 1024);
    if (!same({ checksum: original.checksum, objectIdentity: original.objectIdentity }, expectedBefore) ||
        JSON.parse(original.text).schemaVersion !== 7) throw fail();
    const stage = await open(location.stage, "wx", 0o600);
    try {
      const completion = await open(location.completion, "wx", 0o600);
      try { await completion.sync(); } finally { await completion.close(); }
      const objectIdentity = await generationReferenceObjectWitness(location.stage);
      intent = { schemaVersion: 1, phase: "generation-settlement-catalog-publication", serverId: base.serverId,
        executionOperationId: executionId, catalogId: base.catalogId, rootIdentity: base.rootIdentity,
        stopOperationId: base.generationSettlement.stopOperationId,
        settlement: { checksum: base.generationSettlement.checksum, objectIdentity: base.generationSettlement.objectIdentity },
        before: structuredClone(expectedBefore), candidateDigest: hash(JSON.stringify(base) + "\n"), afterObjectIdentity: objectIdentity,
        afterFileId: await fileId(location.stage), completionObjectIdentity: await generationReferenceObjectWitness(location.completion), directories };
      const handle = await open(location.intent, "wx", 0o600);
      try { await handle.writeFile(JSON.stringify(intent) + "\n"); await handle.sync(); } finally { await handle.close(); }
      await syncRestoreDirectory(location.active); guard();
      const publication = await read(location.intent, 8192);
      if (publication.text !== JSON.stringify(intent) + "\n") throw fail();
      const published = { ...base, generationSettlement: { ...base.generationSettlement,
        publication: { checksum: publication.checksum, objectIdentity: publication.objectIdentity } } };
      await stage.writeFile(JSON.stringify(published) + "\n"); await stage.sync();
    } finally { await stage.close(); }
    await syncRestoreDirectory(location.active);
  }
  const saved = await read(location.intent, 8192), parsed: unknown = JSON.parse(saved.text);
  if (!Value.Check(intentSchema, parsed) || saved.text !== JSON.stringify(parsed) + "\n") throw fail();
  intent = parsed;
  if (intent.serverId !== base.serverId || intent.executionOperationId !== executionId || intent.catalogId !== base.catalogId ||
      intent.rootIdentity !== base.rootIdentity || !same(intent.directories, directories) || !same(intent.before, expectedBefore) ||
      intent.stopOperationId !== base.generationSettlement.stopOperationId || intent.candidateDigest !== hash(JSON.stringify(base) + "\n") ||
      !same(intent.settlement, { checksum: base.generationSettlement.checksum, objectIdentity: base.generationSettlement.objectIdentity })) throw fail();
  const published = { ...base, generationSettlement: { ...base.generationSettlement,
    publication: { checksum: saved.checksum, objectIdentity: saved.objectIdentity } } };
  const text = JSON.stringify(published) + "\n";
  const directoryControls = [{ directory: location.catalog, identity: directories.catalog }, { directory: location.active, identity: directories.active },
    { directory: location.library, identity: directories.library }, { directory: rootPath, identity: directories.root }];
  const controls = (beforeFile: string) => [
    { file: beforeFile, limit: 1024 * 1024, ...expectedBefore },
    { file: location.stage, limit: 1024 * 1024, checksum: hash(text), objectIdentity: intent.afterObjectIdentity },
    { file: location.intent, limit: 8192, checksum: saved.checksum, objectIdentity: saved.objectIdentity },
    { file: path.join(path.resolve(managerRoot), "operations", `${intent.stopOperationId}.generation-settlement.json`), limit: 8192, ...intent.settlement }
  ];
  let targetExists = await exists(location.target), retainedExists = await exists(location.retained), stageExists = await exists(location.stage);
  if (targetExists && !retainedExists && stageExists) {
    await verifyStopped("before"); guard();
    const before = await read(location.target, 1024 * 1024), staged = await read(location.stage, 1024 * 1024);
    if (!same({ checksum: before.checksum, objectIdentity: before.objectIdentity }, expectedBefore) ||
        staged.text !== text || staged.objectIdentity !== intent.afterObjectIdentity ||
        !same(await boundaries(location, rootPath), directories) || await exists(location.retained)) throw fail();
    guard(); fence(controls(location.target), directoryControls, location.catalog, true, location.retained);
    await renameMaturityCatalog(location.target, location.retained);
    await syncRestoreDirectory(location.catalog); await syncRestoreDirectory(location.active);
    targetExists = false; retainedExists = true;
  }
  if (!targetExists && retainedExists && stageExists) {
    await verifyStopped("retained"); guard();
    const before = await read(location.retained, 1024 * 1024), staged = await read(location.stage, 1024 * 1024);
    if (!same({ checksum: before.checksum, objectIdentity: before.objectIdentity }, expectedBefore) || staged.text !== text ||
        staged.objectIdentity !== intent.afterObjectIdentity || !same(await boundaries(location, rootPath), directories) ||
        await exists(location.target)) throw fail();
    guard(); fence(controls(location.retained), directoryControls, location.catalog, false, location.target);
    await renameMaturityCatalog(location.stage, location.target);
    await syncRestoreDirectory(location.catalog); await syncRestoreDirectory(location.active);
    targetExists = true; stageExists = false;
  }
  if (!targetExists || !retainedExists || stageExists) throw fail();
  await verifyStopped("published"); guard();
  const target = await read(location.target, 1024 * 1024);
  if (target.text !== text || await fileId(location.target) !== intent.afterFileId) throw fail();
  const completed = await read(location.completion, 4096);
  if (completed.objectIdentity !== intent.completionObjectIdentity) throw fail();
  const completion = { schemaVersion: 1, phase: "generation-settlement-catalog-complete", intent: {
    checksum: saved.checksum, objectIdentity: saved.objectIdentity },
    catalog: { checksum: target.checksum, objectIdentity: target.objectIdentity }, fileId: intent.afterFileId };
  const completionText = JSON.stringify(completion) + "\n";
  if (completed.text === "") {
    guard();
    fence([{ file: location.retained, limit: 1024 * 1024, ...expectedBefore },
      { file: location.target, limit: 1024 * 1024, checksum: target.checksum, objectIdentity: target.objectIdentity },
      { file: location.intent, limit: 8192, checksum: saved.checksum, objectIdentity: saved.objectIdentity },
      { file: path.join(path.resolve(managerRoot), "operations", `${intent.stopOperationId}.generation-settlement.json`), limit: 8192, ...intent.settlement },
      { file: location.completion, limit: 4096, checksum: hash(""), objectIdentity: intent.completionObjectIdentity }],
    directoryControls, location.catalog, true, location.stage, fd => {
      const bytes = Buffer.from(completionText);
      try { let offset = 0; while (offset < bytes.length) {
        const count = writeSync(fd, bytes, offset, bytes.length - offset, offset); if (!count) throw fail(); offset += count;
      } fsyncSync(fd); } finally { bytes.fill(0); }
    });
    await syncRestoreDirectory(location.active);
  } else if (completed.text !== completionText) throw fail();
  await verifyStopped("published"); guard();
  await inspectGenerationSettlementPublication(managerRoot, rootPath, published, base, expectedBefore, authorize);
  return published;
}
