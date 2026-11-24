import { createHash, randomUUID } from "node:crypto";
import { mkdir, mkdtemp, readFile, rename, rm, writeFile } from "node:fs/promises";
import { tmpdir } from "node:os";
import path from "node:path";
import { afterEach, describe, expect, it, vi } from "vitest";
import { backupDirectoryIdentity } from "../src/services/backup-identity.js";
import { generationReferenceObjectWitness } from "../src/services/world-generation-genesis-reference.js";
import { inspectGenerationSettlementPublication, publishGenerationSettlementCatalog } from "../src/services/world-generation-settlement-publication.js";
import * as io from "../src/services/world-generation-maturity-io.js";
import * as privateFiles from "../src/services/properties-private-file.js";

const roots: string[] = [];
const checksum = (value: Buffer | string) => createHash("sha256").update(value).digest("hex");
afterEach(async () => { vi.restoreAllMocks(); for (const root of roots.splice(0)) await rm(root, { recursive: true, force: true }); });
async function fixture() {
  const root = await mkdtemp(path.join(tmpdir(), "lt-settled-publication-")); roots.push(root);
  const manager = path.join(root, "manager"), server = path.join(root, "server"), active = path.join(manager, "active-worlds");
  const catalog = path.join(manager, "world-library", "test"), operations = path.join(manager, "operations");
  await mkdir(active, { recursive: true }); await mkdir(catalog, { recursive: true }); await mkdir(operations); await mkdir(server);
  const executionId = randomUUID(), stopId = randomUUID(), catalogId = randomUUID(), target = path.join(catalog, "state.json");
  // IO-only fixture; it does NOT represent verified Minecraft/receipt evidence.
  const seven = { schemaVersion: 7, serverId: "test", catalogId, rootIdentity: await backupDirectoryIdentity(server),
    generationGenesis: { executionOperationId: executionId }, entries: [] };
  await writeFile(target, JSON.stringify(seven) + "\n");
  const before = { checksum: checksum(await readFile(target)), objectIdentity: await generationReferenceObjectWitness(target) };
  const receipt = path.join(operations, `${stopId}.generation-settlement.json`); await writeFile(receipt, "{}\n");
  const candidate = { ...seven, schemaVersion: 8 as const, generationSettlement: { stopOperationId: stopId,
    checksum: checksum(await readFile(receipt)), objectIdentity: await generationReferenceObjectWitness(receipt) } };
  const prefix = path.join(active, `test.${executionId}.generation-settlement`), retained = path.join(active, `test.${executionId}.generation-settled-before.json`);
  return { manager, server, target, receipt, before, candidate, retained, stage: prefix + ".tmp", intent: prefix + ".json", completion: prefix + ".completion.json" };
}
describe("dedicated schema8 publication IO", () => {
  it("preserves before7 and binds post-rename NTFS identity without weakening the global witness", async () => {
    const f = await fixture(), original = await readFile(f.target);
    const result = await publishGenerationSettlementCatalog(f.manager, f.server, f.candidate, f.before, () => undefined, async () => {});
    expect(await readFile(f.retained)).toEqual(original);
    expect(await generationReferenceObjectWitness(f.retained)).toBe(f.before.objectIdentity);
    const completion = JSON.parse(await readFile(f.completion, "utf8"));
    expect(completion.catalog.objectIdentity).toBe(await generationReferenceObjectWitness(f.target));
    await expect(inspectGenerationSettlementPublication(f.manager, f.server, result, f.candidate, f.before, () => undefined)).resolves.toMatchObject({ publicationVerified: true });
    await rename(f.target, f.target + ".retained"); await writeFile(f.target, JSON.stringify(result) + "\n");
    await expect(inspectGenerationSettlementPublication(f.manager, f.server, result, f.candidate, f.before, () => undefined)).rejects.toThrow();
  });
  it("explicitly continues the same two-rename gap, with no missing-file repair or source overwrite", async () => {
    const f = await fixture(), renameOriginal = io.renameMaturityCatalog;
    let count = 0;
    const failure = vi.spyOn(io, "renameMaturityCatalog").mockImplementation(async (source, target) => {
      if (++count === 2) throw new Error("injected-second-rename");
      await renameOriginal(source, target);
    });
    await expect(publishGenerationSettlementCatalog(f.manager, f.server, f.candidate, f.before, () => undefined, async () => {}))
      .rejects.toThrow("injected-second-rename");
    expect(await readFile(f.stage, "utf8")).toContain('"schemaVersion":8');
    await expect(readFile(f.target)).rejects.toMatchObject({ code: "ENOENT" });
    expect(await generationReferenceObjectWitness(f.retained)).toBe(f.before.objectIdentity);
    failure.mockRestore();
    await expect(publishGenerationSettlementCatalog(f.manager, f.server, f.candidate, f.before, () => undefined, async () => {})).resolves.toMatchObject({ schemaVersion: 8 });
  });
  it.each(["empty", "partial", "replaced"])("keeps the gate on %s completion evidence", async scenario => {
    const f = await fixture(); let interrupted = false;
    await expect(publishGenerationSettlementCatalog(f.manager, f.server, f.candidate, f.before, () => undefined, async phase => {
      if (phase !== "published" || interrupted) return;
      interrupted = true;
      if (scenario === "partial") await writeFile(f.completion, "{\"schemaVersion\":");
      if (scenario === "replaced") { await rename(f.completion, f.completion + ".retained"); await writeFile(f.completion, ""); }
      throw new Error("injected-completion-interruption");
    })).rejects.toThrow("injected-completion-interruption");
    const current = JSON.parse(await readFile(f.target, "utf8"));
    await expect(inspectGenerationSettlementPublication(f.manager, f.server, current, f.candidate, f.before, () => undefined)).rejects.toThrow();
    const retry = publishGenerationSettlementCatalog(f.manager, f.server, f.candidate, f.before, () => undefined, async () => {});
    if (scenario === "empty") await expect(retry).resolves.toMatchObject({ schemaVersion: 8 });
    else {
      await expect(retry).rejects.toThrow();
      expect(await readFile(f.completion, "utf8")).toBe(scenario === "partial" ? "{\"schemaVersion\":" : "");
    }
  });
  it("rechecks certificate drift in the final fence before the first rename", async () => {
    const f = await fixture(), original = await readFile(f.target); let before = 0;
    await expect(publishGenerationSettlementCatalog(f.manager, f.server, f.candidate, f.before, () => undefined, async phase => {
      if (phase === "before" && ++before === 2) await writeFile(f.receipt, "{\"changed\":true}\n");
    })).rejects.toThrow();
    expect(await readFile(f.target)).toEqual(original);
    await expect(readFile(f.retained)).rejects.toMatchObject({ code: "ENOENT" });
    expect(await readFile(f.stage, "utf8")).toContain('"schemaVersion":8');
  });
  it.each(["completion", "retained"] as const)("rejects %s drift during the final intent read", async field => {
    const f = await fixture();
    const current = await publishGenerationSettlementCatalog(f.manager, f.server, f.candidate, f.before, () => undefined, async () => {});
    const original = privateFiles.readPrivatePropertiesFile; let reads = 0, changed = false;
    vi.spyOn(privateFiles, "readPrivatePropertiesFile").mockImplementation(async (...args) => {
      const saved = await original(...args);
      if (args[0] === f.intent && ++reads === 2) { await writeFile(f[field], "late-drift"); changed = true; }
      return saved;
    });
    await expect(inspectGenerationSettlementPublication(f.manager, f.server, current, f.candidate, f.before, () => undefined)).rejects.toThrow();
    expect(changed).toBe(true); expect(await readFile(f[field], "utf8")).toBe("late-drift");
  });
});
