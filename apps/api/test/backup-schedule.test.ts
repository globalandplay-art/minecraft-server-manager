import { randomUUID } from "node:crypto";
import { mkdir, mkdtemp, readFile, rename, rm, symlink, writeFile } from "node:fs/promises";
import { tmpdir } from "node:os";
import path from "node:path";
import { afterEach, describe, expect, it, vi } from "vitest";
import type { LocalMinecraftServerAdapter } from "../src/adapters/contract.js";
import { AdapterRegistry } from "../src/adapters/registry.js";
import { BackupScheduleService } from "../src/services/backup-schedule-service.js";
import { BackupService } from "../src/services/backup-service.js";
import { OperationService } from "../src/services/operation-service.js";
import { JsonOperationStore, MemoryOperationStore } from "../src/services/operation-store.js";
import { resticBackupRequestBody } from "../src/services/restic-world-service.js";
import { TransactionJournalStore } from "../src/services/transaction-journal.js";
import { DomainError } from "../src/services/domain-errors.js";
import * as restoreFiles from "../src/services/restore-files.js";
import type { Operation } from "@mcsm/contracts";

const roots: string[] = [];
afterEach(async () => { await Promise.all(roots.splice(0).map((root) => rm(root, { recursive: true, force: true }))); });
async function fixture(real = false, submitRestic?: ConstructorParameters<typeof BackupScheduleService>[6],
  retainRestic?: ConstructorParameters<typeof BackupScheduleService>[7], readActiveWorldId?: ConstructorParameters<typeof BackupService>[6],
  verifyResticRetention?: ConstructorParameters<typeof BackupScheduleService>[8]) {
  const root = await mkdtemp(path.join(tmpdir(), "mcsm-schedule-")); roots.push(root);
  const manager = path.join(root, "manager"), server = path.join(root, "server");
  await mkdir(manager); await mkdir(server);
  let time = Date.parse("2026-10-04T18:00:00.000Z"), active = true;
  const state = { state: "stopped", ownership: "none", recoveryRequired: false };
  const stop = vi.fn(async () => { state.state = "stopped"; state.ownership = "none"; });
  const start = vi.fn(async () => { state.state = "running"; state.ownership = "managed"; });
  const clock = { now: () => new Date(time) };
  const adapter = { serverId: "test", mode: "local", plan: { rootPath: server, serverInfo: { type: "vanilla", minecraftVersion: "26.3" } },
    getStatus: async () => state, getCapabilities: async () => ({ backup: true }), stop, start, revalidateBeforeStart: async () => {} } as unknown as LocalMinecraftServerAdapter;
  const registry = new AdapterRegistry([adapter]), journal = new TransactionJournalStore(manager);
  await journal.initialize();
  const operations = new OperationService(new MemoryOperationStore(), clock, journal); await operations.initialize();
  const actual = new BackupService(registry, operations, journal, manager, clock, undefined, readActiveWorldId);
  const create = vi.fn<BackupService["queueScheduledWorldBackup"]>(async () => ({ id: randomUUID(), state: "queued" } as Operation));
  const backups = real ? actual : { queueScheduledWorldBackup: create } as unknown as BackupService;
  const make = () => new BackupScheduleService(registry, operations, backups, manager, clock, () => active, submitRestic, retainRestic, verifyResticRetention);
  const service = make();
  const enable = async (settings = {}) => service.update("test", { revision: (await service.get("test")).revision,
    settings: { enabled: true, localTime: "02:00", timezone: "Asia/Shanghai", allowStop: false, ...settings } });
  return { root, manager, server, registry, clock, state, stop, start, operations, service, make, enable, create, actual, journal,
    setTime: (value: string) => { time = Date.parse(value); }, setActive: (value: boolean) => { active = value; } };
}
describe("daily backup durable claims", () => {
  it("shows the next interval from the saved anchor without claiming a slot", async () => {
    const f = await fixture();
    expect((await f.service.get("test")).nextSlot).toBeUndefined();
    const saved = await f.enable({ intervalMinutes: 15 });
    expect(saved.nextSlot).toEqual({ localDate: "2026-10-05", localTime: "02:15" });
    f.setTime("2026-10-04T18:46:00Z");
    const state = path.join(f.manager, "backup-schedules", "test.json");
    const before = await readFile(state);
    expect((await f.make().get("test")).nextSlot).toEqual({ localDate: "2026-10-05", localTime: "03:00" });
    expect(await readFile(state)).toEqual(before);
    expect(f.create).not.toHaveBeenCalled();
  });
  it("advances the daily preview after a slot was consumed", async () => {
    const f = await fixture();
    expect((await f.enable()).nextSlot).toEqual({ localDate: "2026-10-05", localTime: "02:00" });
    await f.service.tick();
    const current = await f.service.get("test");
    expect(current.nextSlot).toEqual({ localDate: "2026-10-06", localTime: "02:00" });
    expect(f.create).toHaveBeenCalledTimes(1);
  });
  it("resumes future cleanup only after an explicit check of the affected repository and preserves history", async () => {
    const operationId = randomUUID();
    const submit = vi.fn(async () => ({ id: operationId, state: "queued" } as Operation));
    const retain = vi.fn(async () => { throw new DomainError(409, "BACKUP_RETENTION_UNKNOWN", "uncertain"); });
    const verify = vi.fn<NonNullable<ConstructorParameters<typeof BackupScheduleService>[8]>>()
      .mockRejectedValueOnce(new DomainError(409, "BACKUP_REPOSITORY_UNAVAILABLE", "wrong repository")).mockResolvedValue(undefined);
    const f = await fixture(false, submit, retain, undefined, verify);
    const target = { worldId: `worldv2-${randomUUID()}`, repositoryId: "a".repeat(64), directoryIdentity: "b".repeat(64) };
    await f.enable({ intervalMinutes: 15, restic: target, resticRetainCount: 5 });
    f.setTime("2026-10-04T18:15:00Z"); await f.service.tick();
    vi.spyOn(f.operations, "get").mockReturnValue({ id: operationId, state: "succeeded" } as Operation);
    await f.service.tick();
    const original = await f.service.get("test");
    expect(original.resticRetentionReviewRequired).toBe(true);
    await expect(f.service.reviewRetention("test", { revision: "0".repeat(64), confirm: true }, () => {}))
      .rejects.toMatchObject({ code: "SCHEDULE_REVISION_CONFLICT" });
    expect(verify).not.toHaveBeenCalled();
    await expect(f.service.reviewRetention("test", { revision: original.revision, confirm: true }, () => {}))
      .rejects.toMatchObject({ code: "BACKUP_REPOSITORY_UNAVAILABLE" });
    expect((await f.service.get("test")).resticRetentionReviewRequired).toBe(true);
    let admitted = true;
    verify.mockImplementationOnce(async () => { admitted = false; });
    await expect(f.service.reviewRetention("test", { revision: original.revision, confirm: true }, () => {
      if (!admitted) throw new DomainError(401, "AUTH_REQUIRED", "test expired");
    })).rejects.toMatchObject({ code: "AUTH_REQUIRED" });
    expect((await f.service.get("test")).resticRetentionReviewRequired).toBe(true);
    const reviewed = await f.service.reviewRetention("test", { revision: original.revision, confirm: true }, () => {});
    expect(verify).toHaveBeenLastCalledWith(target);
    expect(reviewed.revision).not.toBe(original.revision);
    expect(reviewed.resticRetentionReviewRequired).toBeUndefined();
    expect(reviewed.runs).toEqual(original.runs);
    expect(retain).toHaveBeenCalledTimes(1);
  });
  it("only attempts retention after a successful scheduled backup and keeps its uncertainty latch across restart", async () => {
    const submit = vi.fn<NonNullable<ConstructorParameters<typeof BackupScheduleService>[6]>>();
    const retain = vi.fn<NonNullable<ConstructorParameters<typeof BackupScheduleService>[7]>>();
    const f = await fixture(false, submit, retain);
    const restic = { worldId: `worldv2-${randomUUID()}`, repositoryId: "a".repeat(64), directoryIdentity: "b".repeat(64) };
    const result = vi.spyOn(f.operations, "get");
    retain.mockImplementation(async () => {
      const persisted = JSON.parse(await readFile(path.join(f.manager, "backup-schedules", "test.json"), "utf8"));
      expect(persisted.resticRetentionReviewRequired).toBe(true);
      expect(persisted.runs[0].resticRetention.state).toBe("pending");
      throw new DomainError(409, "BACKUP_RETENTION_UNKNOWN", "uncertain");
    });
    const operationId = randomUUID();
    submit.mockResolvedValue({ id: operationId, state: "queued" } as Operation);
    await f.enable({ intervalMinutes: 15, restic, resticRetainCount: 5 });
    f.setTime("2026-10-04T18:15:00Z");
    await f.service.tick();
    expect(retain).not.toHaveBeenCalled();
    result.mockReturnValue({ id: operationId, state: "succeeded" } as Operation);
    await f.service.tick();
    expect(retain).toHaveBeenCalledExactlyOnceWith("test", restic, operationId, 5);
    expect(await f.service.get("test")).toMatchObject({ resticRetentionReviewRequired: true,
      runs: [{ state: "succeeded", resticRetention: { state: "unknown", removed: 0 } }] });
    const restarted = f.make();
    await restarted.initialize();
    f.setTime("2026-10-04T18:30:00Z");
    await restarted.tick(); await restarted.tick();
    expect(submit).toHaveBeenCalledTimes(2);
    expect(retain).toHaveBeenCalledTimes(1);
  });
  it("keeps the repository from a legacy cleanup latch through rebind, restart and history eviction", async () => {
    const operationId = randomUUID();
    const submit = vi.fn<NonNullable<ConstructorParameters<typeof BackupScheduleService>[6]>>()
      .mockResolvedValueOnce({ id: operationId, state: "queued" } as Operation)
      .mockRejectedValue(new DomainError(409, "BACKUP_REPOSITORY_UNAVAILABLE", "test repository offline"));
    const retain = vi.fn<NonNullable<ConstructorParameters<typeof BackupScheduleService>[7]>>()
      .mockRejectedValue(new DomainError(409, "BACKUP_RETENTION_UNKNOWN", "uncertain"));
    const verify = vi.fn<NonNullable<ConstructorParameters<typeof BackupScheduleService>[8]>>().mockResolvedValue(undefined);
    const f = await fixture(false, submit, retain, undefined, verify);
    const original = { worldId: `worldv2-${randomUUID()}`, repositoryId: "a".repeat(64), directoryIdentity: "b".repeat(64) };
    const rebound = { ...original, directoryIdentity: "c".repeat(64) };
    await f.enable({ intervalMinutes: 15, restic: original, resticRetainCount: 5 });
    const firstDue = Date.parse("2026-10-04T18:15:00Z");
    f.setTime(new Date(firstDue).toISOString());
    await f.service.tick();
    vi.spyOn(f.operations, "get").mockReturnValue({ id: operationId, state: "succeeded" } as Operation);
    await f.service.tick();

    const file = path.join(f.manager, "backup-schedules", "test.json");
    const older = JSON.parse(await readFile(file, "utf8"));
    expect(older.resticRetentionReviewTarget).toEqual(original);
    delete older.resticRetentionReviewTarget;
    await writeFile(file, JSON.stringify(older));
    await f.enable({ intervalMinutes: 15, restic: rebound, resticRetainCount: 5 });
    expect(JSON.parse(await readFile(file, "utf8")).resticRetentionReviewTarget).toEqual(original);
    const restarted = f.make();
    await restarted.initialize();
    for (let slot = 1; slot <= 30; slot++) {
      f.setTime(new Date(firstDue + slot * 15 * 60_000).toISOString());
      await restarted.tick();
    }
    const current = await restarted.get("test");
    expect(current.runs).toHaveLength(30);
    expect(current.runs.every(run => run.operationId !== operationId)).toBe(true);
    expect(current.resticRetentionReviewRequired).toBe(true);
    expect(submit).toHaveBeenCalledTimes(31);
    expect(submit.mock.calls.slice(1).every(([, target]) => target.directoryIdentity === rebound.directoryIdentity)).toBe(true);
    expect(retain).toHaveBeenCalledTimes(1);
    const reviewed = await restarted.reviewRetention("test", { revision: current.revision, confirm: true }, () => {});
    expect(verify).toHaveBeenCalledExactlyOnceWith(original);
    expect(reviewed.resticRetentionReviewRequired).toBeUndefined();
    expect(reviewed.settings.restic).toEqual(rebound);
  });
  it("records low disk space without forgetting or pruning any backups", async () => {
    const submit = vi.fn<NonNullable<ConstructorParameters<typeof BackupScheduleService>[6]>>();
    const retain = vi.fn<NonNullable<ConstructorParameters<typeof BackupScheduleService>[7]>>();
    const f = await fixture(false, submit, retain);
    const restic = { worldId: `worldv2-${randomUUID()}`, repositoryId: "a".repeat(64), directoryIdentity: "b".repeat(64) };
    const operationId = randomUUID();
    submit.mockResolvedValue({ id: operationId, state: "queued" } as Operation);
    await f.enable({ intervalMinutes: 15, restic, resticRetainCount: 1 });
    f.setTime("2026-10-04T18:15:00Z");
    await f.service.tick();
    vi.spyOn(f.operations, "get").mockReturnValue({ id: operationId, serverId: "test", kind: "backup", state: "failed",
      error: { code: "BACKUP_STORAGE_LOW", message: "The backup destination is full." } } as Operation);
    await f.service.tick();
    const { runs, resticRetentionReviewRequired } = await f.service.get("test");
    expect(runs[0]).toMatchObject({ operationId, state: "failed", code: "BACKUP_STORAGE_LOW" });
    expect(runs[0]?.resticRetention).toBeUndefined();
    expect(resticRetentionReviewRequired).toBeUndefined();
    expect(retain).not.toHaveBeenCalled();
  });
  it("claims interval backups once, skips overruns, and advances past missed slots after restart", async () => {
    const f = await fixture();
    await f.enable({ intervalMinutes: 15 });
    await f.service.tick();
    f.setTime("2026-10-04T18:15:12Z");
    await f.service.tick(); await f.service.tick();
    expect(f.create).toHaveBeenCalledTimes(1);
    f.setTime("2026-10-04T18:30:00Z");
    await f.service.tick();
    expect((await f.service.get("test")).runs[0]).toMatchObject({ intervalMinutes: 15, code: "BACKUP_SCHEDULE_OVERRUN" });
    const restarted = f.make();
    f.setTime("2026-10-04T19:16:00Z");
    await restarted.initialize(); await restarted.tick();
    expect(f.create).toHaveBeenCalledTimes(1);
    expect((await restarted.get("test")).runs[0]).toMatchObject({ code: "BACKUP_SCHEDULE_MISSED", missedSlots: 3, localTime: "03:15" });
    f.setTime("2026-10-04T19:30:00Z");
    await restarted.tick(); await restarted.tick();
    expect(f.create).toHaveBeenCalledTimes(2);
    expect((await restarted.get("test")).runs[0]).toMatchObject({ intervalMinutes: 15, state: "submitted" });
  });
  it("records missed intervals when Manager returns exactly on a due slot", async () => {
    const f = await fixture();
    await f.enable({ intervalMinutes: 15 });
    f.setTime("2026-10-04T18:45:00Z");
    const restarted = f.make();
    await restarted.initialize(); await restarted.tick(); await restarted.tick();
    expect(f.create).toHaveBeenCalledTimes(1);
    expect((await restarted.get("test")).runs).toEqual([
      expect.objectContaining({ localDate: "2026-10-05", localTime: "02:45", state: "submitted" }),
      expect.objectContaining({ localDate: "2026-10-05", localTime: "02:30", state: "skipped", code: "BACKUP_SCHEDULE_MISSED",
        missedSlots: 2, operationId: null }),
    ]);
  });
  it("keeps a restic schedule bound to its world and repository without a legacy fallback", async () => {
    const submit = vi.fn<NonNullable<ConstructorParameters<typeof BackupScheduleService>[6]>>()
      .mockRejectedValueOnce(new DomainError(409, "BACKUP_REPOSITORY_UNAVAILABLE", "different connection"))
      .mockResolvedValueOnce({ id: randomUUID(), state: "queued" } as Operation);
    const f = await fixture(false, submit);
    const restic = { worldId: `worldv2-${randomUUID()}`, repositoryId: "a".repeat(64), directoryIdentity: "b".repeat(64) };
    await expect(f.enable({ intervalMinutes: 15, restic, allowStop: true })).rejects.toMatchObject({ code: "VALIDATION_ERROR" });
    await f.enable({ intervalMinutes: 15, restic });
    f.setTime("2026-10-04T18:15:00Z");
    await f.service.tick(); await f.service.tick();
    expect(submit).toHaveBeenCalledExactlyOnceWith("test", restic, expect.any(String), expect.any(Function));
    expect(f.create).not.toHaveBeenCalled();
    expect((await f.service.get("test")).runs[0]).toMatchObject({ state: "skipped", code: "BACKUP_REPOSITORY_UNAVAILABLE" });
    f.setTime("2026-10-04T18:30:00Z");
    await f.service.tick();
    expect(submit).toHaveBeenCalledTimes(2);
    expect(submit.mock.calls[1]?.[1]).toEqual(restic);
    expect(f.create).not.toHaveBeenCalled();
    expect((await f.service.get("test")).runs[0]).toMatchObject({ state: "submitted" });
  });
  it("defaults disabled, exposes no root, and only dispatches in the exact minute", async () => {
    const f = await fixture();
    expect(await f.service.get("test")).toMatchObject({ settings: { enabled: false, allowStop: false }, runs: [] });
    await f.service.tick(); expect(f.create).not.toHaveBeenCalled();
    await f.enable(); f.setTime("2026-10-04T18:01:00Z"); await f.service.tick(); expect(f.create).not.toHaveBeenCalled();
    expect((await f.service.get("test")).runs[0]).toMatchObject({
      localDate: "2026-10-05", localTime: "02:00", state: "skipped", code: "BACKUP_SCHEDULE_MISSED", missedSlots: 1, operationId: null,
    });
    f.setTime("2026-10-05T18:00:12Z"); await f.service.tick(); await f.service.tick(); expect(f.create).toHaveBeenCalledTimes(1);
    expect(f.create).toHaveBeenCalledWith("test", expect.objectContaining({ scope: "world-set", allowStop: false }), expect.any(String), expect.any(Function));
    expect(JSON.stringify(await f.service.get("test"))).not.toContain(f.server);
  });
  it("summarizes multiple missed daily slots and submits only the new due slot after reconstruction", async () => {
    const f = await fixture();
    await f.enable();
    f.setTime("2026-10-06T18:00:17Z");
    const restarted = f.make();
    await restarted.initialize(); await restarted.tick(); await restarted.tick();
    expect(f.create).toHaveBeenCalledTimes(1);
    expect((await restarted.get("test")).runs).toEqual([
      expect.objectContaining({ localDate: "2026-10-07", localTime: "02:00", state: "submitted" }),
      expect.objectContaining({ localDate: "2026-10-06", localTime: "02:00", code: "BACKUP_SCHEDULE_MISSED", missedSlots: 2, operationId: null }),
    ]);
  });
  it("starts a fresh accounting baseline for a legacy record and excludes disabled days", async () => {
    const f = await fixture();
    await f.enable();
    const file = path.join(f.manager, "backup-schedules", "test.json");
    const legacy = JSON.parse(await readFile(file, "utf8")); delete legacy.dailyFrom;
    await writeFile(file, JSON.stringify(legacy));
    f.setTime("2026-10-06T18:30:00Z");
    await f.service.tick();
    expect((await f.service.get("test")).runs).toEqual([]);
    await f.enable({ enabled: false });
    f.setTime("2026-10-09T17:59:00Z");
    await f.enable();
    await f.service.tick();
    f.setTime("2026-10-09T18:00:00Z");
    await f.service.tick();
    expect((await f.service.get("test")).runs).toEqual([expect.objectContaining({ localDate: "2026-10-10", state: "submitted" })]);
  });
  it("claims before dispatch and does not retry after manager restart", async () => {
    const f = await fixture(); await f.enable();
    f.create.mockImplementation(async () => {
      const raw = JSON.parse(await readFile(path.join(f.manager, "backup-schedules", "test.json"), "utf8"));
      expect(raw.runs[0].state).toBe("claimed"); expect(raw.daysByZone["Asia/Shanghai"]).toBe("2026-10-05");
      return { id: randomUUID(), state: "queued" } as Operation;
    });
    await f.service.tick(); const restarted = f.make(); await restarted.initialize(); await restarted.tick();
    expect(f.create).toHaveBeenCalledTimes(1); expect((await restarted.get("test")).runs[0]!.state).toBe("interrupted");
  });
  it("relinks a queued auto backup after schedule save fails and skips the next slot", async () => {
    const f = await fixture(true);
    await mkdir(path.join(f.server, "world"));
    await writeFile(path.join(f.server, "world", "level.dat"), "original");
    await writeFile(path.join(f.server, "server.properties"), "level-name=world\n");
    await f.enable({ intervalMinutes: 15 });
    let enter!: () => void, release!: () => void;
    const entered = new Promise<void>(resolve => { enter = resolve; });
    const held = new Promise<void>(resolve => { release = resolve; });
    const busy = f.operations.runExclusive("test", async () => { enter(); await held; });
    await entered;
    const save = restoreFiles.writeRestoreJson;
    let lostLink = false, operationId = "";
    const write = vi.spyOn(restoreFiles, "writeRestoreJson").mockImplementation(async (file, value) => {
      if (!lostLink && file === path.join(f.manager, "backup-schedules", "test.json") &&
          (value as { runs: { state: string }[] }).runs[0]?.state === "submitted") {
        lostLink = true;
        throw Object.assign(new Error("schedule link write failed"), { code: "EIO" });
      }
      await save(file, value);
    });
    try {
      f.setTime("2026-10-04T18:15:00Z");
      await f.service.tick();
      expect(lostLink).toBe(true);
      const interruptedWrite = (await f.service.get("test")).runs[0]!;
      expect(interruptedWrite).toMatchObject({ state: "claimed", operationId: null });
      const waiting = f.operations.waitingOperations("test");
      expect(waiting).toHaveLength(1);
      operationId = waiting[0]!.id;
      f.setTime("2026-10-04T18:30:00Z");
      await f.service.tick();
      expect((await f.service.get("test")).runs).toMatchObject([
        { state: "skipped", code: "BACKUP_SCHEDULE_OVERRUN" },
        { id: interruptedWrite.id, state: "submitted", operationId },
      ]);
      expect(f.operations.waitingOperations("test").map(item => item.id)).toEqual([operationId]);
    } finally { write.mockRestore(); release(); await busy; }
    await vi.waitFor(() => expect(f.operations.get(operationId)?.state).toBe("succeeded"));
    await f.service.tick();
    expect((await f.service.get("test")).runs[1]).toMatchObject({ state: "succeeded", operationId });
    expect(await f.actual.list("test")).toHaveLength(1);
  });
  it.each(["legacy", "restic", "different-request", "different-directory"])("recovers only the exact durable receipt when the schedule link was not written (%s)", async engine => {
    const f = await fixture();
    const store = new JsonOperationStore(f.manager);
    const first = new OperationService(store, f.clock, f.journal);
    await first.initialize();
    const backups = new BackupService(f.registry, first, f.journal, f.manager, f.clock);
    const target = { worldId: `worldv2-${randomUUID()}`, repositoryId: "a".repeat(64), directoryIdentity: "b".repeat(64) };
    const submit = vi.fn<NonNullable<ConstructorParameters<typeof BackupScheduleService>[6]>>((serverId, target, key, check) =>
      first.requestQueuedBackup(serverId, key, engine === "different-request" ? "different" : resticBackupRequestBody(target.worldId, target.repositoryId, true),
        async context => { await context.onResult?.({ resourceId: "c".repeat(64), rollbackAvailable: false,
          resticMetrics: { durationMs: 125, processedBytes: 42, transferredBytes: 21 },
          automaticResticTarget: engine === "different-directory" ? { ...target, directoryIdentity: "d".repeat(64) } : target }); }, check));
    const scheduler = new BackupScheduleService(f.registry, first, backups, f.manager, f.clock, () => true, submit);
    await mkdir(path.join(f.server, "world"));
    await writeFile(path.join(f.server, "world", "level.dat"), "original");
    await writeFile(path.join(f.server, "server.properties"), "level-name=world\n");
    const { revision, settings } = await scheduler.get("test");
    await scheduler.update("test", { revision, settings: { ...settings, enabled: true, ...(engine === "legacy" ? {} : { restic: target }) } });
    await scheduler.tick();
    const run = (await scheduler.get("test")).runs[0]!;
    await vi.waitFor(() => expect(first.get(run.operationId!)?.state).toBe("succeeded"));
    await scheduler.close();
    const file = path.join(f.manager, "backup-schedules", "test.json");
    const raw = JSON.parse(await readFile(file, "utf8"));
    Object.assign(raw.runs[0], { state: "claimed", operationId: null });
    await writeFile(file, JSON.stringify(raw));

    const reopened = new OperationService(new JsonOperationStore(f.manager), f.clock, f.journal);
    await reopened.initialize();
    const recovery = new BackupScheduleService(f.registry, reopened, backups, f.manager, f.clock, () => true, submit);
    await recovery.initialize(); await recovery.tick();
    const restored = (await recovery.get("test")).runs[0];
    expect(restored).toMatchObject(engine.startsWith("different")
      ? { state: "interrupted", operationId: null, code: "SCHEDULE_INTERRUPTED" }
      : { state: "succeeded", operationId: run.operationId, code: null });
    if (engine === "restic") expect(restored?.resticMetrics?.durationMs).toBe(125);
    if (engine === "legacy") expect(restored?.legacyMetrics?.sizeBytes).toBe(8);
    expect(submit).toHaveBeenCalledTimes(engine === "legacy" ? 0 : 1);
    expect(await reopened.storedOutcomes()).toHaveLength(1);
  });
  it.each(["2026-11-01T05:30:00Z", "2026-11-01T06:30:00Z"])("fall-back fold %s submits at most once", async (first) => {
    const f = await fixture(); await f.enable({ timezone: "America/New_York", localTime: "01:30" });
    f.setTime(first); await f.service.tick(); f.setTime("2026-11-01T06:30:20Z"); await f.service.tick();
    expect(f.create).toHaveBeenCalledTimes(1);
  });
  it("spring-forward missing minute is skipped with no backlog", async () => {
    const f = await fixture(); await f.enable({ timezone: "America/New_York", localTime: "02:30" });
    f.setTime("2027-03-14T06:30:00Z"); await f.service.tick(); f.setTime("2027-03-14T07:30:00Z"); await f.service.tick();
    expect(f.create).not.toHaveBeenCalled(); f.setTime("2027-03-15T06:30:00Z"); await f.service.tick(); expect(f.create).toHaveBeenCalledTimes(1);
  });
  it("clock rollback and same-day policy edit do not resubmit", async () => {
    const f = await fixture(); await f.enable(); await f.service.tick();
    f.setTime("2026-10-03T18:00:00Z"); await f.service.tick();
    await f.enable({ localTime: "03:00" }); f.setTime("2026-10-04T19:00:00Z"); await f.service.tick();
    expect(f.create).toHaveBeenCalledTimes(1);
  });
  it("canonicalizes timezone aliases to one claim namespace", async () => {
    const f = await fixture(); await f.enable({ timezone: "US/Eastern", localTime: "01:30" });
    expect((await f.service.get("test")).settings.timezone).toBe("America/New_York");
  });
  it("records skip and retains claim for unsafe/recovery/busy/no-active state", async () => {
    const f = await fixture(); await f.enable(); f.setActive(false); await f.service.tick();
    expect(f.create).not.toHaveBeenCalled(); expect((await f.service.get("test")).runs[0]).toMatchObject({ state: "skipped", code: "NO_ACTIVE_WORLD" });
    f.setActive(true); await f.service.tick(); expect(f.create).not.toHaveBeenCalled();
    f.setTime("2026-10-05T18:00:00Z"); f.create.mockRejectedValue(new DomainError(409, "OPERATION_CONFLICT", "busy"));
    await f.service.tick(); await f.service.tick(); expect(f.create).toHaveBeenCalledTimes(1);
    expect((await f.service.get("test")).runs[0]).toMatchObject({ state: "skipped", code: "OPERATION_CONFLICT" });
  });
  it("rejects stale revisions and invalid timezones", async () => {
    const f = await fixture(), original = await f.service.get("test"); await f.enable();
    await expect(f.service.update("test", { revision: original.revision, settings: original.settings })).rejects.toMatchObject({ code: "SCHEDULE_REVISION_CONFLICT" });
    await expect(f.enable({ timezone: "../../outside" })).rejects.toMatchObject({ code: "VALIDATION_ERROR" });
    await expect(f.enable({ localTime: "24:10" })).rejects.toMatchObject({ code: "VALIDATION_ERROR" });
  });
  it.each(["delete", "rollback"])("fails closed on %s of consumed day witness", async (mode) => {
    const f = await fixture(); await f.enable(); await f.service.tick();
    const file = path.join(f.manager, "backup-schedules", "test.json"), value = JSON.parse(await readFile(file, "utf8"));
    if (mode === "delete") delete value.daysByZone["Asia/Shanghai"]; else value.daysByZone["Asia/Shanghai"] = "2026-10-04";
    await writeFile(file, JSON.stringify(value)); const restarted = f.make();
    await restarted.initialize(); await restarted.tick();
    expect(f.create).toHaveBeenCalledTimes(1); await expect(restarted.get("test")).rejects.toMatchObject({ code: "SCHEDULE_STATE_UNSAFE" });
  });
  it.each(["root", "link", "corrupt"])("refuses %s replacement without overwriting evidence", async (mode) => {
    const f = await fixture(); await f.enable(); const file = path.join(f.manager, "backup-schedules", "test.json");
    if (mode === "root") { await rename(f.server, f.server + "-old"); await mkdir(f.server); }
    if (mode === "link") { const directory = path.dirname(file); await rename(directory, directory + "-old"); await symlink(directory + "-old", directory, process.platform === "win32" ? "junction" : "dir"); }
    if (mode === "corrupt") await writeFile(file, "not-json");
    await f.service.tick(); expect(f.create).not.toHaveBeenCalled(); await expect(f.service.get("test")).rejects.toMatchObject({ code: "SCHEDULE_STATE_UNSAFE" });
  });
  it("marks real stopped-world backup auto, preserves three dimensions and observes completion", async () => {
    const worldId = `worldv2-${randomUUID()}`, readActiveWorldId = vi.fn(async () => worldId);
    const f = await fixture(true, undefined, undefined, readActiveWorldId);
    await mkdir(path.join(f.server, "world", "DIM-1"), { recursive: true }); await mkdir(path.join(f.server, "world", "DIM1"));
    await writeFile(path.join(f.server, "server.properties"), "level-name=world\n");
    for (const file of ["level.dat", "DIM-1/marker", "DIM1/marker"]) await writeFile(path.join(f.server, "world", file), file);
    await f.enable(); await f.service.tick();
    const run = (await f.service.get("test")).runs[0]!;
    await vi.waitFor(() => expect(f.operations.get(run.operationId!)?.state).toBe("succeeded"));
    const [backup] = await f.actual.list("test"); expect(backup).toMatchObject({ kind: "auto", scope: "world-set", fileCount: 3, wasRunning: false });
    const restarted = f.make();
    await restarted.initialize();
    expect((await restarted.get("test")).runs[0]).toMatchObject({
      state: "succeeded", legacyMetrics: { durationMs: expect.any(Number), sizeBytes: backup!.sizeBytes, wasRunning: false, worldId }
    });
    expect(readActiveWorldId).toHaveBeenCalledWith("test", f.server, "world");
    expect(f.operations.worldTasks("test").recent).toContainEqual(expect.objectContaining({
      id: run.operationId, legacyMetrics: { durationMs: expect.any(Number), sizeBytes: backup!.sizeBytes, wasRunning: false, worldId }
    }));
  });
  it("close prevents new dispatch and does not replay a disabled plan", async () => {
    const f = await fixture(); await f.enable(); f.service.start(); await f.service.close(); await f.service.tick(); expect(f.create).not.toHaveBeenCalled();
  });
  it.each(["unchanged", "changed-world", "scheduler-closed"])("queues one scheduled restore-safe backup while the instance is busy (%s)", async scenario => {
    const f = await fixture(true);
    await mkdir(path.join(f.server, "world"));
    await writeFile(path.join(f.server, "world", "level.dat"), "original");
    await writeFile(path.join(f.server, "server.properties"), "level-name=world\n");
    await f.enable({ intervalMinutes: 15 });
    let enter!: () => void, release!: () => void;
    const entered = new Promise<void>(resolve => { enter = resolve; });
    const held = new Promise<void>(resolve => { release = resolve; });
    const busy = f.operations.runExclusive("test", async () => { enter(); await held; });
    await entered;
    let operationId = "";
    try {
      f.setTime("2026-10-04T18:15:00Z"); await f.service.tick();
      operationId = (await f.service.get("test")).runs[0]!.operationId!;
      expect(f.operations.get(operationId)).toMatchObject({ state: "queued", step: "waiting" });
      f.setTime("2026-10-04T18:30:00Z"); await f.service.tick();
      expect((await f.service.get("test")).runs[0]).toMatchObject({ state: "skipped", code: "BACKUP_SCHEDULE_OVERRUN" });
      expect(f.operations.waitingOperations("test")).toHaveLength(1);
      if (scenario === "changed-world") {
        await rename(path.join(f.server, "world"), path.join(f.server, "previous"));
        await mkdir(path.join(f.server, "world"));
        await writeFile(path.join(f.server, "world", "level.dat"), "original");
      }
      if (scenario === "scheduler-closed") await f.service.close();
    } finally { release(); await busy; }
    await vi.waitFor(() => expect(f.operations.get(operationId)?.state).toBe(scenario === "unchanged" ? "succeeded" : "failed"));
    if (scenario !== "unchanged") expect(f.operations.get(operationId)?.error?.code)
      .toBe(scenario === "changed-world" ? "WORLD_REVISION_CONFLICT" : "SCHEDULE_CLOSED");
    expect((await f.actual.list("test")).length).toBe(scenario === "unchanged" ? 1 : 0);
    expect(f.start).not.toHaveBeenCalled();
  });
  it("running instances skip by default and only stop/restart under saved explicit consent", async () => {
    const f = await fixture(true);
    await mkdir(path.join(f.server, "world")); await writeFile(path.join(f.server, "world", "level.dat"), "test-world");
    await writeFile(path.join(f.server, "server.properties"), "level-name=world\n"); f.state.state = "running"; f.state.ownership = "managed";
    await f.enable(); await f.service.tick(); expect(f.stop).not.toHaveBeenCalled(); expect(f.start).not.toHaveBeenCalled();
    expect((await f.service.get("test")).runs[0]).toMatchObject({ state: "skipped", code: "SERVER_MUST_BE_STOPPED" });
    await f.enable({ allowStop: true }); f.setTime("2026-10-05T18:00:00Z"); await f.service.tick();
    const id = (await f.service.get("test")).runs[0]!.operationId!;
    await vi.waitFor(() => expect(f.operations.get(id)?.state).toBe("succeeded"));
    expect(f.stop).toHaveBeenCalledTimes(1); expect(f.start).toHaveBeenCalledTimes(1); expect((await f.actual.list("test"))[0]).toMatchObject({ kind: "auto", restarted: true });
  });
  it("revalidates root identity in the queued callback before side effects", async () => {
    const f = await fixture(); await f.enable();
    f.create.mockImplementation(async (_server, _body, _key, preflight) => {
      await rename(f.server, f.server + "-old"); await mkdir(f.server);
      await expect(preflight!()).rejects.toMatchObject({ code: "SCHEDULE_STATE_UNSAFE" });
      throw new DomainError(409, "SCHEDULE_STATE_UNSAFE", "root changed");
    });
    await f.service.tick(); expect(await f.actual.list("test")).toEqual([]);
  });
  it("closing during submission blocks queued execution without filesystem effects", async () => {
    const f = await fixture(); await f.enable(); let close: Promise<void> | undefined;
    f.create.mockImplementation(async (_server, _body, _key, preflight) => {
      close = f.service.close(); await expect(preflight!()).rejects.toMatchObject({ code: "SCHEDULE_CLOSED" });
      throw new DomainError(409, "SCHEDULE_CLOSED", "closing");
    });
    await f.service.tick(); await close; expect(await f.actual.list("test")).toEqual([]);
    expect((await f.service.get("test")).runs[0]!.code).toBe("SCHEDULE_CLOSED");
  });
});
