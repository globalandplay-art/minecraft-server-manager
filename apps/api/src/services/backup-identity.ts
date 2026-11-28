import { createHash } from "node:crypto";
import { lstat, realpath } from "node:fs/promises";
import path from "node:path";
import { failLayout, plainRestoreDirectory } from "./restore-files.js";

const normalize = (value: string) => process.platform === "win32" ? value.toLowerCase() : value;
const objectFields = (info: { dev: bigint; ino: bigint; birthtimeNs: bigint }) => `${info.dev}\0${info.ino}\0${info.birthtimeNs}`;
const hash = (value: string) => createHash("sha256").update(value).digest("hex");

export async function backupDirectoryIdentity(directory: string): Promise<string> {
  await plainRestoreDirectory(directory);
  const info = await lstat(directory, { bigint: true });
  const canonical = await realpath(directory);
  return hash(`${normalize(canonical)}\0${objectFields(info)}`);
}

/** Object identity across an owned same-volume rename; containment is checked separately. */
export async function directoryObjectIdentity(directory: string): Promise<string> {
  await plainRestoreDirectory(directory);
  const info = await lstat(directory, { bigint: true });
  if (!info.isDirectory() || info.isSymbolicLink()) throw new Error("unsafe-directory-object");
  return hash(`directory-object-v1\0${objectFields(info)}`);
}

/** Observe path-bound and physical identities together from one plain directory. */
export async function readBoundDirectoryIdentities(directory: string) {
  const resolved = path.resolve(directory);
  const before = await lstat(resolved, { bigint: true });
  if (!before.isDirectory() || before.isSymbolicLink()) throw failLayout();
  const canonical = normalize(await realpath(resolved));
  if (canonical !== normalize(resolved)) throw failLayout();
  const after = await lstat(resolved, { bigint: true });
  const fields = objectFields(before);
  if (!after.isDirectory() || after.isSymbolicLink() || objectFields(after) !== fields) throw failLayout();
  return { directoryIdentity: hash(`${canonical}\0${fields}`), objectIdentity: hash(`directory-object-v1\0${fields}`) };
}
