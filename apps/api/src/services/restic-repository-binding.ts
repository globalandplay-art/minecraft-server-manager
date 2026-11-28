import path from "node:path";
import { backupDirectoryIdentity } from "./backup-identity.js";
import { DomainError } from "./domain-errors.js";
import { readPrivatePropertiesFile } from "./properties-private-file.js";
import { safeRestorePath } from "./restore-files.js";

export type ResticRepositoryBinding = Readonly<{
  directory: string;
  directoryIdentity: string;
  configIdentity: string;
  configChecksum: string;
  repositoryId: string;
}>;

const hash = /^[0-9a-f]{64}$/u;
const unavailable = () => new DomainError(409, "BACKUP_REPOSITORY_UNAVAILABLE",
  "The registered restic repository could not be verified.", "restic-repository-binding-unverified");
const key = (value: string) => process.platform === "win32" ? value.toLowerCase() : value;
function localDirectory(directory: string): string {
  const root = path.parse(directory).root;
  if (path.resolve(directory) !== directory || directory === root ||
      (process.platform === "win32" && (!/^[a-z]:\\$/iu.test(root) || /[<>?"|*]/u.test(directory))) ||
      !safeRestorePath(directory.slice(root.length).split(path.sep).join("/"))) throw unavailable();
  return directory;
}

function contains(parent: string, child: string): boolean {
  return key(parent) === key(child) || key(child).startsWith(key(parent) + path.sep);
}

export async function assertResticRepositoryLocation(repository: string, storageRoot: string, protectedRoots: readonly string[]) {
  try {
    const directory = localDirectory(repository), allowed = localDirectory(storageRoot);
    if (!contains(allowed, directory)) throw unavailable();
    for (const root of protectedRoots) {
      const protectedDirectory = localDirectory(root);
      if (contains(protectedDirectory, directory) || contains(directory, protectedDirectory)) throw unavailable();
    }
    await backupDirectoryIdentity(allowed);
    return await backupDirectoryIdentity(directory);
  } catch { throw unavailable(); }
}

export async function verifyBoundResticRepository(binding: ResticRepositoryBinding, storageRoot: string, protectedRoots: readonly string[]): Promise<void> {
  try {
    if (await assertResticRepositoryLocation(binding.directory, storageRoot, protectedRoots) !== binding.directoryIdentity) throw unavailable();
    const file = await readPrivatePropertiesFile(path.join(binding.directory, "config"), 64 * 1024);
    if (file.identity !== binding.configIdentity || file.checksum !== binding.configChecksum) throw unavailable();
  } catch { throw unavailable(); }
}

/** Read-only identity observation for enrollment and subsequent comparison.
 * The caller owns the repository lease and supplies a successful, bounded
 * `cat config` from the same repository through its protected launcher.
 * No pathname result constitutes permission to execute or mutate a repository. */
export async function observeResticRepository(
  repository: string,
  storageRoot: string,
  protectedRoots: readonly string[],
  readConfig: (directory: string) => Promise<string>,
  expected?: ResticRepositoryBinding,
): Promise<ResticRepositoryBinding> {
  try {
    const registered = expected && { ...expected }, roots = [...protectedRoots];
    const directory = localDirectory(repository), allowed = localDirectory(storageRoot);
    if (!contains(allowed, directory)) throw unavailable();
    const protectedIdentities = new Map<string, string>();
    for (const root of roots) {
      const protectedDirectory = localDirectory(root);
      if (contains(protectedDirectory, directory) || contains(directory, protectedDirectory)) throw unavailable();
      protectedIdentities.set(protectedDirectory, await backupDirectoryIdentity(protectedDirectory));
    }
    const allowedIdentity = await backupDirectoryIdentity(allowed);
    const inspect = async () => {
      if (await backupDirectoryIdentity(allowed) !== allowedIdentity) throw unavailable();
      const directoryIdentity = await backupDirectoryIdentity(directory);
      const config = await readPrivatePropertiesFile(path.join(directory, "config"), 64 * 1024);
      try {
        if (!config.bytes.length || await backupDirectoryIdentity(directory) !== directoryIdentity) throw unavailable();
        return { directory, directoryIdentity, configIdentity: config.identity, configChecksum: config.checksum };
      } finally { config.bytes.fill(0); }
    };
    const before = await inspect();
    const matches = (binding: Omit<ResticRepositoryBinding, "repositoryId">) =>
      key(binding.directory) === key(directory) && binding.directoryIdentity === before.directoryIdentity &&
      binding.configIdentity === before.configIdentity && binding.configChecksum === before.configChecksum;
    if (registered && (!matches(registered) || !hash.test(registered.repositoryId))) throw unavailable();
    const output = await readConfig(directory);
    if (Buffer.byteLength(output) > 64 * 1024) throw unavailable();
    const config: unknown = JSON.parse(output);
    if (!config || typeof config !== "object" || Array.isArray(config) || !("version" in config) || config.version !== 2 ||
      !("id" in config) || typeof config.id !== "string" || !hash.test(config.id) ||
      (registered && registered.repositoryId !== config.id)) throw unavailable();
    for (const [root, identity] of protectedIdentities) {
      if (await backupDirectoryIdentity(root) !== identity) throw unavailable();
    }
    if (!matches(await inspect())) throw unavailable();
    return { ...before, repositoryId: config.id };
  } catch (error) {
    // Stable command failures retain their existing meaning; arbitrary file
    // and decoding errors may carry paths and are never exposed.
    if (error instanceof DomainError && error.code === "BACKUP_REPOSITORY_LOCKED") {
      throw new DomainError(409, error.code, "The restic repository is locked.");
    }
    if (error instanceof DomainError && error.code === "BACKUP_CREDENTIAL_UNAVAILABLE") {
      throw new DomainError(409, error.code, "The restic credential could not be used.");
    }
    throw unavailable();
  }
}
