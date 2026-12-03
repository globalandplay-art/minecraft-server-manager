import { link, mkdir, mkdtemp, open, readFile, readdir, rename, rm, symlink, writeFile } from "node:fs/promises";
import { tmpdir } from "node:os";
import path from "node:path";
import { Readable } from "node:stream";
import { gzipSync } from "node:zlib";
import fastify from "fastify";
import { afterEach, describe, expect, it, vi } from "vitest";
import type { LocalMinecraftServerAdapter } from "../src/adapters/contract.js";
import { AdapterRegistry } from "../src/adapters/registry.js";
import { systemClock } from "../src/clock.js";
import { errorResponse, installLocalRequestGuard } from "../src/infra/http.js";
import { DomainError } from "../src/services/domain-errors.js";
import { registerWorldImportUploadRoutes } from "../src/routes/world-import-uploads.js";
import { OperationService } from "../src/services/operation-service.js";
import { MemoryOperationStore } from "../src/services/operation-store.js";
import { WorldImportUploadService } from "../src/services/world-import-upload-service.js";
import { TransactionJournalStore } from "../src/services/transaction-journal.js";
import { randomUUID } from "node:crypto";
import { WORLD_IMPORT_ARCHIVE_LIMITS } from "../src/services/world-import-archive.js";
import { copyRestoreTreeToStaging, inventoryRestoreTree } from "../src/services/restore-files.js";

const roots: string[] = [];
afterEach(async () => { for (const root of roots.splice(0)) await rm(root, { recursive: true, force: true }); });
function text(value: string) { const bytes = Buffer.from(value), length = Buffer.alloc(2); length.writeUInt16BE(bytes.length); return Buffer.concat([length, bytes]); }
function level() {
  return gzipSync(Buffer.concat([Buffer.from([10]), text(""), Buffer.from([10]), text("Data"), Buffer.from([10]), text("Version"), Buffer.from([8]), text("Name"), text("26.3"), Buffer.from([0,0,0])]));
}
function zip() {
  const data = level();
  let crc = 0xffffffff;
  for (const byte of data) { crc ^= byte; for (let bit = 0; bit < 8; bit++) crc = (crc & 1) ? (crc >>> 1) ^ 0xedb88320 : crc >>> 1; }
  crc = (crc ^ 0xffffffff) >>> 0;
  const name = Buffer.from("level.dat"), local = Buffer.alloc(30), central = Buffer.alloc(46), end = Buffer.alloc(22);
  local.writeUInt32LE(0x04034b50); local.writeUInt16LE(20,4); local.writeUInt32LE(crc,14); local.writeUInt32LE(data.length,18); local.writeUInt32LE(data.length,22); local.writeUInt16LE(name.length,26);
  central.writeUInt32LE(0x02014b50); central.writeUInt16LE(20,4); central.writeUInt16LE(20,6); central.writeUInt32LE(crc,16); central.writeUInt32LE(data.length,20); central.writeUInt32LE(data.length,24); central.writeUInt16LE(name.length,28);
  end.writeUInt32LE(0x06054b50); end.writeUInt16LE(1,8); end.writeUInt16LE(1,10); end.writeUInt32LE(central.length + name.length,12); end.writeUInt32LE(local.length + name.length + data.length,16);
  return Buffer.concat([local,name,data,central,name,end]);
}
async function fixture() {
  const root = await mkdtemp(path.join(tmpdir(), "mcsm-upload-")); roots.push(root);
  const manager = path.join(root,"private"), server = path.join(root,"server");
  await mkdir(manager); await mkdir(server); await mkdir(path.join(server,"world"));
  await writeFile(path.join(server,"world","sentinel"), "original");
  await writeFile(path.join(server,"server.properties"), "rcon.password=never-public");
  const state = { state: "stopped", ownership: "none", recoveryRequired: false };
  const adapter = { serverId: "test", mode: "local", plan: { rootPath: server, serverInfo: { type: "vanilla" } },
    getStatus: async () => state, getServerInfo: async () => ({ minecraftVersion: "26.3" }) } as unknown as LocalMinecraftServerAdapter;
  const operations = new OperationService(new MemoryOperationStore(), systemClock); await operations.initialize();
  const service = new WorldImportUploadService(new AdapterRegistry([adapter]), operations, manager);
  return { root, manager, server, state, adapter, operations, service };
}
async function lifecycleFixture(inject?: (point: string) => Promise<void>, automatic = false) {
  const f = await fixture(), journal = new TransactionJournalStore(f.manager);
  await journal.initialize();
  let time = Date.parse("2026-10-04T00:00:00Z");
  const clock = { now:() => new Date(time) };
  const registry = new AdapterRegistry([f.adapter]);
  const service = new WorldImportUploadService(registry,f.operations,f.manager,inject,journal,clock,automatic);
  return { ...f,service,journal,clock,registry,advance:(days: number) => { time += days * 86400000; } };
}
it("validates a backup above the ZIP staging limit after Manager reconstruction", async () => {
  const f = await fixture();
  const backupSource = { engine: "legacy", backupId: randomUUID() } as const;
  const uploaded = await f.service.stageRestoredWorld("test", async () => async target => {
    await mkdir(path.join(target, "region"), { recursive: true });
    await writeFile(path.join(target, "level.dat"), level());
    for (let index = 0; index < 5; index++) {
      const file = await open(path.join(target, "region", `r.${index}.0.mca`), "wx");
      try { await file.truncate(103 * 1024 ** 2); } finally { await file.close(); }
    }
  }, backupSource);
  expect(uploaded.sizeBytes).toBeGreaterThan(WORLD_IMPORT_ARCHIVE_LIMITS.expandedBytes);
  const reopened = new WorldImportUploadService(new AdapterRegistry([f.adapter]), f.operations, f.manager);
  expect((await reopened.list("test")).items).toMatchObject([{ id: uploaded.id, backupSource }]);
  const source = await reopened.withLease(() => reopened.validatedSource("test", uploaded.id));
  expect(source).toMatchObject({ sizeBytes: uploaded.sizeBytes, checksumSha256: uploaded.checksumSha256 });
});

