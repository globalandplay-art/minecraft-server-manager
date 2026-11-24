import { randomUUID } from "node:crypto";
import { mkdir, mkdtemp, readFile, rename, rm, writeFile } from "node:fs/promises";
import path from "node:path";
import { tmpdir } from "node:os";
import { afterEach, expect, it } from "vitest";
import { GenerationReadSnapshot } from "../src/services/world-generation-read-snapshot.js";
import { readPrivatePropertiesFile } from "../src/services/properties-private-file.js";
import { backupDirectoryIdentity } from "../src/services/backup-identity.js";

const roots: string[] = [];
afterEach(async () => { for (const root of roots.splice(0)) await rm(root, { recursive: true, force: true }); });
async function fixture() {
  const root = await mkdtemp(path.join(tmpdir(), "lt-generation-read-cycle-")); roots.push(root);
  await mkdir(path.join(root, "active-worlds"));
  const file = path.join(root, "active-worlds", "test.json"); await writeFile(file, '{"state":"active"}\n');
  return { root, file, snapshot: new GenerationReadSnapshot(root, "test", randomUUID()) };
}
it("pins both files for more than 32 committed switches and detects late receipt drift", async () => {
  const { root, snapshot } = await fixture();
  await mkdir(path.join(root, "operations"));
  await mkdir(path.join(root, "transactions"));
  let lastReceipt: string | undefined;
  try {
    for (let index = 0; index < 33; index++) {
      const operationId = randomUUID(), transactionId = randomUUID();
      lastReceipt = path.join(root, "operations", `${operationId}.json`);
      await writeFile(lastReceipt, '{"state":"running"}\n');
      await writeFile(path.join(root, "transactions", `test.${transactionId}.json`), '{"state":"committed"}\n');
      (await snapshot.pinSuccessorRecord("operation", operationId, readPrivatePropertiesFile)).bytes.fill(0);
      (await snapshot.pinSuccessorRecord("transaction", transactionId, readPrivatePropertiesFile)).bytes.fill(0);
    }
    snapshot.close();
    await writeFile(lastReceipt!, '{"state":"changed"}\n');
    expect(() => snapshot.close()).toThrow(expect.objectContaining({ code: "RECOVERY_REQUIRED" }));
  } finally { snapshot.dispose(); }
});
it("shares validated metadata copies for one cycle and closes against fresh bytes", async () => {
  const f = await fixture();
  try {
    await f.snapshot.run(async () => {
      const first = await readPrivatePropertiesFile(f.file); first.bytes.fill(0);
      const second = await readPrivatePropertiesFile(f.file);
      expect(second.bytes.toString()).toBe('{"state":"active"}\n'); second.bytes.fill(0);
    });
    expect(f.snapshot.misses).toBe(1); expect(f.snapshot.hits).toBe(1); f.snapshot.close();
  } finally { f.snapshot.dispose(); }
});
it.each(["modify", "rebind"])("rejects metadata %s at the final fresh identity fence", async scenario => {
  const f = await fixture();
  try {
    await f.snapshot.run(async () => { (await readPrivatePropertiesFile(f.file)).bytes.fill(0); });
    if (scenario === "rebind") { const bytes = await readFile(f.file); await rename(f.file, path.join(f.root, "original.json")); await writeFile(f.file, bytes); }
    else await writeFile(f.file, '{"state":"changed"}\n');
    expect(() => f.snapshot.close()).toThrow(expect.objectContaining({ code: "RECOVERY_REQUIRED" }));
  } finally { f.snapshot.dispose(); }
});
it("never shares mutable world data or another instance's metadata", async () => {
  const f = await fixture(), world = path.join(f.root, "server.properties"), other = path.join(f.root, "active-worlds", "other.json");
  await writeFile(world, "level-name=world\n"); await writeFile(other, "old");
  try {
    await f.snapshot.run(async () => {
      (await readPrivatePropertiesFile(world)).bytes.fill(0); (await readPrivatePropertiesFile(other)).bytes.fill(0);
      await writeFile(world, "level-name=new\n"); await writeFile(other, "new");
      const current = await readPrivatePropertiesFile(world), instance = await readPrivatePropertiesFile(other);
      expect(current.bytes.toString()).toBe("level-name=new\n"); expect(instance.bytes.toString()).toBe("new");
      current.bytes.fill(0); instance.bytes.fill(0);
    });
    expect(f.snapshot.hits).toBe(0); expect(f.snapshot.misses).toBe(0); f.snapshot.close();
  } finally { f.snapshot.dispose(); }
});
it("does not retain or reuse a previous cycle after disposal", async () => {
  const f = await fixture();
  await f.snapshot.run(async () => { (await readPrivatePropertiesFile(f.file)).bytes.fill(0); });
  f.snapshot.dispose(); await writeFile(f.file, "new-cycle");
  const next = new GenerationReadSnapshot(f.root, "test", randomUUID());
  try {
    await next.run(async () => { const value = await readPrivatePropertiesFile(f.file); expect(value.bytes.toString()).toBe("new-cycle"); value.bytes.fill(0); });
    next.close(); expect(next.hits).toBe(0); expect(next.misses).toBe(1);
    expect(() => f.snapshot.close()).toThrow();
  } finally { next.dispose(); }
});
it.each(["file", "directory"])("closes mutable current-world %s witnesses without caching their contents", async scenario => {
  const f = await fixture(), directory = path.join(f.root, "world"); await mkdir(directory);
  const file = path.join(directory, "level.dat"); await writeFile(file, "current-world");
  const expected = await readPrivatePropertiesFile(file); expected.bytes.fill(0);
  try {
    await f.snapshot.pinCurrentFile(file, 1024, expected, () => readPrivatePropertiesFile(file, 1024));
    await f.snapshot.pinCurrentDirectory(directory, await backupDirectoryIdentity(directory));
    f.snapshot.close();
    expect(f.snapshot.hits).toBe(0); expect(f.snapshot.misses).toBe(0);
    if (scenario === "file") await writeFile(file, "different-world");
    else { await rename(directory, path.join(f.root, "retained-world")); await mkdir(directory); await writeFile(file, "current-world"); }
    expect(() => f.snapshot.close()).toThrow(expect.objectContaining({ code: "RECOVERY_REQUIRED" }));
  } finally { f.snapshot.dispose(); }
});
