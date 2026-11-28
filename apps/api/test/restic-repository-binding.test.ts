import { link, mkdir, mkdtemp, rename, rm, symlink, writeFile } from "node:fs/promises";
import { tmpdir } from "node:os";
import path from "node:path";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { observeResticRepository, verifyBoundResticRepository } from "../src/services/restic-repository-binding.js";

const repositoryId = "a".repeat(64);
const configured = () => Promise.resolve(JSON.stringify({ version: 2, id: repositoryId }));
const error = { code: "BACKUP_REPOSITORY_UNAVAILABLE" };

describe("restic repository binding", () => {
  let root: string, storage: string, repo: string, world: string;
  beforeEach(async () => {
    root = await mkdtemp(path.join(tmpdir(), "lt-restic-binding-"));
    storage = path.join(root, "storage");
    repo = path.join(storage, "repo");
    world = path.join(root, "world");
    await mkdir(repo, { recursive: true });
    await mkdir(world);
    await writeFile(path.join(repo, "config"), "encrypted fixture bytes");
  });
  afterEach(async () => {
    if (path.dirname(path.resolve(root)) !== path.resolve(tmpdir()) || !path.basename(root).startsWith("lt-restic-binding-")) {
      throw new Error("Unsafe fixture cleanup");
    }
    await rm(root, { recursive: true, force: true });
  });

  it("observes and compares a previously registered repository", async () => {
    const readConfig = vi.fn(configured);
    const registered = await observeResticRepository(repo, storage, [world], readConfig);
    expect(registered).toMatchObject({ directory: repo, repositoryId });
    await expect(observeResticRepository(repo, storage, [world], readConfig, registered)).resolves.toEqual(registered);
    expect(readConfig.mock.calls).toEqual([[repo], [repo]]);
  });

  it("blocks overlap in both directions and rejects a sibling prefix", async () => {
    const readConfig = vi.fn(configured);
    const child = path.join(repo, "nested-world");
    await mkdir(child);
    await expect(observeResticRepository(repo, storage, [child], readConfig)).rejects.toMatchObject(error);
    await expect(observeResticRepository(repo, storage, [storage], readConfig)).rejects.toMatchObject(error);
    await expect(observeResticRepository(path.join(root, "storage-other"), storage, [world], readConfig)).rejects.toMatchObject(error);
    expect(readConfig).not.toHaveBeenCalled();
  });

  it("rejects linked paths and linked config files before invoking the reader", async () => {
    const readConfig = vi.fn(configured), target = path.join(storage, "junction");
    await symlink(repo, target, "junction");
    await expect(observeResticRepository(target, storage, [world], readConfig)).rejects.toMatchObject(error);
    await rename(path.join(repo, "config"), path.join(repo, "config-old"));
    // Link the requested name to an existing file across the same fixture.
    await link(path.join(repo, "config-old"), path.join(repo, "config"));
    await expect(observeResticRepository(repo, storage, [world], readConfig)).rejects.toMatchObject(error);
    expect(readConfig).not.toHaveBeenCalled();
  });

  it("rejects new directories or same-byte config replacements before command execution", async () => {
    const readConfig = vi.fn(configured), file = path.join(repo, "config");
    const original = await observeResticRepository(repo, storage, [world], configured);
    await expect(verifyBoundResticRepository(original, storage, [world])).resolves.toBeUndefined();
    await rename(file, file + "-old");
    await writeFile(file, "encrypted fixture bytes");
    await expect(observeResticRepository(repo, storage, [world], readConfig, original)).rejects.toMatchObject(error);
    await expect(verifyBoundResticRepository(original, storage, [world])).rejects.toMatchObject(error);
    await rename(repo, repo + "-old");
    await mkdir(repo);
    await writeFile(file, "encrypted fixture bytes");
    await expect(observeResticRepository(repo, storage, [world], readConfig, original)).rejects.toMatchObject(error);
    expect(readConfig).not.toHaveBeenCalled();
  });

  it("rejects physical config or directory changes during the observation", async () => {
    await expect(observeResticRepository(repo, storage, [world], async () => {
      await writeFile(path.join(repo, "config"), "changed");
      return configured();
    })).rejects.toMatchObject(error);
    await expect(observeResticRepository(repo, storage, [world], async () => {
      await rename(world, world + "-old");
      await mkdir(world);
      return configured();
    })).rejects.toMatchObject(error);
  });

  it("rejects missing, malformed and mismatched decrypted repository IDs", async () => {
    const original = await observeResticRepository(repo, storage, [world], configured);
    for (const output of ["not JSON", "{}", JSON.stringify({ version: 1, id: repositoryId }),
      JSON.stringify({ version: 2, id: "b".repeat(64) })]) {
      await expect(observeResticRepository(repo, storage, [world], async () => output, original)).rejects.toMatchObject(error);
    }
  });
});
