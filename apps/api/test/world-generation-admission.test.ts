import { randomUUID } from "node:crypto";
import { mkdtemp, readFile, rename, rm, writeFile } from "node:fs/promises";
import { tmpdir } from "node:os";
import path from "node:path";
import { afterEach, expect, it, vi } from "vitest";
import { JsonOperationStore } from "../src/services/operation-store.js";
import { validWorldGenerationAdmissionInput, type WorldGenerationAdmissionInput } from "../src/services/world-generation-admission.js";

const roots: string[] = [];
afterEach(async () => { vi.restoreAllMocks(); for (const root of roots.splice(0)) await rm(root, { recursive: true, force: true }); });
function value(): WorldGenerationAdmissionInput {
  const ids = [randomUUID(), randomUUID(), randomUUID(), randomUUID()] as const;
  const ref = { checksum: "a".repeat(64), objectIdentity: "b".repeat(64) };
  return { schemaVersion: 1, phase: "generation-management-admitted", serverId: "test", worldId: `worldv2-${randomUUID()}`,
    catalogId: randomUUID(), rootIdentity: "c".repeat(64), registeredExecutionDigest: "d".repeat(64), guardBackupId: randomUUID(),
    preparationOperationId: ids[0], executionOperationId: ids[1], startOperationId: ids[2], stopOperationId: ids[3],
    settlement: { ...ref }, catalog: { ...ref }, publication: { ...ref }, completion: { ...ref }, genesis: { ...ref }, activeSlot: { ...ref },
    rawRecords: ids.map(operationId => ({ operationId, digest: "e".repeat(64) })) as WorldGenerationAdmissionInput["rawRecords"] };
}
async function fixture() {
  const root = await mkdtemp(path.join(tmpdir(), "lt-generation-admission-")); roots.push(root);
  const store = new JsonOperationStore(root); await store.initialize();
  const admission = value(), file = path.join(root, "operations", `${admission.stopOperationId}.generation-admission.json`);
  return { root, store, admission, file };
}
it("persists a canonical write-once admission independently of raw operation records", async () => {
  const f = await fixture(); await f.store.createWorldGenerationAdmission(f.admission);
  expect(await new JsonOperationStore(f.root).readWorldGenerationAdmission(f.admission.stopOperationId))
    .toEqual({ ...f.admission, objectIdentity: expect.stringMatching(/^[0-9a-f]{64}$/u) });
  expect(await f.store.list()).toEqual([]);
  const before = await readFile(f.file);
  await expect(f.store.createWorldGenerationAdmission({ ...f.admission, worldId: `worldv2-${randomUUID()}` })).rejects.toMatchObject({ code: "EEXIST" });
  expect(await readFile(f.file)).toEqual(before);
});
it.each(["extra", "duplicate-id", "wrong-order", "missing-reference", "bad-digest"])("rejects invalid admission %s without creating a record", async scenario => {
  const f = await fixture(), record = structuredClone(f.admission);
  if (scenario === "extra") Object.assign(record, { path: "untrusted" });
  if (scenario === "duplicate-id") record.executionOperationId = record.preparationOperationId;
  if (scenario === "wrong-order") record.rawRecords.reverse();
  if (scenario === "missing-reference") Object.assign(record, { publication: undefined });
  if (scenario === "bad-digest") record.rawRecords[0].digest = "unknown";
  expect(validWorldGenerationAdmissionInput(record)).toBe(false);
  await expect(f.store.createWorldGenerationAdmission(record)).rejects.toThrow();
  await expect(readFile(f.file)).rejects.toMatchObject({ code: "ENOENT" });
});
it.each(["partial", "wrong-stop", "duplicate-json", "noncanonical"])("preserves and refuses unknown admission bytes: %s", async scenario => {
  const f = await fixture();
  await f.store.createWorldGenerationAdmission(f.admission);
  const complete = await f.store.readWorldGenerationAdmission(f.admission.stopOperationId);
  if (scenario === "wrong-stop") { complete.stopOperationId = randomUUID(); complete.rawRecords[3].operationId = complete.stopOperationId; }
  const text = scenario === "partial" ? "{partial" : scenario === "wrong-stop" ? JSON.stringify(complete) + "\n" :
    scenario === "duplicate-json" ? '{"schemaVersion":0,' + JSON.stringify(complete).slice(1) + "\n" : JSON.stringify(complete, null, 2);
  await writeFile(f.file, text);
  await expect(f.store.readWorldGenerationAdmission(f.admission.stopOperationId)).rejects.toThrow();
  await expect(f.store.createWorldGenerationAdmission(f.admission)).rejects.toMatchObject({ code: "EEXIST" });
  expect(await readFile(f.file, "utf8")).toBe(text);
});
it("retains a completed record when readback cannot confirm its value", async () => {
  const f = await fixture(), read = f.store.readWorldGenerationAdmission.bind(f.store);
  vi.spyOn(f.store, "readWorldGenerationAdmission").mockImplementationOnce(async id => ({ ...await read(id), worldId: `worldv2-${randomUUID()}` }));
  await expect(f.store.createWorldGenerationAdmission(f.admission)).rejects.toThrow("readback changed");
  expect(await read(f.admission.stopOperationId)).toEqual({ ...f.admission, objectIdentity: expect.stringMatching(/^[0-9a-f]{64}$/u) });
});
it("rejects a same-byte admission rebound to another inode", async () => {
  const f = await fixture(); await f.store.createWorldGenerationAdmission(f.admission);
  const before = await readFile(f.file); await rename(f.file, path.join(f.root, "retained-original-admission.json"));
  await writeFile(f.file, before);
  await expect(f.store.readWorldGenerationAdmission(f.admission.stopOperationId)).rejects.toThrow();
  expect(await readFile(f.file)).toEqual(before);
});
