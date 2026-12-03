import { createHash } from "node:crypto";
import { mkdir, mkdtemp, readdir, rm, statfs } from "node:fs/promises";
import path from "node:path";
import { backupDirectoryIdentity } from "./backup-identity.js";
import { DomainError } from "./domain-errors.js";
import type { ResticAdapter, ResticCommand } from "./restic-adapter.js";
import { verifyResticBackupResult } from "./restic-backup-result.js";
import { assertResticRepositoryLocation, observeResticRepository, verifyBoundResticRepository, type ResticRepositoryBinding } from "./restic-repository-binding.js";
import { readWorldVersion } from "./world-inventory-service.js";
import { ResticMaintenanceStore, type MaintenanceState, type MaintenanceStatus } from "./restic-maintenance-store.js";
import { restoreCapacity } from "./restore-files.js";

const complete = "lt-complete";
const id = /^[0-9a-f]{64}$/u;
const uuid = /^[0-9a-f]{8}(?:-[0-9a-f]{4}){3}-[0-9a-f]{12}$/u;
const invalid = () => new DomainError(409, "BACKUP_INTEGRITY_FAILED", "The restic snapshot could not be verified.");
const busy = () => new DomainError(409, "BACKUP_REPOSITORY_LOCKED", "The restic repository has another active operation.");

type WorldScope = Readonly<{ serverId: string; worldId: string }>;
type World = WorldScope & Readonly<{ directory: string }>;
type Snapshot = Readonly<{ snapshotId: string; createdAt: string; parentId: string | null; origin?: "automatic" | "manual" | "unknown";
  processedBytes: number | null; transferredBytes: number | null }>;
type TaggedSnapshot = Snapshot & { tags: string[] };
type Repository = Readonly<{ directory: string; storageRoot: string; protectedRoots: readonly string[] }>;
type Engine = Pick<ResticAdapter, "run">;
type RestoreLimits = Readonly<{ bytes: number; entries: number; targetName?: "world" }>;

function worldTag(world: WorldScope): string {
  const scope = createHash("sha256").update(JSON.stringify([world.serverId, world.worldId])).digest("hex");
  return `lt-world-${scope}`;
}
const byteCount = (value: unknown): number | null =>
  typeof value === "number" && Number.isSafeInteger(value) && value >= 0 ? value : null;

export class ResticBackupProvider {
  #workers = 0;
  #maintenance: "pruning" | "checking" | undefined;
  #maintenanceTask: Promise<void> | undefined;
  private constructor(private readonly engine: Engine, private readonly repository: Repository,
    readonly binding: ResticRepositoryBinding, private password: string, private readonly maintenanceStore?: ResticMaintenanceStore) {}

  static async connect(engine: Engine, settings: Repository, password: string,
    options: { initialize?: boolean; expected?: ResticRepositoryBinding; managerRoot?: string } = {}): Promise<ResticBackupProvider> {
    if (!password.trim() || Buffer.byteLength(password) > 1024 || /[\x00\r\n]/u.test(password)) {
      throw new DomainError(409, "BACKUP_CREDENTIAL_UNAVAILABLE", "Enter the restic repository password.");
    }
    const repository = { ...settings, protectedRoots: [...settings.protectedRoots] };
    const { directory, storageRoot, protectedRoots } = repository;
    if (options.initialize) {
      await assertResticRepositoryLocation(directory, storageRoot, protectedRoots);
      if (options.expected || (await readdir(directory)).length) {
        throw new DomainError(409, "BACKUP_REPOSITORY_UNAVAILABLE", "Initialize restic in an empty directory.");
      }
      await engine.run(directory, password, "init");
    }
    const binding = await observeResticRepository(directory, storageRoot, protectedRoots,
      repo => engine.run(repo, password, "cat", ["config"]), options.expected);
    const store = options.managerRoot ? await ResticMaintenanceStore.open(options.managerRoot, binding) : undefined;
    return new ResticBackupProvider(engine, repository, Object.freeze(binding), password, store);
  }

  clearCredential(): void { this.password = ""; }

