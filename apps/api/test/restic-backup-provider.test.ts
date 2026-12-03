import { mkdtemp, mkdir, readdir, rm, writeFile } from "node:fs/promises";
import { randomUUID } from "node:crypto";
import { tmpdir } from "node:os";
import path from "node:path";
import { describe, expect, it, vi } from "vitest";
import type { ResticAdapter } from "../src/services/restic-adapter.js";
import { ResticBackupProvider } from "../src/services/restic-backup-provider.js";
import { DomainError } from "../src/services/domain-errors.js";
import * as restoreFiles from "../src/services/restore-files.js";

describe("restic provider staging", () => {
  it("refuses to disconnect while work is active and closes the old provider to later work", async () => {
    const root = await mkdtemp(path.join(tmpdir(), "lt-restic-disconnect-"));
    let release!: () => void, entered!: () => void;
    const held = new Promise<void>(resolve => { release = resolve; });
    const started = new Promise<void>(resolve => { entered = resolve; });
    try {
      const repository = path.join(root, "repo");
      await mkdir(repository);
      await writeFile(path.join(repository, "config"), "fixture");
      const run = vi.fn<ResticAdapter["run"]>(async (_repo, _password, command) => {
        if (command === "cat") return JSON.stringify({ version: 2, id: "a".repeat(64) });
        entered();
        await held;
        return "[]";
      });
      const provider = await ResticBackupProvider.connect({ run }, { directory: repository, storageRoot: root, protectedRoots: [] }, "fixture");
      const world = { serverId: "test", worldId: "world" };
      const reading = provider.list(world);
      try {
        await started;
        expect(() => provider.disconnect()).toThrow(expect.objectContaining({ code: "BACKUP_REPOSITORY_LOCKED" }));
      } finally { release(); await reading; }
      provider.disconnect();
      await expect(provider.list(world)).rejects.toMatchObject({ code: "BACKUP_CREDENTIAL_UNAVAILABLE" });
      expect(run).toHaveBeenCalledTimes(2);
    } finally {
      await rm(root, { recursive: true, force: true });
    }
  });
  it.each(["aborted", "invalid-world", "too-large", "too-many-files", "unknown-size", "low-space"] as const)("bounds staging after %s and preserves neighbouring data", async outcome => {
    const root = await mkdtemp(path.join(tmpdir(), "lt-restic-provider-"));
    const capacity = outcome === "low-space" ? vi.spyOn(restoreFiles, "restoreCapacity")
      .mockRejectedValue(new DomainError(507, "RESTORE_STORAGE_LOW", "Fixture has insufficient space.")) : undefined;
    try {
      const repository = path.join(root, "repo"), staging = path.join(root, "staging");
      await mkdir(repository); await mkdir(staging);
      await writeFile(path.join(repository, "config"), "fixture");
      await writeFile(path.join(staging, "other-backup"), "keep");
      const snapshot = "b".repeat(64), controller = new AbortController();
      const run = vi.fn<ResticAdapter["run"]>(async (_repo, _password, command, args, _cwd, signal) => {
        if (command === "cat") return JSON.stringify({ version: 2, id: "a".repeat(64) });
        if (command === "snapshots") return JSON.stringify([{ id: snapshot, time: "2026-11-24T00:00:00Z", tags: args![2]!.split(",") }]);
        if (command === "stats") {
          expect(args).toEqual(["--json", "--mode", "restore-size", "--", snapshot]);
          return JSON.stringify({ snapshots_count: outcome === "unknown-size" ? 0 : 1,
            total_size: outcome === "too-large" ? 1001 : 1000, total_file_count: outcome === "too-many-files" ? 11 : 10 });
        }
        if (command === "restore") {
          await writeFile(path.join(args![2]!, "partial-world"), "partial");
          if (outcome === "aborted") {
            controller.abort();
            expect(signal?.aborted).toBe(true);
            throw new DomainError(409, "BACKUP_INTEGRITY_FAILED", "The restic operation was interrupted.");
          }
          return "";
        }
        throw new Error("unexpected engine command");
      });
      const provider = await ResticBackupProvider.connect({ run }, { directory: repository, storageRoot: root, protectedRoots: [staging] }, "fixture");
      const error = outcome === "too-large" || outcome === "too-many-files" ? "BACKUP_TOO_LARGE" :
        outcome === "low-space" ? "RESTORE_STORAGE_LOW" : "BACKUP_INTEGRITY_FAILED";
      if (outcome !== "aborted" && outcome !== "invalid-world") {
        await expect(provider.prepareRestore({ serverId: "test", worldId: "world" }, snapshot, staging,
          { bytes: 1000, entries: 10 }, controller.signal)).rejects.toMatchObject({ code: error });
        if (capacity) expect(capacity).toHaveBeenCalledExactlyOnceWith(staging, 1000);
        expect(await readdir(staging)).toEqual(["other-backup"]);
      }
      await expect(provider.restoreToStaging({ serverId: "test", worldId: "world" }, snapshot, staging,
        { bytes: 1000, entries: 10 }, controller.signal)).rejects.toMatchObject({ code: error });
      expect(await readdir(staging)).toEqual(["other-backup"]);
      expect(run.mock.calls.some(call => call[2] === "restore")).toBe(outcome === "aborted" || outcome === "invalid-world");
    } finally {
      capacity?.mockRestore();
      await rm(root, { recursive: true, force: true });
    }
  });
});

