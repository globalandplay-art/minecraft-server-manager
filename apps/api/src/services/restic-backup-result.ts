import { DomainError } from "./domain-errors.js";

const maxOutputBytes = 1024 * 1024;
const fullId = /^[a-f0-9]{64}$/u;
const snapshotRef = /^(?:[a-f0-9]{8}|[a-f0-9]{64})$/u;
const invalid = () => new DomainError(409, "BACKUP_INTEGRITY_FAILED",
  "The restic backup could not be verified.", "restic-result-unverified", true);

function document(text: string): unknown {
  if (Buffer.byteLength(text) > maxOutputBytes) throw invalid();
  try { return JSON.parse(text); } catch { throw invalid(); }
}

function object(value: unknown): Record<string, unknown> {
  if (!value || typeof value !== "object" || Array.isArray(value)) throw invalid();
  return value as Record<string, unknown>;
}

function bytes(value: unknown): number {
  if (typeof value !== "number" || !Number.isSafeInteger(value) || value < 0) throw invalid();
  return value;
}

/** For JSON commands, restic reports fatal errors as a terminal stderr
 * record. Ignore item names and earlier diagnostics when classifying it. */
export function isResticStorageFull(code: number, stderr: string, json: boolean): boolean {
  if (code !== 1) return false;
  let message = stderr.trimEnd();
  if (json) {
    try {
      const exit = JSON.parse(message.slice(message.lastIndexOf("\n") + 1));
      if (exit?.message_type !== "exit_error" || exit.code !== code || typeof exit.message !== "string") return false;
      message = exit.message;
    } catch { return false; }
  }
  return /(?:^|:\s+)(?:no space left on device|(?:there is )?not enough space on the disk|(?:the )?disk is full|winapi error #(?:39|112))\.?\s*$/imu.test(message);
}

/** Exits 3 (partial source) and 130 (cancelled) never produce a completed backup.
 * Diagnostics may contain paths or credentials and must not be returned. */
export function assertResticBackupExit(code: number | null): void {
  if (code === 0) return;
  if (code === 10) throw new DomainError(409, "BACKUP_REPOSITORY_UNAVAILABLE", "The restic repository is unavailable.");
  if (code === 11) throw new DomainError(409, "BACKUP_REPOSITORY_LOCKED", "The restic repository is locked.");
  if (code === 12) throw new DomainError(409, "BACKUP_CREDENTIAL_UNAVAILABLE", "The restic credential could not be used.");
  throw invalid();
}

/** Binds a successful backup summary to one full snapshot ID. The caller
 * supplies a tag unique to this operation and separately verifies repository
 * identity before querying the listing. This is not restore verification. */
export function verifyResticBackupResult(code: number | null, output: string, listing: string, operationTag: string) {
  assertResticBackupExit(code);
  if (!/^lt-operation-[a-f0-9]{8}(?:-[a-f0-9]{4}){3}-[a-f0-9]{12}$/u.test(operationTag) ||
      Buffer.byteLength(output) > maxOutputBytes) throw invalid();
  const lines = output.trimEnd().split(/\r?\n/u);
  const summary = object(document(lines.pop()!));
  for (const line of lines) {
    const event = object(document(line));
    if (event.message_type !== "status" && event.message_type !== "verbose_status") throw invalid();
  }
  if (summary.message_type !== "summary" || (summary.dry_run !== undefined && summary.dry_run !== false) ||
      typeof summary.snapshot_id !== "string" || !snapshotRef.test(summary.snapshot_id)) throw invalid();
  const filesProcessed = bytes(summary.total_files_processed);
  if (!filesProcessed) throw invalid();
  const processedBytes = bytes(summary.total_bytes_processed);
  const transferredBytes = bytes(summary.data_added_packed);
  const snapshots = document(listing);
  if (!Array.isArray(snapshots) || snapshots.length !== 1) throw invalid();
  const snapshot = object(snapshots[0]);
  if (typeof snapshot.id !== "string" || !fullId.test(snapshot.id) || !snapshot.id.startsWith(summary.snapshot_id) ||
      !Array.isArray(snapshot.tags) || snapshot.tags.some(tag => typeof tag !== "string") ||
      snapshot.tags.filter(tag => tag === operationTag).length !== 1) throw invalid();
  return { snapshotId: snapshot.id, filesProcessed, processedBytes, transferredBytes };
}
