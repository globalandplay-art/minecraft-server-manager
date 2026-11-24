import { AsyncLocalStorage } from "node:async_hooks";
import { createHash } from "node:crypto";
import { lstat } from "node:fs/promises";
import { closeSync, fstatSync, lstatSync, openSync, readSync, realpathSync, type BigIntStats } from "node:fs";
import path from "node:path";
import { DomainError } from "./domain-errors.js";
import { backupDirectoryIdentity } from "./backup-identity.js";

type Value = { bytes: Buffer; identity: string; physicalIdentity: string; checksum: string };
type Entry = { file: string; stat: BigIntStats; value: Value };
type Witness = { file: string; stat: BigIntStats; checksum: string; size: number };
const normalized = (value: string) => process.platform === "win32" ? value.toLowerCase() : value;
const same = (a: BigIntStats, b: BigIntStats) => b.isFile() && !b.isSymbolicLink() && b.nlink === 1n &&
  a.dev === b.dev && a.ino === b.ino && a.birthtimeNs === b.birthtimeNs && a.size === b.size && a.mtimeNs === b.mtimeNs && a.ctimeNs === b.ctimeNs;
const fail = () => new DomainError(409, "RECOVERY_REQUIRED", "Generation read snapshot requires inspection", "generation-read-snapshot-unverified", true);
const copy = (value: Value): Value => ({ ...value, bytes: Buffer.from(value.bytes) });
export const generationReadSnapshot = new AsyncLocalStorage<GenerationReadSnapshot>();

/** One inspection cycle only. Reuses verified manager metadata, never world
 * contents. The owning generation service must close before admission and
 * dispose on every outcome. No process-wide cache or mutation authority. */
