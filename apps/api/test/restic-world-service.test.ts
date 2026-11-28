import path from "node:path";
import { expect, it, vi } from "vitest";
import type { LocalMinecraftServerAdapter } from "../src/adapters/contract.js";
import { AdapterRegistry } from "../src/adapters/registry.js";
import type { OperationService } from "../src/services/operation-service.js";
import type { ResticBackupProvider } from "../src/services/restic-backup-provider.js";
import { ResticWorldService } from "../src/services/restic-world-service.js";
import type { WorldImportUploadService } from "../src/services/world-import-upload-service.js";
import type { WorldLibraryStore } from "../src/services/world-library-store.js";

it("stages a retired snapshot for in-place restore only in the same slot and rechecks authorization", async () => {
  const root = path.resolve("synthetic-server"), staging = path.resolve("synthetic-staging", "world");
  const serverId = "server-a", worldId = "retired-a", snapshotId = "b".repeat(64);
  const status = vi.fn(async () => ({ state: "stopped", ownership: "none", recoveryRequired: false }));
  const adapter = { serverId, mode: "local", getStatus: status, plan: { rootPath: root,
    serverInfo: { type: "vanilla", minecraftVersion: "26.3" } } } as unknown as LocalMinecraftServerAdapter;
  let activeName = "different-world";
  const library = { list: async () => ({ state: "ready", activeWorldId: "active-a",
    items: [{ state: "retired", worldId, levelName: "world" }, { state: "present", worldId: "active-a", levelName: activeName }] }) } as unknown as WorldLibraryStore;
  const restore = vi.fn();
  const prepareRestore = vi.fn(async () => restore);
  const provider = { assertWorkAvailable() {}, prepareRestore } as unknown as ResticBackupProvider;
  let allocated = 0;
  const uploads = {
    stageRestoredWorld: async (_server: string, prepare: (root: string) => Promise<(target: string) => Promise<void>>) => {
      const execute = await prepare(path.dirname(staging));
      allocated++;
      return execute(staging);
    },
  } as unknown as WorldImportUploadService;
  const service = new ResticWorldService(new AdapterRegistry([adapter]), {} as OperationService, { snapshot: () => null }, library, provider);
  const signal = new AbortController().signal;
  const stage = (mode: "independent" | "replace", admit = () => {}) => service.stageRestore(serverId, worldId, snapshotId, mode, uploads, signal, admit);

  await expect(stage("replace")).rejects.toMatchObject({ code: "WORLD_REVISION_CONFLICT" });
  status.mockResolvedValueOnce({ state: "running", ownership: "managed", recoveryRequired: false });
  await expect(stage("independent")).rejects.toMatchObject({ code: "SERVER_MUST_BE_STOPPED" });
  await expect(stage("independent", () => { throw new Error("admission-revoked"); })).rejects.toThrow("admission-revoked");
  prepareRestore.mockRejectedValueOnce(new Error("snapshot-too-large"));
  await expect(stage("independent")).rejects.toThrow("snapshot-too-large");
  expect(restore).not.toHaveBeenCalled();
  expect(allocated).toBe(0);

  await stage("independent");
  expect(restore).toHaveBeenCalledOnce();
  expect(prepareRestore).toHaveBeenLastCalledWith({ serverId, worldId, levelName: "world", directory: path.join(root, "world") },
    snapshotId, path.dirname(staging), { targetName: "world", bytes: 2 * 1024 ** 3, entries: 10_000 }, signal);
  expect(restore).toHaveBeenCalledWith(path.dirname(staging));
  activeName = "world";
  await stage("replace");
  expect(restore).toHaveBeenCalledTimes(2);
  expect(restore.mock.calls[1]).toEqual(restore.mock.calls[0]);
});
