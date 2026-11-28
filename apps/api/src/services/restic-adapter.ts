import { execFile } from "node:child_process";
import { lstat, mkdtemp, rmdir, unlink, writeFile } from "node:fs/promises";
import path from "node:path";
import { DomainError } from "./domain-errors.js";
import { readPrivatePropertiesFile } from "./properties-private-file.js";
import { assertResticBackupExit, isResticStorageFull } from "./restic-backup-result.js";
import { backupDirectoryIdentity } from "./backup-identity.js";

const release = {
  version: "0.20.0",
  sha256: "2683eb2b061f11568b9132ac0242f183ba4b3a0ed7630f1186a57e889c82a0e2",
  bytes: 40_002_560,
};
const unavailable = (reason: string) => new DomainError(503, "BACKUP_ENGINE_UNAVAILABLE", "restic is unavailable.", reason);

async function readRelease(executable: string): Promise<Buffer> {
  if (process.platform !== "win32" || process.arch !== "x64" ||
      !/^[A-Za-z]:\\/u.test(executable) || path.resolve(executable) !== executable ||
      path.extname(executable).toLowerCase() !== ".exe") throw unavailable("restic-unsupported-executable");
  try {
    const file = await readPrivatePropertiesFile(executable, release.bytes);
    if (file.bytes.length !== release.bytes || file.checksum !== release.sha256) throw unavailable("restic-release-hash-mismatch");
    return file.bytes;
  } catch (error) {
    if (error instanceof DomainError) throw error;
    throw unavailable("restic-artifact-unreadable");
  }
}

export async function inspectResticArtifact(executable: string): Promise<{ version: string; platform: "windows/amd64" }> {
  await readRelease(executable);
  return { version: release.version, platform: "windows/amd64" };
}

export type ResticCommand = "init" | "cat" | "backup" | "snapshots" | "tag" | "stats" | "restore" | "check" | "forget" | "prune";
// Explicit maintenance can read or repack the entire repository.
const maintenanceTimeoutMs = 24 * 60 * 60_000;

/** The private working copy is written from the exact verified bytes. Never
 * spawn the original pathname supplied during installation. */
export class ResticAdapter {
  private readonly active = new Set<Promise<string>>();
  private closing: Promise<void> | undefined;

  private constructor(private readonly executable: string, private readonly directoryIdentity: string,
    private readonly file: Awaited<ReturnType<typeof lstat>>) {}

  static async prepare(artifact: string, managerRoot: string): Promise<ResticAdapter> {
    const bytes = await readRelease(artifact);
    await backupDirectoryIdentity(managerRoot);
    const directory = await mkdtemp(path.join(managerRoot, "restic-engine-"));
    const executable = path.join(directory, "restic.exe");
    await writeFile(executable, bytes, { flag: "wx", mode: 0o700 });
    return new ResticAdapter(executable, await backupDirectoryIdentity(directory), await lstat(executable));
  }

  async run(repository: string, password: string, command: ResticCommand, args: readonly string[] = [],
    cwd?: string, signal?: AbortSignal): Promise<string> {
    if (this.closing) throw unavailable("restic-engine-closed");
    const task = this.execute(repository, password, command, args, cwd, signal);
    this.active.add(task);
    try { return await task; } finally { this.active.delete(task); }
  }

  close(): Promise<void> {
    this.closing ??= this.dispose();
    return this.closing;
  }

  private async dispose() {
    await Promise.allSettled(this.active);
    const directory = path.dirname(this.executable);
    // Only remove the file published by this engine; preserve anything unexpected.
    await this.verifyExecutable();
    await unlink(this.executable);
    await rmdir(directory);
  }

  private async verifyExecutable() {
    try {
      const stat = await lstat(this.executable);
      if (!stat.isFile() || stat.isSymbolicLink() || stat.nlink !== 1 || stat.ino !== this.file.ino || stat.dev !== this.file.dev ||
        stat.size !== this.file.size || stat.mtimeMs !== this.file.mtimeMs || stat.ctimeMs !== this.file.ctimeMs ||
        await backupDirectoryIdentity(path.dirname(this.executable)) !== this.directoryIdentity) throw unavailable("restic-engine-copy-changed");
    } catch { throw unavailable("restic-engine-copy-unavailable"); }
  }

  private async execute(repository: string, password: string, command: ResticCommand, args: readonly string[],
    cwd?: string, signal?: AbortSignal): Promise<string> {
    await this.verifyExecutable();
    return new Promise((resolve, reject) => {
      const timeout = command === "prune" || (command === "check" && args.includes("--read-data")) ? maintenanceTimeoutMs : 30 * 60_000;
      const child = execFile(this.executable, ["--no-cache", "--repo", repository, command, ...args], {
        cwd, shell: false, windowsHide: true, timeout, maxBuffer: 1024 * 1024, signal,
        env: { SystemRoot: process.env.SystemRoot, TEMP: process.env.TEMP, TMP: process.env.TMP, RESTIC_PASSWORD: password },
      }, (error, stdout, stderr) => {
        // AbortError can arrive before the process and its streams close.
        // Let the caller clean staging only once that process is gone.
        void closed.then(() => {
          if (!error) { resolve(stdout); return; }
          try {
            if (error.killed || signal?.aborted || error.code === "ERR_CHILD_PROCESS_STDIO_MAXBUFFER") {
              throw new DomainError(409, "BACKUP_INTEGRITY_FAILED", "The restic operation was interrupted.");
            }
            if (typeof error.code !== "number") throw unavailable("restic-spawn-failed");
            if (isResticStorageFull(error.code, stderr, args.includes("--json"))) {
              throw new DomainError(409, "BACKUP_STORAGE_LOW", "The backup destination is full.");
            }
            assertResticBackupExit(error.code);
            throw unavailable("restic-command-failed");
          } catch (failure) { reject(failure); }
        });
      });
      const closed = new Promise<void>(done => child.once("close", () => done()));
      child.stdin?.end();
    });
  }
}