it("shows the exact restic source only in the owning instance with verified directory identity", async () => {
  const f = await fixture();
  const backupSource = { engine: "restic", worldId: `worldv2-${randomUUID()}`, snapshotId: "a".repeat(64) } as const;
  const uploaded = await f.service.stageRestoredWorld("test", async () => async target => {
    await mkdir(target);
    await writeFile(path.join(target, "level.dat"), level());
  }, backupSource);
  const otherRoot = path.join(f.root, "other");
  await mkdir(otherRoot);
  const other = { ...f.adapter, serverId: "other", plan: { ...f.adapter.plan, rootPath: otherRoot } };
  const reopened = new WorldImportUploadService(new AdapterRegistry([f.adapter, other]), f.operations, f.manager);
  expect((await reopened.list("test")).items).toMatchObject([{ id: uploaded.id, backupSource }]);
  expect((await reopened.list("other")).items).toEqual([]);
  const rebound = new WorldImportUploadService(new AdapterRegistry([{ ...other, serverId: "test" }]), f.operations, f.manager);
  const [unverified] = (await rebound.list("test")).items;
  expect(unverified?.state).toBe("identity-unverified");
  expect(unverified?.backupSource).toBeUndefined();
});

it("rejects a staged legacy copy changed before the receiving service verifies it", async () => {
  const f = await fixture(), source = path.join(f.root, "backup");
  await mkdir(path.join(source, "region"), { recursive: true });
  await writeFile(path.join(source, "level.dat"), level());
  const region = path.join("region", "r.0.0.mca");
  await writeFile(path.join(source, region), "original");
  const files = await inventoryRestoreTree(source);
  let staging: string | undefined;
  await expect(f.service.stageRestoredWorld("test", async () => async target => {
    staging = path.dirname(target);
    await copyRestoreTreeToStaging(source, target, files);
    await writeFile(path.join(target, region), "modified");
    return files;
  }, { engine: "legacy", backupId: randomUUID() })).rejects.toMatchObject({ code: "RESTORE_LAYOUT_UNSAFE" });
  expect(JSON.parse(await readFile(path.join(staging!, "lifecycle.json"), "utf8")).state).toBe("failed");
  await expect(readFile(path.join(staging!, "validated.json"))).rejects.toMatchObject({ code: "ENOENT" });
  expect(await readFile(path.join(source, region), "utf8")).toBe("original");
});