export class GenerationReadSnapshot {
  readonly #entries = new Map<string, Entry>();
  readonly #successorRecords = new Map<string, Witness>();
  readonly #currentFiles = new Map<string, Witness>();
  readonly #directories = new Map<string, string>();
  readonly #root: string;
  #bytes = 0;
  #disposed = false;
  hits = 0;
  misses = 0;
  constructor(managerRoot: string, private readonly serverId: string, private readonly stopId: string) {
    if (!/^[a-z0-9][a-z0-9-]{0,62}$/u.test(serverId) || !/^[0-9a-f-]{36}$/u.test(stopId)) throw fail();
    this.#root = path.resolve(managerRoot);
  }
  private allowed(file: string) {
    const relative = path.relative(this.#root, path.resolve(file)).split(path.sep);
    if (relative.some(part => part === "..") || !relative.at(-1)?.endsWith(".json")) return false;
    if (relative.length === 2 && relative[0] === "active-worlds") return relative[1] === `${this.serverId}.json` || relative[1]!.startsWith(`${this.serverId}.`);
    if (relative.length === 2 && relative[0] === "world-library") return relative[1]!.startsWith(`${this.serverId}.`);
    if (relative.length === 3 && relative[0] === "world-library") return relative[1] === this.serverId && relative[2] === "state.json";
    return relative.length === 2 && relative[0] === "operations" &&
      [`${this.stopId}.generation-settlement.json`, `${this.stopId}.generation-admission.json`].includes(relative[1]!);
  }
  /** Pin a validated successor record for the synchronous final fence. */
  async pinSuccessorRecord(kind: "operation" | "transaction", id: string, fresh: (file: string) => Promise<Value>) {
    if (this.#disposed || !/^[0-9a-f]{8}(?:-[0-9a-f]{4}){3}-[0-9a-f]{12}$/u.test(id)) throw fail();
    const file = kind === "operation" ? path.join(this.#root, "operations", `${id}.json`)
      : path.join(this.#root, "transactions", `${this.serverId}.${id}.json`);
    const key = normalized(file);
    // The journal scanner supports 10,000 records. Each transition owns one
    // journal and one receipt, so hold witnesses instead of caching the bytes.
    if (!this.#successorRecords.has(key) && this.#successorRecords.size >= 20_000) throw fail();
    const before = await lstat(file, { bigint: true }), value = await fresh(file);
    try {
      const prior = this.#successorRecords.get(key);
      if (!same(before, await lstat(file, { bigint: true })) || value.bytes.length > 64 * 1024 ||
          prior && (!same(prior.stat, before) || prior.checksum !== value.checksum)) throw fail();
      this.#successorRecords.set(key, { file, stat: before, checksum: value.checksum, size: value.bytes.length });
      return copy(value);
    } finally { value.bytes.fill(0); }
  }
  run<T>(action: () => Promise<T>): Promise<T> {
    if (this.#disposed) throw fail();
    return generationReadSnapshot.run(this, action);
  }
  async read(file: string, limit: number, fresh: () => Promise<Value>): Promise<Value> {
    if (this.#disposed || !this.allowed(file)) return fresh();
    const key = normalized(path.resolve(file)), existing = this.#entries.get(key);
    if (existing) {
      if (existing.value.bytes.length > limit) throw fail();
      this.hits++; return copy(existing.value);
    }
    const before = await lstat(file, { bigint: true }), value = await fresh();
    try {
      if (!same(before, await lstat(file, { bigint: true }))) throw fail();
      this.misses++;
      const raced = this.#entries.get(key);
      if (raced) {
        if (!same(before, raced.stat) || raced.value.checksum !== value.checksum || raced.value.identity !== value.identity) throw fail();
        return copy(raced.value);
      }
      if (this.#entries.size < 64 && this.#bytes + value.bytes.length <= 8 * 1024 * 1024) {
        this.#entries.set(key, { file: path.resolve(file), stat: before, value: copy(value) }); this.#bytes += value.bytes.length;
      }
      return copy(value);
    } finally { value.bytes.fill(0); }
  }
  /** Observe mutable world controls freshly; retain only their witnesses, never
   * their contents or a value usable by subsequent reads. */
  async pinCurrentFile(file: string, limit: number, expected: { checksum: string; identity: string }, fresh: () => Promise<Value>) {
    if (this.#disposed || this.allowed(file) || limit > 8 * 1024 * 1024 || limit < 1) throw fail();
    const before = await lstat(file, { bigint: true }), value = await fresh();
    try {
      const key = normalized(path.resolve(file)), prior = this.#currentFiles.get(key);
      if (!same(before, await lstat(file, { bigint: true })) || value.checksum !== expected.checksum || value.identity !== expected.identity ||
          prior && (!same(prior.stat, before) || prior.checksum !== value.checksum)) throw fail();
      if (!prior && this.#currentFiles.size >= 2) throw fail();
      this.#currentFiles.set(key, { file: path.resolve(file), stat: before, checksum: value.checksum, size: value.bytes.length });
    } finally { value.bytes.fill(0); }
  }
  async pinCurrentDirectory(directory: string, identity: string) {
    if (this.#disposed || await backupDirectoryIdentity(directory) !== identity) throw fail();
    const resolved = path.resolve(directory);
    if (!this.#directories.has(resolved) && this.#directories.size >= 2) throw fail();
    this.#directories.set(resolved, identity);
  }
  /** Fresh synchronous check of ALL reused inputs. No callback or await may
   * follow this fence before the owning operation's in-memory commit. */
  close(): void {
    if (this.#disposed) throw fail();
    const held: { fd: number; entry: Witness }[] = [];
    const checkFile = (entry: Witness, keepOpen: boolean) => {
      if (normalized(realpathSync(entry.file)) !== normalized(entry.file) || !same(entry.stat, lstatSync(entry.file, { bigint: true }))) throw fail();
      const fd = openSync(entry.file, "r");
      if (keepOpen) held.push({ fd, entry });
      try {
        if (!same(entry.stat, fstatSync(fd, { bigint: true }))) throw fail();
        const bytes = Buffer.alloc(entry.size);
        try {
          let offset = 0;
          while (offset < bytes.length) { const count = readSync(fd, bytes, offset, bytes.length - offset, offset); if (!count) throw fail(); offset += count; }
          if (createHash("sha256").update(bytes).digest("hex") !== entry.checksum ||
              !same(entry.stat, fstatSync(fd, { bigint: true }))) throw fail();
        } finally { bytes.fill(0); }
      } finally { if (!keepOpen) closeSync(fd); }
    };
    try {
      const controls: Witness[] = [...this.#entries.values()].map(entry => ({ file: entry.file, stat: entry.stat,
        checksum: entry.value.checksum, size: entry.value.bytes.length }));
      controls.push(...this.#currentFiles.values());
      for (const entry of controls) checkFile(entry, true);
      for (const entry of this.#successorRecords.values()) checkFile(entry, false);
      for (const [directory, identity] of this.#directories) {
        const stat = lstatSync(directory, { bigint: true }), canonical = realpathSync(directory);
        if (!stat.isDirectory() || stat.isSymbolicLink() || normalized(canonical) !== normalized(directory) ||
            createHash("sha256").update(`${normalized(canonical)}\0${stat.dev}\0${stat.ino}\0${stat.birthtimeNs}`).digest("hex") !== identity) throw fail();
      }
      for (const { fd, entry } of held) if (!same(entry.stat, fstatSync(fd, { bigint: true })) || !same(entry.stat, lstatSync(entry.file, { bigint: true }))) throw fail();
      for (const entry of this.#successorRecords.values()) if (!same(entry.stat, lstatSync(entry.file, { bigint: true }))) throw fail();
    } finally { for (const { fd } of held) closeSync(fd); }
  }
  dispose(): void {
    this.#disposed = true;
    for (const entry of this.#entries.values()) entry.value.bytes.fill(0);
    this.#entries.clear(); this.#successorRecords.clear(); this.#currentFiles.clear(); this.#directories.clear(); this.#bytes = 0;
  }
}
