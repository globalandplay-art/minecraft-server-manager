import { mkdir, mkdtemp, rename, rm } from "node:fs/promises";
import { randomUUID } from "node:crypto";
import path from "node:path";
import { backupDirectoryIdentity, directoryObjectIdentity } from "./backup-identity.js";
import { prepareStagedWorldZip, worldZipStagingLimits } from "./backup-export-service.js";
import { DomainError } from "./domain-errors.js";
import { missingFile, syncRestoreDirectory } from "./restore-files.js";

type RestoreSnapshot = (directory: string, limits: typeof worldZipStagingLimits, signal: AbortSignal) => Promise<unknown>;
type Prepared = {
  serverId: string;
  id: string;
  cleanup: () => Promise<void>;
  open: Awaited<ReturnType<typeof prepareStagedWorldZip>>;
};

/** One verified ZIP per Manager session, kept outside both the world and repository. */
export class ResticSnapshotExport {
  private prepared: Prepared | undefined;
  private active: Promise<void> | undefined;
  private readonly shutdown = new AbortController();

  constructor(private readonly managerRoot: string) {}

  /** Preserve an abandoned export in a private sibling so a new one can run. */
  async quarantine(admit: () => void): Promise<"quarantined" | "already-clear"> {
    const finish = this.begin();
    try {
      admit();
      if (this.prepared) throw new DomainError(409, "OPERATION_CONFLICT", "The current export is still available.");
      const workspace = this.workspace();
      const rootIdentity = await backupDirectoryIdentity(this.managerRoot);
      let identity: string;
      try { identity = await directoryObjectIdentity(workspace); }
      catch (error) { if (missingFile(error)) return "already-clear"; throw error; }

      const saved = await mkdtemp(path.join(this.managerRoot, "restic-export-quarantine-"));
      const target = path.join(saved, "workspace");
      await backupDirectoryIdentity(saved);
      if (await backupDirectoryIdentity(this.managerRoot) !== rootIdentity ||
          await directoryObjectIdentity(workspace) !== identity) {
        throw new DomainError(409, "EXPORT_LAYOUT_UNSAFE", "The restic export workspace changed.");
      }
      this.shutdown.signal.throwIfAborted();
      admit();
      await rename(workspace, target);
      if (await directoryObjectIdentity(target) !== identity) {
        throw new DomainError(409, "EXPORT_LAYOUT_UNSAFE", "The restic export workspace changed.");
      }
      await syncRestoreDirectory(saved);
      await syncRestoreDirectory(this.managerRoot);
      return "quarantined";
    } finally { finish(); }
  }

  async prepare(serverId: string, snapshotId: string, restore: RestoreSnapshot, signal: AbortSignal) {
    const finish = this.begin();
    signal = AbortSignal.any([signal, this.shutdown.signal]);
    let cleanup: Prepared["cleanup"] | undefined;
    try {
      await this.clear();
      await backupDirectoryIdentity(this.managerRoot);
      const directory = this.workspace();
      try { await mkdir(directory, { mode: 0o700 }); }
      catch (error) {
        if ((error as NodeJS.ErrnoException).code !== "EEXIST") throw error;
        throw new DomainError(409, "EXPORT_WORKSPACE_INSPECTION_REQUIRED",
          "An interrupted restic export workspace needs inspection before another export.");
      }
      const identity = await backupDirectoryIdentity(directory);
      cleanup = async () => {
        if (await backupDirectoryIdentity(directory).catch(() => null) !== identity) {
          throw new DomainError(409, "EXPORT_LAYOUT_UNSAFE", "The restic export workspace changed.");
        }
        await rm(directory, { recursive: true });
      };
      const payload = path.join(directory, "payload");
      await mkdir(payload, { mode: 0o700 });
      const payloadIdentity = await backupDirectoryIdentity(payload);
      await restore(payload, worldZipStagingLimits, signal);
      signal.throwIfAborted();
      if (await backupDirectoryIdentity(directory) !== identity || await backupDirectoryIdentity(payload) !== payloadIdentity) {
        throw new DomainError(409, "EXPORT_LAYOUT_UNSAFE", "The restic export workspace changed.");
      }
      const open = await prepareStagedWorldZip(directory, snapshotId, { signal });
      signal.throwIfAborted();
      if (await backupDirectoryIdentity(directory) !== identity || await backupDirectoryIdentity(payload) !== payloadIdentity) {
        throw new DomainError(409, "EXPORT_LAYOUT_UNSAFE", "The restic export workspace changed.");
      }
      await rm(payload, { recursive: true });
      const id = randomUUID();
      this.prepared = { id, serverId, cleanup, open: async signal => {
        if (await backupDirectoryIdentity(directory) !== identity) {
          throw new DomainError(409, "EXPORT_LAYOUT_UNSAFE", "The restic export workspace changed.");
        }
        return open(signal);
      } };
      cleanup = undefined;
      return id;
    } finally {
      try { await cleanup?.(); }
      finally { finish(); }
    }
  }

  async download(serverId: string, id: string, signal: AbortSignal) {
    const prepared = this.prepared;
    if (!prepared || prepared.id !== id || prepared.serverId !== serverId) {
      throw new DomainError(404, "NOT_FOUND", "Prepare the restic ZIP export in this Manager session.");
    }
    const finish = this.begin();
    try {
      const artifact = await prepared.open(AbortSignal.any([signal, this.shutdown.signal]));
      artifact.stream.once("close", finish);
      return artifact;
    } catch (error) {
      finish();
      throw error;
    }
  }

  async close() {
    this.shutdown.abort();
    await this.active;
    await this.clear();
  }

  private begin() {
    this.shutdown.signal.throwIfAborted();
    if (this.active) throw new DomainError(409, "OPERATION_CONFLICT", "A restic ZIP export is already in progress.");
    let release!: () => void;
    this.active = new Promise<void>(resolve => { release = resolve; });
    return () => { this.active = undefined; release(); };
  }

  private workspace() { return path.join(this.managerRoot, "restic-export-workspace"); }

  private async clear() {
    await this.prepared?.cleanup();
    this.prepared = undefined;
  }
}
