import path from "node:path";
import { DomainError } from "./domain-errors.js";
import { readPrivatePropertiesFile } from "./properties-private-file.js";

const release = {
  version: "0.20.0",
  sha256: "2683eb2b061f11568b9132ac0242f183ba4b3a0ed7630f1186a57e889c82a0e2",
  bytes: 40_002_560,
};
const unavailable = (reason: string) => new DomainError(503, "BACKUP_ENGINE_UNAVAILABLE", "restic is unavailable.", reason);

/** Read-only provenance check. The result does not authorize execution by
 * pathname. A production launcher must also retain the verified file binding. */
export async function inspectResticArtifact(executable: string): Promise<{ version: string; platform: "windows/amd64" }> {
  if (process.platform !== "win32" || process.arch !== "x64" ||
      !/^[A-Za-z]:\\/u.test(executable) || path.resolve(executable) !== executable ||
      path.extname(executable).toLowerCase() !== ".exe") throw unavailable("restic-unsupported-executable");
  try {
    const file = await readPrivatePropertiesFile(executable, release.bytes);
    try {
      if (file.bytes.length !== release.bytes || file.checksum !== release.sha256) throw unavailable("restic-release-hash-mismatch");
    } finally { file.bytes.fill(0); }
    return { version: release.version, platform: "windows/amd64" };
  } catch (error) {
    if (error instanceof DomainError) throw error;
    throw unavailable("restic-artifact-unreadable");
  }
}
