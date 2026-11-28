import { describe, expect, it } from "vitest";
import { assertResticBackupExit, isResticStorageFull, verifyResticBackupResult } from "../src/services/restic-backup-result.js";

const tag = "lt-operation-11111111-1111-4111-8111-111111111111";
const id = "abcdef01" + "0".repeat(56);
const summary = { message_type: "summary", snapshot_id: id.slice(0, 8), total_files_processed: 2, total_bytes_processed: 42, data_added_packed: 88 };
const snapshot = { id, tags: [tag] };
const report = JSON.stringify(summary);
const listing = JSON.stringify([snapshot]);

describe("restic backup evidence", () => {
  it("recognizes disk-full only from a fatal restic result, ignoring filenames and nonfatal messages", () => {
    const exit = (message: string) => JSON.stringify({ message_type: "exit_error", code: 1, message });
    const warning = JSON.stringify({ message_type: "error", item: "disk is full", error: { message: "permission denied" } });
    expect(isResticStorageFull(1, warning + "\r\n" + exit("write staging: There is not enough space on the disk.") + "\r\n", true)).toBe(true);
    expect(isResticStorageFull(1, exit("write staging: winapi error #112"), true)).toBe(true);
    expect(isResticStorageFull(1, "write staging: no space left on device", false)).toBe(true);
    expect(isResticStorageFull(1, warning + "\n" + exit("cannot open disk is full: permission denied"), true)).toBe(false);
    expect(isResticStorageFull(1, warning, true)).toBe(false);
    expect(isResticStorageFull(3, exit("write staging: disk is full"), true)).toBe(false);
  });
  it("matches a completed backup to its full tagged snapshot", () => {
    expect(verifyResticBackupResult(0, '{"message_type":"status"}\r\n' + report + "\r\n", listing, tag))
      .toEqual({ snapshotId: id, filesProcessed: 2, processedBytes: 42, transferredBytes: 88 });
  });

  it.each([null, 1, 2, 3, 130, 999])("rejects incomplete or failed exit %s", code => {
    expect(() => verifyResticBackupResult(code, report, listing, tag)).toThrow(
      expect.objectContaining({ code: "BACKUP_INTEGRITY_FAILED", requiresRecovery: true }));
  });

  it.each([[10, "BACKUP_REPOSITORY_UNAVAILABLE"], [11, "BACKUP_REPOSITORY_LOCKED"], [12, "BACKUP_CREDENTIAL_UNAVAILABLE"]] as const)(
    "maps exit %s to %s", (code, expected) => {
      expect(() => assertResticBackupExit(code)).toThrow(expect.objectContaining({ code: expected }));
    });

  it.each([
    { message_type: "status" }, { snapshot_id: null }, { snapshot_id: "abcd" },
    { dry_run: true }, { total_files_processed: 0 }, { total_files_processed: Number.MAX_SAFE_INTEGER + 1 },
    { total_bytes_processed: null }, { data_added_packed: -1 }, { total_bytes_processed: undefined }, { data_added_packed: undefined },
  ])("rejects an invalid terminal summary %j", fields => {
    expect(() => verifyResticBackupResult(0, JSON.stringify({ ...summary, ...fields }), listing, tag)).toThrow();
  });

  it.each([
    { snapshots: [] }, { snapshots: [snapshot, snapshot] }, { snapshots: [{ ...snapshot, id: "f".repeat(64) }] },
    { snapshots: [{ ...snapshot, tags: ["another-operation"] }] },
  ])("rejects missing, ambiguous or foreign snapshots %j", ({ snapshots }) => {
    expect(() => verifyResticBackupResult(0, report, JSON.stringify(snapshots), tag)).toThrow();
  });

  it.each(["error", "excluded_item", "summary"])("rejects an earlier %s event", message_type => {
    expect(() => verifyResticBackupResult(0, JSON.stringify({ message_type }) + "\n" + report, listing, tag)).toThrow();
  });
});