async function replacementReference(f: Awaited<ReturnType<typeof lifecycleFixture>>, uploadId: string, serverId = "test") {
  const operationId = randomUUID(), guardBackupId = randomUUID(), worldId = `worldv2-${randomUUID()}`, workspaceName = `.manager-world-replace-${operationId}`;
  return f.journal.createIntent({ operationId, serverId, kind: "world-replace", scope: "world-set", resourceId: worldId,
    allowStop: false, originalState: "stopped", createdAt: f.clock.now().toISOString(),
    paths: [{ role: "source", namespace: "server", relativePath: "world" }, { role: "target", namespace: "server", relativePath: "world" },
      { role: "staging", namespace: "server", relativePath: workspaceName }, { role: "archive", namespace: "server", relativePath: `${workspaceName}/previous-world` },
      { role: "rollback", namespace: "manager", relativePath: `backups/${serverId}/${guardBackupId}` }],
    worldReplacement: { rootIdentity: "1".repeat(64), catalogId: randomUUID(), worldId, previousWorldId: `worldv2-${randomUUID()}`,
      levelName: "world", confirmationName: "world", libraryRevision: "2".repeat(64), currentWorldRevision: "3".repeat(64), currentContentChecksum: "4".repeat(64),
      currentDirectoryIdentity: "5".repeat(64), currentObjectIdentity: "6".repeat(64), propertiesRevision: "7".repeat(64), propertiesChecksum: "8".repeat(64),
      uploadId, uploadRevision: "9".repeat(64), importedChecksum: "a".repeat(64), minecraftVersion: "26.3", guardBackupId, sequence: 1,
      predecessorTransactionId: null, workspaceName } });
}
describe("replacement uploads retain journal ownership without a consumed marker", () => {
  it.each(["committed", "rolled-back"] as const)("canonicalizes uppercase upload references in %s evidence", async state => {
    const f = await lifecycleFixture(), uploaded = await f.service.upload("test", "source.zip", Readable.from([zip()]));
    const source = await f.service.withLease(() => f.service.validatedSource("test", uploaded.id));
    const record = await replacementReference(f, uploaded.id.toUpperCase());
    await f.journal.setState("test", record.transactionId, state, f.clock.now().toISOString());
    await expect(f.service.withLease(() => f.service.validatedSource("test", uploaded.id, source.revision, randomUUID())))
      .rejects.toMatchObject({ code: "IMPORT_STAGING_UNSAFE" });
    const item = (await f.service.list("test")).items[0]!;
    expect(item).toMatchObject({ state: "consumed", discardAllowed: false });
    f.advance(10); await f.service.cleanupExpired("test");
    await expect(f.service.discard("test", uploaded.id, { confirmUploadId: uploaded.id, revision: item.revision }))
      .rejects.toMatchObject({ code: "IMPORT_STAGING_UNSAFE" });
    expect(await readFile(path.join(source.directory, "upload.zip"))).toEqual(zip());
  });
  it.each(["active", "committed", "rolled-back", "recovery-required"] as const)("retains source with a %s replacement journal", async state => {
    const f = await lifecycleFixture(), uploaded = await f.service.upload("test", "source.zip", Readable.from([zip()]));
    const source = await f.service.withLease(() => f.service.validatedSource("test", uploaded.id));
    const record = await replacementReference(f, uploaded.id);
    if (state !== "active") await f.journal.setState("test", record.transactionId, state, f.clock.now().toISOString());
    const bytes = await readFile(path.join(source.directory, "world", "level.dat"));
    await expect(f.service.withLease(() => f.service.validatedSource("test", uploaded.id, source.revision, randomUUID())))
      .rejects.toMatchObject({ code: "IMPORT_STAGING_UNSAFE" });
    await expect(f.service.withLease(() => f.service.validatedSource("test", uploaded.id, source.revision, record.intent.operationId)))
      .resolves.toMatchObject({ revision: source.revision });
    const item = (await f.service.list("test")).items[0]!;
    expect(item).toMatchObject({ state: "consumed", discardAllowed: false });
    f.advance(10); await f.service.cleanupExpired("test");
    await expect(f.service.discard("test", uploaded.id, { confirmUploadId: uploaded.id, revision: item.revision }))
      .rejects.toMatchObject({ code: "IMPORT_STAGING_UNSAFE" });
    expect(await readFile(path.join(source.directory, "world", "level.dat"))).toEqual(bytes);
  });
  it.each(["other-instance", "ambiguous"])("rejects %s journal ownership without deleting the source", async problem => {
    const f = await lifecycleFixture(), uploaded = await f.service.upload("test", "source.zip", Readable.from([zip()]));
    const source = await f.service.withLease(() => f.service.validatedSource("test", uploaded.id));
    const record = await replacementReference(f, uploaded.id, problem === "other-instance" ? "other" : "test");
    if (problem === "ambiguous") await replacementReference(f, uploaded.id);
    await expect(f.service.withLease(() => f.service.validatedSource("test", uploaded.id, source.revision, record.intent.operationId)))
      .rejects.toMatchObject({ code: "IMPORT_STAGING_UNSAFE" });
    expect(await readFile(path.join(source.directory, "upload.zip"))).toEqual(zip());
  });
});
describe("staging expiry is not deletion authority",() => {
  it.each(["root-replaced","junction","hardlink"])("retains expired %s without deleting external data",async (kind) => {
    const f = await lifecycleFixture(),uploaded = await f.service.upload("test","ok.zip",Readable.from([zip()]));f.advance(10);
    const artifact = path.join(f.manager,"world-imports",uploaded.id),outside = path.join(f.root,"outside");
    await mkdir(outside);await writeFile(path.join(outside,"sentinel"),"preserve");
    if (kind === "root-replaced") { await rename(f.server,f.server + "-old");await mkdir(f.server); }
    if (kind === "junction") await symlink(outside,path.join(artifact,"linked"),process.platform === "win32" ? "junction" : "dir");
    if (kind === "hardlink") await link(path.join(outside,"sentinel"),path.join(artifact,"linked"));
    expect((await f.service.cleanupExpired("test")).removed).toEqual([]);
    expect(await readFile(path.join(artifact,"upload.zip"))).toEqual(zip());
    expect(await readFile(path.join(outside,"sentinel"),"utf8")).toBe("preserve");
  });
  it.each(["consumed","lifecycle","runtime"])("rechecks %s after enumeration before the first unlink",async (change) => {
    const f = await lifecycleFixture();const uploaded = await f.service.upload("test","ok.zip",Readable.from([zip()]));f.advance(10);
    const directory = path.join(f.manager,"world-imports",uploaded.id);
    const changed = new WorldImportUploadService(f.registry,f.operations,f.manager,async (point) => {
      if (point !== "cleanup-before-delete") return;
      if (change === "consumed") await writeFile(path.join(directory,"consumed.json"),"{}");
      else if (change === "runtime") { f.state.state = "running";f.state.ownership = "external"; }
      else { const marker = path.join(directory,"lifecycle.json"),value = JSON.parse(await readFile(marker,"utf8"));value.createdAt = "2099-01-01T00:00:00Z";await writeFile(marker,JSON.stringify(value)); }
    },f.journal,f.clock);
    expect((await changed.cleanupExpired("test")).removed).toEqual([]);
    expect(await readFile(path.join(directory,"upload.zip"))).toEqual(zip());
    await expect(readFile(path.join(f.manager,"world-import-discard-owners",uploaded.id + ".json"))).rejects.toMatchObject({ code:"ENOENT" });
  });
  it("retains abandoned receiving uploads after recreation until their verified expiry",async () => {
    const f = await lifecycleFixture(),uploaded = await f.service.upload("test","ok.zip",Readable.from([zip()]));
    const directory = path.join(f.manager,"world-imports",uploaded.id),marker = path.join(directory,"lifecycle.json");
    const value = JSON.parse(await readFile(marker,"utf8"));value.state = "receiving";await writeFile(marker,JSON.stringify(value));await rm(path.join(directory,"validated.json"));
    const recreated = new WorldImportUploadService(f.registry,f.operations,f.manager,undefined,f.journal,f.clock);
    expect((await recreated.list("test")).items[0]?.lifecycle).toBe("receiving");
    expect((await recreated.cleanupExpired("test")).removed).toEqual([]);f.advance(1);
    expect((await recreated.cleanupExpired("test")).removed).toEqual([uploaded.id]);
  });
  it("persists failed state, retains before expiry, cleans after expiry and releases quota without touching worlds",async () => {
    const f = await lifecycleFixture();
    await expect(f.service.upload("test","bad.zip",Readable.from(["bad"]))).rejects.toMatchObject({ code:"IMPORT_ARCHIVE_UNSAFE" });
    const record = (await f.service.list("test")).items[0]!;
    expect(record).toMatchObject({ lifecycle:"failed",expiresAt:"2026-10-05T00:00:00.000Z" });
    expect(await f.service.cleanupExpired("test")).toEqual({ removed:[],retained:[{ id:record.id,reason:"not-expired" }] });
    f.advance(1);
    expect(await f.service.cleanupExpired("test")).toEqual({ removed:[record.id],retained:[] });
    expect((await f.service.list("test")).occupiedSlots).toBe(0);
    expect(await readFile(path.join(f.server,"world","sentinel"),"utf8")).toBe("original");
  });
  it("retains validated uploads for seven days and supports safe repeated sweeps",async () => {
    const f = await lifecycleFixture(),uploaded = await f.service.upload("test","ok.zip",Readable.from([zip()]));
    f.advance(6);expect((await f.service.cleanupExpired("test")).removed).toEqual([]);
    f.advance(1);expect((await f.service.cleanupExpired("test")).removed).toEqual([uploaded.id]);
    expect(await f.service.cleanupExpired("test")).toEqual({ removed:[],retained:[] });
  });
  it.each(["missing","corrupt","future","rebound","unknown-state"])("retains %s lifecycle evidence",async (kind) => {
    const f = await lifecycleFixture(),uploaded = await f.service.upload("test","ok.zip",Readable.from([zip()]));
    const marker = path.join(f.manager,"world-imports",uploaded.id,"lifecycle.json");
    if (kind === "missing") await rm(marker);
    else if (kind === "corrupt") await writeFile(marker,"{");
    else { const value = JSON.parse(await readFile(marker,"utf8"));
      if (kind === "future") value.createdAt = "2099-01-01T00:00:00Z";
      if (kind === "rebound") value.directoryIdentity = "a".repeat(64);
      if (kind === "unknown-state") value.state = "delete-me";
      await writeFile(marker,JSON.stringify(value));
    }
    f.advance(10);
    expect(await f.service.cleanupExpired("test")).toEqual({ removed:[],retained:[{ id:uploaded.id,reason:"requires-inspection" }] });
    expect(await readFile(path.join(f.manager,"world-imports",uploaded.id,"upload.zip"))).toEqual(zip());
  });
  it.each(["pinned.json","consumed.json"])("retains %s regardless of expiry and refuses manual discard",async (marker) => {
    const f = await lifecycleFixture(),uploaded = await f.service.upload("test","ok.zip",Readable.from([zip()]));
    const before = (await f.service.list("test")).items[0]!;
    await writeFile(path.join(f.manager,"world-imports",uploaded.id,marker),"{}");f.advance(10);
    expect((await f.service.cleanupExpired("test")).retained).toEqual([{ id:uploaded.id,reason:"referenced" }]);
    await expect(f.service.discard("test",uploaded.id,{ confirmUploadId:uploaded.id,revision:before.revision })).rejects.toMatchObject({ code:"IMPORT_STAGING_UNSAFE" });
  });
  it.each(["active","committed"] as const)("retains %s manager-path references, including across server IDs",async (state) => {
    const f = await lifecycleFixture(),uploaded = await f.service.upload("test","ok.zip",Readable.from([zip()]));
    const record = await f.journal.createIntent({ operationId:randomUUID(),serverId:"other",kind:"backup",scope:"world-set",resourceId:null,
      allowStop:false,originalState:"stopped",createdAt:f.clock.now().toISOString(),paths:[{ role:"staging",relativePath:`world-imports/${uploaded.id}` }] });
    if (state === "committed") await f.journal.setState("other",record.transactionId,"committed",f.clock.now().toISOString());
    f.advance(10);expect((await f.service.cleanupExpired("test")).retained).toEqual([{ id:uploaded.id,reason:"referenced" }]);
  });
  it("retains checkpoint-only references even on terminal journals",async () => {
    const f = await lifecycleFixture(),uploaded = await f.service.upload("test","ok.zip",Readable.from([zip()]));
    const record = await f.journal.createIntent({ operationId:randomUUID(),serverId:"other",kind:"backup",scope:"world-set",resourceId:null,
      allowStop:false,originalState:"stopped",createdAt:f.clock.now().toISOString(),paths:[] });
    await f.journal.appendCheckpoint("other",record.transactionId,{ name:"retained-evidence",recordedAt:f.clock.now().toISOString(),details:{ relativePath:`world-imports/${uploaded.id}` } });
    await f.journal.setState("other",record.transactionId,"committed",f.clock.now().toISOString());f.advance(10);
    expect((await f.service.cleanupExpired("test")).retained).toEqual([{ id:uploaded.id,reason:"referenced" }]);
  });
  it("fails closed on corrupt unknown-server journal and absent scan authority",async () => {
    const f = await lifecycleFixture(),uploaded = await f.service.upload("test","ok.zip",Readable.from([zip()]));f.advance(10);
    await writeFile(path.join(f.manager,"transactions","unknown.json"),"{");
    expect((await f.service.cleanupExpired("test")).retained).toEqual([{ id:uploaded.id,reason:"referenced" }]);
    const noScan = new WorldImportUploadService(f.registry,f.operations,f.manager,undefined,undefined,f.clock);
    expect((await noScan.cleanupExpired("test")).removed).toEqual([]);
  });
  it("keeps cleanup failure receipt and requires explicit retry after Manager recreation",async () => {
    const f = await lifecycleFixture(async (point) => { if (point === "before-final-rmdir") throw Object.assign(new Error("injected rmdir denied"),{ code:"EACCES" }); });
    const uploaded = await f.service.upload("test","ok.zip",Readable.from([zip()]));f.advance(10);
    expect(await f.service.cleanupExpired("test")).toEqual({ removed:[],retained:[{ id:uploaded.id,reason:"cleanup-failed" }] });
    const restarted = new WorldImportUploadService(f.registry,f.operations,f.manager,undefined,f.journal,f.clock);
    expect(await restarted.cleanupExpired("test")).toEqual({ removed:[],retained:[{ id:uploaded.id,reason:"discard-pending" }] });
    const item = (await restarted.list("test")).items[0]!;expect(item.lifecycle).toBe("discard-pending");
    await restarted.discard("test",uploaded.id,{ confirmUploadId:uploaded.id,revision:item.revision });
    expect((await restarted.list("test")).occupiedSlots).toBe(0);
  });
  it("refuses recovery/active admission and an external Java state",async () => {
    const f = await lifecycleFixture();f.operations.requireRecovery(["test"]);
    await expect(f.service.cleanupExpired("test")).rejects.toMatchObject({ code:"RECOVERY_REQUIRED" });
    const other = await lifecycleFixture();other.state.state = "running";other.state.ownership = "external";
    await expect(other.service.cleanupExpired("test")).rejects.toMatchObject({ code:"IMPORT_STAGING_UNSAFE" });
    const busy = await lifecycleFixture();await busy.operations.runExclusive("test",async () => {
      await expect(busy.service.cleanupExpired("test")).rejects.toMatchObject({ code:"OPERATION_CONFLICT" });
    });
  });
  it.each([true,false])("automatic cleanup enabled=%s only sweeps requested unclaimed expired uploads",async (automatic) => {
    const f = await lifecycleFixture(undefined,automatic);
    for (let n=0;n<3;n++) await expect(f.service.upload("test","bad.zip",Readable.from(["bad"]))).rejects.toBeDefined();
    f.advance(2);
    if (automatic) { expect((await f.service.upload("test","ok.zip",Readable.from([zip()]))).state).toBe("validated");expect((await f.service.list("test")).occupiedSlots).toBe(1); }
    else await expect(f.service.upload("test","ok.zip",Readable.from([zip()]))).rejects.toMatchObject({ code:"IMPORT_STAGING_QUOTA" });
  });
  it("serves strict locally guarded cleanup HTTP without leaking paths or secrets",async () => {
    const f = await lifecycleFixture();await expect(f.service.upload("test","bad.zip",Readable.from(["bad"]))).rejects.toBeDefined();f.advance(2);
    const app = fastify();app.addHook("onRequest",installLocalRequestGuard(f.clock,"local"));
    app.setErrorHandler((error,req,reply) => reply.code(error instanceof DomainError ? error.statusCode : 400).send(errorResponse(req.id,f.clock,"VALIDATION_ERROR","拒绝","local")));
    registerWorldImportUploadRoutes(app,f.service,f.clock,"local");
    const url = "/api/v1/servers/test/worlds/import-uploads/cleanup",headers = { host:"localhost:8080",origin:"http://localhost:3000","x-manager-intent":"local-ui" };
    try {
      expect((await app.inject({ method:"POST",url,headers,payload:{ intent:"cleanup-expired-unclaimed",path:"../world" } })).statusCode).toBe(400);
      expect((await app.inject({ method:"POST",url,headers:{ ...headers,origin:"http://evil.example" },payload:{ intent:"cleanup-expired-unclaimed" } })).statusCode).toBe(403);
      const response = await app.inject({ method:"POST",url,headers,payload:{ intent:"cleanup-expired-unclaimed" } });
      expect(response.statusCode).toBe(200);expect(response.json().data.removed).toHaveLength(1);
      expect(response.body).not.toContain(f.server);expect(response.body).not.toContain("never-public");
    } finally { await app.close(); }
  });
});
describe("P3.3c private stream upload", () => {
  it("validates a streamed world, binds its private owner and never changes the server", async () => {
    const f = await fixture(), bytes = zip();
    const result = await f.service.upload("test", "测试.zip", Readable.from([bytes.subarray(0,11),bytes.subarray(11)]));
    expect(result).toMatchObject({ state: "validated", executionAvailable: false, fileCount: 1, minecraftVersion: "26.3" });
    expect(JSON.stringify(result)).not.toContain(f.server); expect(JSON.stringify(result)).not.toContain("never-public");
    const directory = path.join(f.manager,"world-imports",result.id);
    expect(JSON.parse(await readFile(path.join(directory,"owner.json"),"utf8"))).toMatchObject({ serverId: "test", serverRoot: f.server });
    expect(JSON.parse(await readFile(path.join(directory,"validated.json"),"utf8"))).toMatchObject({ checksumSha256: result.checksumSha256 });
    expect(await readFile(path.join(f.server,"world","sentinel"),"utf8")).toBe("original");
    expect(await readdir(f.server)).toEqual(["server.properties","world"]);
  });
  it.each(["../x.zip","C:\\x.zip","x.jar","", " x.zip"])("rejects filename %s before creating private storage", async (filename) => {
    const f = await fixture(); await expect(f.service.upload("test",filename,Readable.from([zip()]))).rejects.toMatchObject({ statusCode: 400 });
    expect(await readdir(f.manager)).toEqual([]);
  });
  it("retains bad/interrupted evidence, bounds slots, and refuses a fourth upload", async () => {
    const f = await fixture();
    for (let index=0;index<3;index++) await expect(f.service.upload("test","x.zip",Readable.from(["invalid"]))).rejects.toMatchObject({ code: "IMPORT_ARCHIVE_UNSAFE" });
    expect(await readdir(path.join(f.manager,"world-imports"))).toHaveLength(3);
    await expect(f.service.upload("test","x.zip",Readable.from([zip()]))).rejects.toMatchObject({ code: "IMPORT_STAGING_QUOTA" });
    expect(f.operations.getServerState("test").activeOperationId).toBeNull();
  });
  it("refuses recovery and external process states before receiving bytes", async () => {
    const f = await fixture(); f.operations.requireRecovery(["test"]);
    await expect(f.service.upload("test","x.zip",Readable.from([zip()]))).rejects.toMatchObject({ code: "RECOVERY_REQUIRED" });
    const other = await fixture(); other.state.state="running";other.state.ownership="external";
    await expect(other.service.upload("test","x.zip",Readable.from([zip()]))).rejects.toMatchObject({ code: "SERVER_STATE_CONFLICT" });
    expect(await readdir(other.manager)).toEqual([]);
  });
  it("locks upload admission across overlapping streams and releases on failure", async () => {
    const f = await fixture(), stream = new Readable({ read() {} });
    const first = f.service.upload("test","x.zip",stream);
    await expect(f.service.upload("test","x.zip",Readable.from([zip()]))).rejects.toMatchObject({ code: "OPERATION_CONFLICT" });
    stream.push("bad");stream.push(null);await expect(first).rejects.toMatchObject({ code: "IMPORT_ARCHIVE_UNSAFE" });
    expect((await f.service.upload("test","good.zip",Readable.from([zip()]))).state).toBe("validated");
  });
  it("enforces actual streamed bytes without trusting Content-Length", async () => {
    const f=await fixture();
    await expect(f.service.upload("test","large.zip",Readable.from([Buffer.alloc(128*1024**2+1)]))).rejects.toMatchObject({ code: "UPLOAD_TOO_LARGE" });
    const [id]=await readdir(path.join(f.manager,"world-imports"));
    expect((await readFile(path.join(f.manager,"world-imports",id!,"upload.zip"))).length).toBe(0);
  });
  it("retains an interrupted stream and releases locks without requiring world recovery", async () => {
    const f=await fixture();
    async function* interrupted() { yield Buffer.from("partial"); throw new Error("client disconnected"); }
    await expect(f.service.upload("test","x.zip",Readable.from(interrupted()))).rejects.toThrow("client disconnected");
    const [id]=await readdir(path.join(f.manager,"world-imports"));
    expect(await readFile(path.join(f.manager,"world-imports",id!,"upload.zip"),"utf8")).toBe("partial");
    expect(f.operations.getServerState("test").recoveryRequired).toBe(false);
    expect((await f.service.upload("test","x.zip",Readable.from([zip()]))).state).toBe("validated");
  });
  it("times out a stalled receive and releases admission", async () => {
    const f=await fixture(),stream=new Readable({read(){}});
    vi.useFakeTimers();
    try {
      const outcome=f.service.upload("test","x.zip",stream).then(() => null,(error: unknown) => error);
      await vi.waitFor(() => expect(vi.getTimerCount()).toBeGreaterThan(0));
      await vi.advanceTimersByTimeAsync(60_000);
      expect(await outcome).toMatchObject({code:"IMPORT_UPLOAD_TIMEOUT"});
    } finally {vi.useRealTimers();}
    expect((await f.service.upload("test","x.zip",Readable.from([zip()]))).state).toBe("validated");
  });
  it("refuses a linked staging root without writing into its target", async () => {
    const f=await fixture(),outside=path.join(f.root,"outside");await mkdir(outside);
    await symlink(outside,path.join(f.manager,"world-imports"),process.platform==="win32"?"junction":"dir");
    await expect(f.service.upload("test","x.zip",Readable.from([zip()]))).rejects.toMatchObject({code:"RESTORE_LAYOUT_UNSAFE"});
    expect(await readdir(outside)).toEqual([]);
  });
  it("serializes across server IDs and preserves the quota across manager recreation", async () => {
    const f=await fixture(),other={...f.adapter,serverId:"other"} as LocalMinecraftServerAdapter;
    const registry=new AdapterRegistry([f.adapter,other]);
    const service=new WorldImportUploadService(registry,f.operations,f.manager);
    const stream=new Readable({read(){}}),first=service.upload("test","x.zip",stream);
    await expect(service.upload("other","x.zip",Readable.from([zip()]))).rejects.toMatchObject({code:"OPERATION_CONFLICT"});
    stream.push("bad");stream.push(null);await expect(first).rejects.toMatchObject({code:"IMPORT_ARCHIVE_UNSAFE"});
    await service.upload("test","x.zip",Readable.from([zip()]));await service.upload("other","x.zip",Readable.from([zip()]));
    const recreated=new WorldImportUploadService(registry,f.operations,f.manager);
    await expect(recreated.upload("test","x.zip",Readable.from([zip()]))).rejects.toMatchObject({code:"IMPORT_STAGING_QUOTA"});
  });
  it("serves successful ZIP streams through the real HTTP parser with private schema", async () => {
    const f=await fixture(),app=fastify();app.addHook("onRequest",installLocalRequestGuard(systemClock,"local"));
    registerWorldImportUploadRoutes(app,f.service,systemClock,"local");
    try {
      const response=await app.inject({method:"POST",url:"/api/v1/servers/test/worlds/import-uploads",headers:{host:"localhost:8080",origin:"http://localhost:3000",
        "x-manager-intent":"local-ui","content-type":"application/zip","x-upload-filename":encodeURIComponent("世界.zip")},payload:zip()});
      expect(response.statusCode).toBe(201);expect(response.headers["cache-control"]).toBe("no-store");
      expect(response.json().data).toMatchObject({ executionAvailable:false,state:"validated",fileCount:1 });
      expect(response.body).not.toContain(f.server);expect(response.body).not.toContain("never-public");
    } finally {await app.close();}
  });
  it("lists owned artifacts after recreation, discards only confirmed staging and frees capacity", async () => {
    const f=await fixture();const uploaded=await f.service.upload("test","x.zip",Readable.from([zip()]));
    const recreated=new WorldImportUploadService(new AdapterRegistry([f.adapter]),f.operations,f.manager);
    const list=await recreated.list("test");expect(list).toMatchObject({occupiedSlots:1,limit:3,items:[{id:uploaded.id,state:"validated",discardAllowed:true}]});
    expect(JSON.stringify(list)).not.toContain(f.server);expect(JSON.stringify(list)).not.toContain("never-public");
    await recreated.discard("test",uploaded.id,{confirmUploadId:uploaded.id,revision:list.items[0]!.revision});
    expect(await recreated.list("test")).toMatchObject({items:[],occupiedSlots:0});
    expect(await readFile(path.join(f.server,"world","sentinel"),"utf8")).toBe("original");
    expect(await readFile(path.join(f.server,"server.properties"),"utf8")).toBe("rcon.password=never-public");
  });
  it("allows explicitly discarding an incomplete failed upload", async () => {
    const f=await fixture();await expect(f.service.upload("test","x.zip",Readable.from(["bad"]))).rejects.toMatchObject({code:"IMPORT_ARCHIVE_UNSAFE"});
    const {items}=await f.service.list("test");expect(items[0]).toMatchObject({state:"incomplete",discardAllowed:true});
    await f.service.discard("test",items[0]!.id,{confirmUploadId:items[0]!.id,revision:items[0]!.revision});
    expect((await f.service.list("test")).occupiedSlots).toBe(0);
  });
  it("rejects stale revisions, wrong confirmation and path-like IDs without deleting", async () => {
    const f=await fixture();const uploaded=await f.service.upload("test","x.zip",Readable.from([zip()]));
    const {items}=await f.service.list("test");const request={confirmUploadId:uploaded.id,revision:items[0]!.revision};
    await expect(f.service.discard("test",uploaded.id,{...request,revision:"a".repeat(64)})).rejects.toMatchObject({code:"IMPORT_STAGING_UNSAFE"});
    await expect(f.service.discard("test",uploaded.id,{...request,confirmUploadId:"wrong"})).rejects.toMatchObject({statusCode:400});
    await expect(f.service.discard("test","../escape",request)).rejects.toMatchObject({statusCode:400});
    expect((await f.service.list("test")).occupiedSlots).toBe(1);
  });
  it("hides another server's artifact and rejects cross-server discard", async () => {
    const f=await fixture(),uploaded=await f.service.upload("test","x.zip",Readable.from([zip()]));
    const {items}=await f.service.list("test");const other={...f.adapter,serverId:"other"} as LocalMinecraftServerAdapter;
    const service=new WorldImportUploadService(new AdapterRegistry([f.adapter,other]),f.operations,f.manager);
    expect(await service.list("other")).toMatchObject({items:[],occupiedSlots:1});
    await expect(service.discard("other",uploaded.id,{confirmUploadId:uploaded.id,revision:items[0]!.revision})).rejects.toMatchObject({statusCode:404});
  });
  it("locks legacy ownership and same-path replaced roots against automatic discard", async () => {
    const f=await fixture(),uploaded=await f.service.upload("test","x.zip",Readable.from([zip()]));
    const {items}=await f.service.list("test");await rename(f.server,f.server+"-original");await mkdir(f.server);
    expect((await f.service.list("test")).items[0]).toMatchObject({state:"identity-unverified",discardAllowed:false});
    await expect(f.service.discard("test",uploaded.id,{confirmUploadId:uploaded.id,revision:items[0]!.revision})).rejects.toMatchObject({code:"IMPORT_STAGING_UNSAFE"});
    await rm(f.server,{recursive:true});await rename(f.server+"-original",f.server);
    const ownerPath=path.join(f.manager,"world-imports",uploaded.id,"owner.json");const owner=JSON.parse(await readFile(ownerPath,"utf8"));delete owner.rootIdentity;delete owner.directoryIdentity;await writeFile(ownerPath,JSON.stringify(owner));
    expect((await f.service.list("test")).items[0]).toMatchObject({state:"identity-unverified",discardAllowed:false});
  });
  it.each(["symlink","hardlink"])("rejects a %s anywhere in staging before the first deletion",async (kind)=>{
    const f=await fixture(),uploaded=await f.service.upload("test","x.zip",Readable.from([zip()]));
    const {items}=await f.service.list("test"),outside=path.join(f.root,"outside");await mkdir(outside);await writeFile(path.join(outside,"sentinel"),"preserve");
    const artifact=path.join(f.manager,"world-imports",uploaded.id);
    if(kind==="symlink")await symlink(outside,path.join(artifact,"link"),process.platform==="win32"?"junction":"dir");
    else await link(path.join(outside,"sentinel"),path.join(artifact,"linked-file"));
    await expect(f.service.discard("test",uploaded.id,{confirmUploadId:uploaded.id,revision:items[0]!.revision})).rejects.toMatchObject({code:"IMPORT_STAGING_UNSAFE"});
    expect(await readFile(path.join(outside,"sentinel"),"utf8")).toBe("preserve");expect(await readFile(path.join(artifact,"upload.zip"))).toEqual(zip());
  });
  it.each(["EACCES","interrupted"])("keeps durable discard ownership across %s after owner unlink and allows an explicit retry",async (failure)=>{
    const f=await fixture(),uploaded=await f.service.upload("test","x.zip",Readable.from([zip()]));
    const {items}=await f.service.list("test");
    const failing=new WorldImportUploadService(new AdapterRegistry([f.adapter]),f.operations,f.manager,async (point)=>{
      if(point==="before-final-rmdir")throw Object.assign(new Error(failure),{code:failure});
    });
    await expect(failing.discard("test",uploaded.id,{confirmUploadId:uploaded.id,revision:items[0]!.revision})).rejects.toThrow(failure);
    expect(await readdir(path.join(f.manager,"world-imports",uploaded.id))).toEqual([]);
    expect(await readFile(path.join(f.manager,"world-import-discard-owners",uploaded.id+".json"),"utf8")).toContain(uploaded.id);
    const recreated=new WorldImportUploadService(new AdapterRegistry([f.adapter]),f.operations,f.manager);
    const retained=await recreated.list("test");expect(retained.items[0]).toMatchObject({state:"incomplete",discardAllowed:true});
    await recreated.discard("test",uploaded.id,{confirmUploadId:uploaded.id,revision:retained.items[0]!.revision});
    expect((await recreated.list("test")).occupiedSlots).toBe(0);
    expect(await readdir(path.join(f.manager,"world-import-discard-owners"))).toEqual([]);
  });
  it.each(["discard-owner-before-write","discard-owner-before-sync"])("publishes no partial receipt on %s failure and permits a fresh explicit retry",async (point)=>{
    const f=await fixture(),uploaded=await f.service.upload("test","x.zip",Readable.from([zip()]));
    const {items}=await f.service.list("test"),body={confirmUploadId:uploaded.id,revision:items[0]!.revision};
    const failing=new WorldImportUploadService(new AdapterRegistry([f.adapter]),f.operations,f.manager,async (actual)=>{if(actual===point)throw new Error("receipt failed");});
    await expect(failing.discard("test",uploaded.id,body)).rejects.toThrow("receipt failed");
    expect(await readFile(path.join(f.manager,"world-imports",uploaded.id,"upload.zip"))).toEqual(zip());
    await expect(readFile(path.join(f.manager,"world-import-discard-owners",uploaded.id+".json"))).rejects.toMatchObject({code:"ENOENT"});
    await f.service.discard("test",uploaded.id,body);expect((await f.service.list("test")).occupiedSlots).toBe(0);
  });
  it("requires synchronizing an existing receipt on every retry before deleting",async ()=>{
    const f=await fixture(),uploaded=await f.service.upload("test","x.zip",Readable.from([zip()]));
    const {items}=await f.service.list("test"),body={confirmUploadId:uploaded.id,revision:items[0]!.revision};
    const afterOwner=new WorldImportUploadService(new AdapterRegistry([f.adapter]),f.operations,f.manager,async(point)=>{if(point==="before-final-rmdir")throw new Error("rmdir failed");});
    await expect(afterOwner.discard("test",uploaded.id,body)).rejects.toThrow("rmdir failed");
    const syncing=new WorldImportUploadService(new AdapterRegistry([f.adapter]),f.operations,f.manager,async(point)=>{if(point==="discard-owner-before-sync")throw new Error("sync failed");});
    await expect(syncing.discard("test",uploaded.id,body)).rejects.toThrow("sync failed");
    expect((await f.service.list("test")).occupiedSlots).toBe(1);
    await f.service.discard("test",uploaded.id,body);expect((await f.service.list("test")).occupiedSlots).toBe(0);
  });
});
describe("raw upload HTTP boundary", () => {
  it("lists and explicitly discards through guarded HTTP, rejecting extra fields before writes",async ()=>{
    const f=await fixture(),uploaded=await f.service.upload("test","x.zip",Readable.from([zip()])),app=fastify();
    app.addHook("onRequest",installLocalRequestGuard(systemClock,"local"));
    app.setErrorHandler((error,req,reply)=>reply.code(error instanceof DomainError?error.statusCode:400).send(errorResponse(req.id,systemClock,"VALIDATION_ERROR","请求被拒绝","local")));
    registerWorldImportUploadRoutes(app,f.service,systemClock,"local");
    try {
      const get=await app.inject({method:"GET",url:"/api/v1/servers/test/worlds/import-uploads",headers:{host:"localhost:8080"}});
      expect(get.statusCode).toBe(200);expect(get.headers["cache-control"]).toBe("no-store");
      const record=get.json().data.items[0],url=`/api/v1/servers/test/worlds/import-uploads/${uploaded.id}/discard`;
      const headers={host:"localhost:8080",origin:"http://localhost:3000","x-manager-intent":"local-ui","content-type":"application/json"};
      const body={confirmUploadId:uploaded.id,revision:record.revision};
      expect((await app.inject({method:"POST",url,headers,payload:{...body,path:"../escape"}})).statusCode).toBe(400);
      expect((await app.inject({method:"POST",url,headers:{...headers,"x-manager-intent":"invalid"},payload:body})).statusCode).toBe(403);
      expect((await f.service.list("test")).occupiedSlots).toBe(1);
      const response=await app.inject({method:"POST",url,headers,payload:body});expect(response.statusCode).toBe(200);expect(response.json().data.state).toBe("discarded");
      expect((await f.service.list("test")).occupiedSlots).toBe(0);
    } finally {await app.close();}
  });
  it("rejects hostile intent, types, oversized declared lengths and path fields before service writes", async () => {
    const app=fastify();app.addHook("onRequest",installLocalRequestGuard(systemClock,"local"));
    app.setErrorHandler((error,req,reply) => {
      const status=error instanceof DomainError ? error.statusCode : 500;
      return reply.code(status).send(errorResponse(req.id,systemClock,error instanceof DomainError ? error.code : "INTERNAL_ERROR","请求被拒绝","local"));
    });
    const upload=vi.fn();registerWorldImportUploadRoutes(app,{upload} as unknown as WorldImportUploadService,systemClock,"local");
    const headers={host:"localhost:8080",origin:"http://localhost:3000","x-manager-intent":"local-ui","content-type":"application/zip","x-upload-filename":"x.zip"};
    try {
      for (const [extra,url,expected] of [
        [{origin:"http://evil.example"},"",403], [{"x-manager-intent":"other"},"",403],
        [{"content-type":"application/json"},"",415], [{"content-encoding":"gzip"},"",415],
        [{"content-length":String(129*1024**2)},"",413], [{},"?path=escape",400],
        [{"x-upload-filename":"%ZZ"},"",400]
      ] as const) {
        const response=await app.inject({method:"POST",url:`/api/v1/servers/test/worlds/import-uploads${url}`,headers:{...headers,...extra},payload:"bad"});
        expect(response.statusCode).toBe(expected);
      }
      expect(upload).not.toHaveBeenCalled();
    } finally {await app.close();}
  });
});