  disconnect(): void {
    if (this.#maintenance || this.#workers) throw busy();
    this.clearCredential();
  }

  async waitForMaintenance(): Promise<void> { await this.#maintenanceTask; }

  assertWorkAvailable(): void {
    if (!this.password) throw new DomainError(409, "BACKUP_CREDENTIAL_UNAVAILABLE", "Connect the restic repository for this Manager session.");
    if (this.#maintenance) throw busy();
  }

  async maintenanceStatus(): Promise<MaintenanceStatus> {
    return this.#maintenance ? { state: this.#maintenance } : this.requireMaintenanceStore().read();
  }

  private requireMaintenanceStore(): ResticMaintenanceStore {
    if (!this.maintenanceStore) throw new DomainError(503, "BACKUP_ENGINE_UNAVAILABLE", "Repository maintenance is unavailable.");
    return this.maintenanceStore;
  }

  async startMaintenance(action: "prune" | "verify", admit: () => void): Promise<MaintenanceState> {
    this.assertWorkAvailable();
    if (this.#workers) throw busy();
    const store = this.requireMaintenanceStore();
    const running = action === "prune" ? "pruning" : "checking";
    this.#maintenance = running;
    try {
      await this.verifyRepository();
      const previous = await store.read();
      if (action === "prune" && previous.state === "inspection-required") {
        throw new DomainError(409, "BACKUP_MAINTENANCE_INSPECTION_REQUIRED", "Verify repository data before pruning again.");
      }
      admit();
      await store.save("inspection-required");
      this.#maintenanceTask = this.finishMaintenance(action, store);
      return running;
    } catch (error) {
      this.#maintenance = undefined;
      throw error;
    }
  }

  private async finishMaintenance(action: "prune" | "verify", store: ResticMaintenanceStore): Promise<void> {
    try {
      await this.verifyRepository();
      if (action === "prune") await this.run("prune", []);
      await this.run("check", action === "verify" ? ["--read-data"] : []);
      await this.verifyRepository();
      await store.save(action === "prune" ? "completed" : "verified");
    } catch (error) {
      // The durable inspection marker remains in place on child/host failure.
      const code = error instanceof DomainError && /^[A-Z_]{1,64}$/u.test(error.code) ? error.code : "BACKUP_MAINTENANCE_FAILED";
      await store.save("inspection-required", code).catch(() => undefined);
    } finally {
      this.#maintenance = undefined;
      this.#maintenanceTask = undefined;
    }
  }

  private async withRepositoryWork<T>(action: () => Promise<T>): Promise<T> {
    this.assertWorkAvailable();
    this.#workers++;
    try { return await action(); }
    finally { this.#workers--; }
  }

  private run(command: ResticCommand, args: readonly string[], cwd?: string, signal?: AbortSignal): Promise<string> {
    if (!this.password) throw new DomainError(409, "BACKUP_CREDENTIAL_UNAVAILABLE", "Enter the restic repository password.");
    return this.engine.run(this.binding.directory, this.password, command, args, cwd, signal);
  }

  private verifyRepository(additionalRoot?: string): Promise<void> {
    const { storageRoot, protectedRoots } = this.repository;
    return verifyBoundResticRepository(this.binding, storageRoot, additionalRoot ? [...protectedRoots, additionalRoot] : protectedRoots);
  }

  private async snapshots(tag: string, operationTag?: string, signal?: AbortSignal): Promise<TaggedSnapshot[]> {
    const tags = [tag, complete, ...(operationTag ? [operationTag] : [])].join(",");
    const output = await this.run("snapshots", ["--json", "--tag", tags], undefined, signal);
    try {
      const values: unknown = JSON.parse(output);
      if (!Array.isArray(values)) throw invalid();
      return values.map((value: { id?: string; time?: string; parent?: string; tags?: string[];
        summary?: { total_bytes_processed?: number; data_added_packed?: number } }) => {
        if (!value || typeof value.id !== "string" || !id.test(value.id) ||
            typeof value.time !== "string" || !Number.isFinite(Date.parse(value.time)) ||
            !Array.isArray(value.tags) || value.tags.some(entry => typeof entry !== "string") ||
            !tags.split(",").every(entry => value.tags!.includes(entry))) throw invalid();
        return { snapshotId: value.id, createdAt: value.time, tags: value.tags,
          parentId: typeof value.parent === "string" && id.test(value.parent) ? value.parent : null,
          processedBytes: byteCount(value.summary?.total_bytes_processed), transferredBytes: byteCount(value.summary?.data_added_packed) };
      });
    } catch { throw invalid(); }
  }

  list(world: WorldScope, confirm?: (operationId: string, snapshotId: string, origin: "automatic" | "manual") => boolean): Promise<Snapshot[]> {
    return this.withRepositoryWork(() => this.listWork(world, confirm));
  }

  private async listWork(world: WorldScope, confirm: Parameters<ResticBackupProvider["list"]>[1]): Promise<Snapshot[]> {
    await this.verifyRepository();
    return (await this.snapshots(worldTag(world))).map(({ snapshotId, createdAt, parentId, processedBytes, transferredBytes, tags }) => {
      const operationId = tags.find(tag => tag.startsWith("lt-operation-"))?.slice("lt-operation-".length);
      const origin = tags.includes("lt-automatic") ? "automatic" : tags.includes("lt-manual") ? "manual" : undefined;
      const verified = tags.length === 4 && operationId && uuid.test(operationId) && origin && confirm?.(operationId, snapshotId, origin);
      return { snapshotId, createdAt, parentId, processedBytes, transferredBytes, origin: verified ? origin : "unknown" };
    });
  }

  /** Only full snapshot IDs with exact LT automatic tags and a matching
   * durable operation result can be forgotten. Restic manages repository locks. */
  retainAutomatic(world: WorldScope, newestId: string, keep: number,
    confirmed: (operationId: string, snapshotId: string) => boolean): Promise<number> {
    return this.withRepositoryWork(() => this.retainWork(world, newestId, keep, confirmed));
  }

  private async retainWork(world: WorldScope, newestId: string, keep: number,
    confirmed: (operationId: string, snapshotId: string) => boolean): Promise<number> {
    await this.verifyRepository();
    const tag = worldTag(world);
    const snapshots = await this.snapshots(tag);
    const eligible = snapshots.filter(snapshot => {
      const operation = snapshot.tags.find(value => value.startsWith("lt-operation-"))?.slice("lt-operation-".length);
      return snapshot.tags.length === 4 && snapshot.tags.includes("lt-automatic") &&
        operation !== undefined && uuid.test(operation) && confirmed(operation, snapshot.snapshotId);
    }).sort((a, b) => Date.parse(b.createdAt) - Date.parse(a.createdAt));
    if (!eligible.some(snapshot => snapshot.snapshotId === newestId)) throw invalid();
    const cutoff = eligible[keep - 1];
    if (!cutoff) return 0;
    const remove = eligible.slice(keep).filter(snapshot =>
      snapshot.snapshotId !== newestId && Date.parse(snapshot.createdAt) < Date.parse(cutoff.createdAt)).reverse().slice(0, 32);
    if (!remove.length) return 0;
    await this.verifyRepository();
    try {
      await this.run("forget", ["--", ...remove.map(snapshot => snapshot.snapshotId)]);
      const remaining = new Set((await this.snapshots(tag)).map(snapshot => snapshot.snapshotId));
      if (remove.some(snapshot => remaining.has(snapshot.snapshotId)) ||
          snapshots.some(snapshot => !remove.includes(snapshot) && !remaining.has(snapshot.snapshotId))) throw invalid();
    } catch {
      throw new DomainError(409, "BACKUP_RETENTION_UNKNOWN", "The result of restic snapshot cleanup needs inspection.");
    }
    return remove.length;
  }

  check(): Promise<void> {
    return this.withRepositoryWork(async () => {
      await this.verifyRepository();
      await this.run("check", []);
      await this.verifyRepository();
    });
  }

  /** Invoke within the existing instance operation lock, with a stopped,
   * registered world directory resolved by the caller. */
  backup(world: World, operationId: string, signal?: AbortSignal, origin: "manual" | "automatic" = "manual") {
    return this.withRepositoryWork(() => this.backupWork(world, operationId, signal, origin));
  }

  private async backupWork(world: World, operationId: string, signal: AbortSignal | undefined, origin: "manual" | "automatic") {
    if (!uuid.test(operationId)) throw invalid();
    // The actual source must also be outside the repository, even if the
    // protected-roots list was built before another instance was registered.
    await this.verifyRepository(world.directory);
    if (await readWorldVersion(world.directory) === null) throw invalid();
    const volume = await statfs(this.binding.directory, { bigint: true });
    if (volume.bavail * volume.bsize < 16n * 1024n * 1024n) {
      throw new DomainError(409, "BACKUP_STORAGE_LOW", "The backup destination is full.");
    }
    const operationTag = `lt-operation-${operationId}`, tag = worldTag(world);
    const previous = (await this.snapshots(tag, undefined, signal)).sort((a, b) => Date.parse(b.createdAt) - Date.parse(a.createdAt))[0];
    const parent = previous ? ["--parent", previous.snapshotId] : ["--force"];
    const output = await this.run("backup", ["--json", "--quiet", ...parent, "--tag", tag,
      "--tag", operationTag, "--tag", `lt-${origin}`, "--", "."], world.directory, signal);
    const listing = await this.run("snapshots", ["--json", "--tag", operationTag], undefined, signal);
    const result = verifyResticBackupResult(0, output, listing, operationTag);
    // Failed/partial backups can leave a native snapshot. Only verified,
    // successfully completed snapshots get published in the LT listing.
    await this.run("tag", ["--add", complete, result.snapshotId], undefined, signal);
    const completed = await this.snapshots(tag, operationTag, signal);
    if (completed.length !== 1) throw invalid();
    return { ...completed[0]!, filesProcessed: result.filesProcessed, processedBytes: result.processedBytes,
      transferredBytes: result.transferredBytes, worldId: world.worldId, engine: "restic" as const };
  }

  restoreToStaging(world: WorldScope, snapshotId: string, stagingRoot: string, limits: RestoreLimits, signal?: AbortSignal): Promise<string> {
    return this.withRepositoryWork(async () => {
      const bytes = await this.restoreSize(world, snapshotId, limits, signal);
      return this.restoreWork(snapshotId, stagingRoot, bytes, limits.targetName, signal);
    });
  }

  /** Snapshot IDs bind immutable content. Size admission allocates no target. */
  async prepareRestore(world: WorldScope, snapshotId: string, stagingRoot: string, limits: RestoreLimits, signal?: AbortSignal) {
    const root = path.resolve(stagingRoot), targetName = limits.targetName;
    const admitted = await this.withRepositoryWork(async () => {
      const size = await this.restoreSize(world, snapshotId, limits, signal);
      const rootIdentity = await backupDirectoryIdentity(root);
      await restoreCapacity(root, size);
      signal?.throwIfAborted();
      return { size, rootIdentity };
    });
    return (targetRoot: string) => this.withRepositoryWork(async () => {
      if (path.dirname(path.resolve(targetRoot)) !== root || await backupDirectoryIdentity(root) !== admitted.rootIdentity) throw invalid();
      await this.verifyRepository();
      return this.restoreWork(snapshotId, targetRoot, admitted.size, targetName, signal);
    });
  }

  private async restoreSize(world: WorldScope, snapshotId: string, limits: RestoreLimits, signal?: AbortSignal): Promise<number> {
    if (!id.test(snapshotId)) throw invalid();
    await this.verifyRepository();
    if (!(await this.snapshots(worldTag(world), undefined, signal)).some(snapshot => snapshot.snapshotId === snapshotId)) throw invalid();
    const stats = await this.run("stats", ["--json", "--mode", "restore-size", "--", snapshotId], undefined, signal);
    let bytes: number | null, entries: number | null;
    try {
      const value = JSON.parse(stats);
      if (value?.snapshots_count !== 1) throw invalid();
      bytes = byteCount(value.total_size);
      entries = byteCount(value.total_file_count);
    } catch { throw invalid(); }
    if (bytes === null || entries === null || entries === 0) throw invalid();
    if (bytes > limits.bytes || entries > limits.entries) {
      throw new DomainError(413, "BACKUP_TOO_LARGE", "The selected snapshot exceeds the supported staging size or file count.");
    }
    return bytes;
  }

  private async restoreWork(snapshotId: string, stagingRoot: string, bytes: number, targetName: RestoreLimits["targetName"], signal?: AbortSignal): Promise<string> {
    await backupDirectoryIdentity(stagingRoot);
    await restoreCapacity(stagingRoot, bytes);
    signal?.throwIfAborted();
    const directory = targetName ? path.join(stagingRoot, targetName) : await mkdtemp(path.join(stagingRoot, "restic-restore-"));
    if (targetName) await mkdir(directory, { mode: 0o700 });
    const ownership = await backupDirectoryIdentity(directory);
    try {
      await this.run("restore", [snapshotId, "--target", directory, "--verify"], undefined, signal);
      if (await backupDirectoryIdentity(directory) !== ownership || await readWorldVersion(directory) === null) throw invalid();
      return directory;
    } catch (error) {
      // Only clean up the private directory created for this failed restore.
      // Keep it if its identity can no longer be confirmed.
      if (await backupDirectoryIdentity(directory).catch(() => null) === ownership) {
        await rm(directory, { recursive: true }).catch(() => undefined);
      }
      throw error;
    }
  }
}
