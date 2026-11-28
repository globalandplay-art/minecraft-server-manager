import { randomUUID } from "node:crypto";
import { expect, it, vi } from "vitest";
import { OperationService } from "../src/services/operation-service.js";
import { MemoryOperationStore } from "../src/services/operation-store.js";
import { DomainError } from "../src/services/domain-errors.js";

const clock = { now: () => new Date("2026-11-24T00:00:00Z") };
const check = async () => {};
function gate() {
  let release!: () => void;
  const waiting = new Promise<void>(done => { release = done; });
  return { waiting, release };
}

it("holds five FIFO backups for one instance, allows cancellation and leaves other instances independent", async () => {
  const service = new OperationService(new MemoryOperationStore(), clock);
  await service.initialize();
  const held = gate();
  const active = await service.requestBackup("one", randomUUID(), "active", () => held.waiting);
  const order: number[] = [];
  const keys = Array.from({ length: 5 }, () => randomUUID());
  const submit = (index: number) => index === 2
    ? service.requestQueuedWorldOperation("one", keys[index]!, String(index), async () => { order.push(index); }, check, "world-activate")
    : service.requestQueuedBackup("one", keys[index]!, String(index), async () => { order.push(index); }, check);
  try {
    const waiting = await Promise.all(keys.map((_, index) => submit(index)));
    expect(waiting.every(item => item.state === "queued" && item.step === "waiting")).toBe(true);
    expect(service.worldTasks("one").active).toMatchObject({ id: active.id, kind: "backup" });
    expect(service.worldTasks("two")).toEqual({ items: [], active: null, recent: [] });
    expect(service.waitingOperations("one").map(item => item.id)).toEqual(waiting.map(item => item.id));
    expect(service.waitingBackups("one")).toHaveLength(4);
    expect((await submit(0)).id).toBe(waiting[0]!.id);
    await expect(service.requestQueuedBackup("one", randomUUID(), "overflow", check, check)).rejects.toMatchObject({ code: "QUEUE_FULL" });
    await expect(service.cancelWaitingBackup("two", waiting[1]!.id)).rejects.toMatchObject({ code: "OPERATION_CONFLICT" });
    await expect(service.cancelWaitingBackup("one", waiting[2]!.id)).rejects.toMatchObject({ code: "OPERATION_CONFLICT" });
    const other = await service.requestQueuedBackup("two", randomUUID(), "other", check, check);
    expect(other.step).toBe("queued");
    expect(await service.cancelWaitingBackup("one", waiting[1]!.id)).toMatchObject({ state: "interrupted", step: "cancelled" });
    expect(service.getServerState("one").activeOperationId).toBe(active.id);
    held.release();
    await vi.waitFor(() => {
      expect(service.get(waiting[4]!.id)?.state).toBe("succeeded");
      expect(service.getServerState("one").activeOperationId).toBeNull();
    });
    expect(order).toEqual([0, 2, 3, 4]);
    expect(service.worldTasks("one").recent).toEqual(expect.arrayContaining([
      expect.objectContaining({ id: waiting[1]!.id, step: "cancelled" }),
      expect.objectContaining({ id: waiting[4]!.id, state: "succeeded" }),
    ]));
    expect(service.worldTasks("one").recent.every(op => op.id !== other.id)).toBe(true);
  } finally { held.release(); await service.closeBackupQueue(); }
});

it("does not replay undispatched backups or add a recovery cause when Manager restarts", async () => {
  const store = new MemoryOperationStore();
  const service = new OperationService(store, clock);
  await service.initialize();
  const held = gate(), entered = gate();
  const exclusive = service.runExclusive("one", async () => { entered.release(); await held.waiting; });
  const run = vi.fn(check);
  try {
    await entered.waiting;
    const operation = await service.requestQueuedBackup("one", randomUUID(), "waiting", run, check);
    const replacement = await service.requestQueuedWorldOperation("one", randomUUID(), "replacement", run, check, "world-replace");
    const archive = await service.requestQueuedWorldOperation("one", randomUUID(), "archive", run, check, "world-archive");
    const preparation = await service.requestQueuedWorldOperation("one", randomUUID(), "prepare", run, check, "world-create");
    const cancelled = await service.requestQueuedWorldOperation("one", randomUUID(), "cancelled", run, check, "world-activate");
    await service.cancelWaitingOperation("one", cancelled.id);
    const imported = await service.requestQueuedWorldOperation("one", randomUUID(), "import", run, check, "world-import");
    expect((await store.list())[0]?.operation).toMatchObject({ id: operation.id, step: "waiting" });
    await service.closeBackupQueue();
    const restarted = new OperationService(store, clock);
    await restarted.initialize();
    expect(restarted.get(operation.id)).toMatchObject({ state: "interrupted", error: { code: "BACKUP_QUEUE_RESTARTED" } });
    expect(restarted.get(replacement.id)).toMatchObject({ state: "interrupted", error: { code: "WORLD_QUEUE_RESTARTED" } });
    expect(restarted.get(archive.id)).toMatchObject({ state: "interrupted", error: { code: "WORLD_QUEUE_RESTARTED" } });
    expect(restarted.get(preparation.id)).toMatchObject({ state: "interrupted", error: { code: "WORLD_QUEUE_RESTARTED" } });
    expect(restarted.get(imported.id)).toMatchObject({ state: "interrupted", error: { code: "WORLD_QUEUE_RESTARTED" } });
    expect(restarted.get(cancelled.id)).toMatchObject({ state: "interrupted", step: "cancelled" });
    expect(restarted.getServerState("one")).toEqual({ activeOperationId: null, recoveryRequired: false });
    expect(restarted.worldTasks("one")).toMatchObject({ items: [], active: null, recent: expect.arrayContaining([
      expect.objectContaining({ id: imported.id, error: expect.objectContaining({ code: "WORLD_QUEUE_RESTARTED" }) }),
      expect.objectContaining({ id: cancelled.id, step: "cancelled" }),
    ]) });
    expect(run).not.toHaveBeenCalled();
  } finally { held.release(); await exclusive; }
});

it("rejects a changed waiting target before running and waits for active backup ownership at close", async () => {
  const service = new OperationService(new MemoryOperationStore(), clock);
  await service.initialize();
  const first = gate(), second = gate();
  let revision = 1;
  const run = vi.fn(check);
  try {
    await service.requestQueuedBackup("one", randomUUID(), "first", () => first.waiting, check);
    const stale = await service.requestQueuedBackup("one", randomUUID(), "stale", run, async () => {
      if (revision !== 1) throw new DomainError(409, "WORLD_REVISION_CONFLICT", "world changed");
    });
    const last = await service.requestQueuedBackup("one", randomUUID(), "last", () => second.waiting, check);
    revision = 2;
    first.release();
    await vi.waitFor(() => expect(service.get(last.id)?.state).toBe("running"));
    expect(service.get(stale.id)).toMatchObject({ state: "failed", error: { code: "WORLD_REVISION_CONFLICT" } });
    expect(run).not.toHaveBeenCalled();
    let closed = false;
    const close = service.closeBackupQueue().then(() => { closed = true; });
    await new Promise<void>(resolve => setImmediate(resolve));
    expect(closed).toBe(false);
    second.release();
    await close;
    expect(service.get(last.id)?.state).toBe("succeeded");
  } finally { first.release(); second.release(); await service.closeBackupQueue(); }
});