it("forgets only an exact eligible automatic snapshot and preserves protected, manual and unproven IDs", async () => {
  const root = await mkdtemp(path.join(tmpdir(), "lt-restic-retention-"));
  try {
    const repository = path.join(root, "repo");
    await mkdir(repository);
    await writeFile(path.join(repository, "config"), "fixture");
    const rows = [
      { id: "1".repeat(64), time: "2026-11-24T00:05:00Z", automatic: true, protected: false, confirmed: true },
      { id: "2".repeat(64), time: "2026-11-24T00:04:00Z", automatic: true, protected: false, confirmed: true },
      { id: "3".repeat(64), time: "2026-11-24T00:03:00Z", automatic: true, protected: true, confirmed: true },
      { id: "4".repeat(64), time: "2026-11-24T00:02:00Z", automatic: false, protected: false, confirmed: true },
      { id: "5".repeat(64), time: "2026-11-24T00:01:00Z", automatic: true, protected: false, confirmed: false },
    ].map(row => ({ ...row, op: randomUUID() }));
    const forgotten = new Set<string>();
    const run = vi.fn<ResticAdapter["run"]>(async (_repo, _password, command, args) => {
      if (command === "cat") return JSON.stringify({ version: 2, id: "a".repeat(64) });
      if (command === "forget") {
        expect(args![0]).toBe("--");
        for (const id of args!.slice(1)) forgotten.add(id);
        return "";
      }
      if (command === "snapshots") return JSON.stringify(rows.filter(row => !forgotten.has(row.id)).map(row => ({
        id: row.id, time: row.time, tags: [...args![2]!.split(","), `lt-operation-${row.op}`,
          row.automatic ? "lt-automatic" : "lt-manual", ...(row.protected ? ["lt-pinned"] : [])],
      })));
      throw new Error("unexpected engine command");
    });
    const provider = await ResticBackupProvider.connect({ run }, { directory: repository, storageRoot: root, protectedRoots: [] }, "fixture");
    const listed = await provider.list({ serverId: "test", worldId: "world" }, (operation, id) =>
      rows.some(row => row.op === operation && row.id === id && row.confirmed));
    expect(listed.map(item => item.origin)).toEqual(["automatic", "automatic", "unknown", "manual", "unknown"]);
    const count = await provider.retainAutomatic({ serverId: "test", worldId: "world" }, rows[0]!.id, 1,
      (operation, id) => rows.some(row => row.op === operation && row.id === id && row.confirmed));
    expect(count).toBe(1);
    expect([...forgotten]).toEqual([rows[1]!.id]);
  } finally {
    await rm(root, { recursive: true, force: true });
  }
});

it("locks the connected repository throughout maintenance and requires full verification after an interrupted prune", async () => {
  const root = await mkdtemp(path.join(tmpdir(), "lt-restic-maintenance-"));
  let release!: () => void;
  const held = new Promise<void>(resolve => { release = resolve; });
  try {
    const repository = path.join(root, "repo"), managerRoot = path.join(root, "manager");
    await mkdir(repository); await mkdir(managerRoot);
    await writeFile(path.join(repository, "config"), "fixture");
    let failPrune = true;
    const run = vi.fn<ResticAdapter["run"]>(async (_repo, _password, command) => {
      if (command === "cat") return JSON.stringify({ version: 2, id: "a".repeat(64) });
      if (command === "prune" && failPrune) { await held; throw new Error("interrupted native process"); }
      return "";
    });
    const connect = () => ResticBackupProvider.connect({ run }, { directory: repository, storageRoot: root, protectedRoots: [managerRoot] },
      "fixture", { managerRoot });
    const provider = await connect();
    expect(await provider.maintenanceStatus()).toEqual({ state: "idle" });
    expect(await provider.startMaintenance("prune", () => {})).toBe("pruning");
    await expect(provider.check()).rejects.toMatchObject({ code: "BACKUP_REPOSITORY_LOCKED" });
    await expect(provider.startMaintenance("verify", () => {})).rejects.toMatchObject({ code: "BACKUP_REPOSITORY_LOCKED" });
    release();
    await provider.waitForMaintenance();
    const reopened = await connect();
    expect(await reopened.maintenanceStatus()).toEqual({ state: "inspection-required", code: "BACKUP_MAINTENANCE_FAILED" });
    await expect(reopened.startMaintenance("prune", () => {})).rejects.toMatchObject({ code: "BACKUP_MAINTENANCE_INSPECTION_REQUIRED" });
    expect(await reopened.startMaintenance("verify", () => {})).toBe("checking");
    await reopened.waitForMaintenance();
    expect(run).toHaveBeenCalledWith(repository, "fixture", "check", ["--read-data"], undefined, undefined);
    expect(await reopened.maintenanceStatus()).toEqual({ state: "verified" });
    failPrune = false;
    await reopened.startMaintenance("prune", () => {});
    await reopened.waitForMaintenance();
    expect(await reopened.maintenanceStatus()).toEqual({ state: "completed" });
  } finally {
    release();
    await rm(root, { recursive: true, force: true });
  }
});
