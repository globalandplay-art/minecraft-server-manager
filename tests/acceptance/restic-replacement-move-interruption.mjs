import assert from "node:assert/strict";
import { fork } from "node:child_process";
import { lstat, readFile, writeFile } from "node:fs/promises";
import path from "node:path";
import { fileURLToPath } from "node:url";
import { backupDirectoryIdentity } from "../../apps/api/src/services/backup-identity.ts";
import { inventoryRestoreTree, restoreFilesChecksum } from "../../apps/api/src/services/restore-files.ts";
import { TransactionJournalStore } from "../../apps/api/src/services/transaction-journal.ts";

assert(process.argv.length === 4 || process.argv.length === 5);
assert.equal(process.argv[2], "--execute");
const acceptRollback = process.argv.length === 5;
if (acceptRollback) assert.equal(process.argv[4], "--accept-rollback");
const workspace = fileURLToPath(new URL("../../", import.meta.url));
const adminEvidence = path.join(workspace, "test-results");
const serverId = "isolated-restic-vanilla";
function run(script, args) {
  const worker = fork(fileURLToPath(new URL(script, import.meta.url)), args,
    { cwd: workspace, execArgv: ["--import", "tsx"], windowsHide: true, stdio: ["ignore", "inherit", "inherit", "ipc"] });
  let message;
  worker.once("message", value => { message = value; });
  return new Promise((resolve, reject) => {
    worker.once("error", reject);
    worker.once("close", (code, signal) => resolve({ pid: worker.pid, code, signal, message }));
  });
}

const interrupted = await run("./restic-world.mjs", ["--execute", process.argv[3], "--repeat-restore", "--interrupt-world-move"]);
assert.equal(interrupted.code, 92);
assert.equal(interrupted.signal, null);
const { root, nonce, operationId, expectedWorldId } = interrupted.message;
assert.equal(path.dirname(root).toLowerCase(), adminEvidence.toLowerCase());
assert.match(path.basename(root), /^restic-world-[a-zA-Z0-9]+$/u);
const readJson = async file => JSON.parse(await readFile(path.join(root, file), "utf8"));
const owner = await readJson("restart-owner.json");
assert.deepEqual(owner, { nonce, operationId, expectedWorldId, directoryIdentity: await backupDirectoryIdentity(root) });
const evidence = await readJson("move-interruption.json");
assert.equal(evidence.pid, interrupted.pid);
assert.equal(evidence.javaStarts, 3);
assert.equal(evidence.javaClosed, true);
const manager = path.join(root, "manager");
const journal = new TransactionJournalStore(manager);
const record = await journal.get(serverId, evidence.transactionId);
const replacement = record.intent.worldReplacement;
assert.equal(record.state, "active");
assert.equal(record.intent.operationId, operationId);
assert.equal(replacement.worldId, expectedWorldId);
assert.equal(replacement.previousWorldId, evidence.plan.currentWorldId);
assert.equal(replacement.uploadId, evidence.plan.uploadId);
assert.equal(replacement.sequence, 2);
assert.equal(record.checkpoints.at(-1).name, "replacement-old-world-preserved");
const predecessor = await journal.get(serverId, replacement.predecessorTransactionId);
assert.equal(predecessor.state, "committed");
const checksum = async directory => restoreFilesChecksum(await inventoryRestoreTree(directory));
async function inspectFiles() {
  const server = path.join(root, "server"), staging = path.join(server, replacement.workspaceName);
  await assert.rejects(lstat(path.join(server, replacement.levelName)), { code: "ENOENT" });
  const preserved = await checksum(path.join(staging, "previous-world"));
  const staged = await checksum(path.join(staging, "world"));
  assert.equal(preserved, evidence.plan.beforeSecond);
  assert.equal(staged, evidence.plan.restored);
  assert.notEqual(preserved, staged);
  const pinned = [];
  for (const value of [predecessor.intent.worldReplacement, replacement]) {
    const guard = path.join("manager", "backups", serverId, value.guardBackupId);
    const manifest = await readJson(path.join(guard, "manifest.json"));
    assert.equal(manifest.pinned, true);
    assert.equal(manifest.id, value.guardBackupId);
    assert.equal(await checksum(path.join(root, guard, "payload", value.levelName)), value.currentContentChecksum);
    pinned.push(value.guardBackupId);
  }
  return { preserved, staged, pinned };
}
const original = await inspectFiles();
const successor = await run("./restic-replacement-reopen.mjs", [root, nonce, operationId, expectedWorldId, "--observe-pending-move"]);
assert.equal(successor.code, 0);
assert.equal(successor.signal, null);
assert.notEqual(successor.pid, interrupted.pid);
assert.deepEqual(await readJson("restart-result.json"), { pid: successor.pid, operationId, verification: "RECOVERY_REQUIRED",
  inspection: { operationId, state: "preserved-before-install", originalWorldId: replacement.previousWorldId,
    worldName: replacement.levelName, guardBackupId: replacement.guardBackupId },
  earlyStart: "RECOVERY_REQUIRED", launchAttempts: 0, closed: true });
assert.deepEqual(await inspectFiles(), original);
assert.deepEqual(await journal.get(serverId, evidence.transactionId), record);
assert.deepEqual(await journal.get(serverId, predecessor.transactionId), predecessor);
const report = { result: "PASS", interruptedPid: interrupted.pid, interruptedExit: 92, successorPid: successor.pid,
  successorExit: 0, checkpoint: record.checkpoints.at(-1).name, activeSlot: "absent-recovery-required",
  stagingPreserved: true, pinnedGuards: original.pinned.length, sourceJavaStarts: evidence.javaStarts, liveJava: 0 };
await writeFile(path.join(root, "move-result.json"), JSON.stringify(report, null, 2), { flag: "wx" });
console.log(JSON.stringify({ ...report, evidence: path.relative(workspace, path.join(root, "move-result.json")) }));
if (acceptRollback) {
  const args = [root, nonce, operationId, expectedWorldId];
  const accepted = await run("./restic-replacement-reopen.mjs", [...args, "--accept-rollback"]);
  assert.equal(accepted.code, 0);
  const reopened = await run("./restic-replacement-reopen.mjs", [...args, "--reopen-rollback"]);
  assert.equal(reopened.code, 0);
  const first = await readJson("rollback-accepted.json"), second = await readJson("rollback-reopened.json");
  assert.equal(first.pid, accepted.pid);
  assert.equal(second.pid, reopened.pid);
  assert.notEqual(first.pid, second.pid);
  assert.equal(first.activeWorldId, replacement.previousWorldId);
  assert.equal(first.savedWorldDigest, second.initialWorldDigest);
  assert.notEqual(first.initialWorldDigest, first.savedWorldDigest);
  for (const result of [first, second]) {
    assert.equal(result.activeWorldId, replacement.previousWorldId);
    assert.equal(result.javaExit, 0);
    assert.equal(result.closed, true);
  }
  assert.deepEqual(await journal.get(serverId, predecessor.transactionId), predecessor);
  assert.equal((await journal.get(serverId, evidence.transactionId)).state, "rolled-back");
  const rollback = { result: "PASS", acceptedPid: first.pid, reopenedPid: second.pid, javaStops: 2,
    activeWorldId: second.activeWorldId, realSavePreserved: true, liveJava: 0 };
  await writeFile(path.join(root, "rollback-result.json"), JSON.stringify(rollback, null, 2), { flag: "wx" });
  console.log(JSON.stringify({ ...rollback, evidence: path.relative(workspace, path.join(root, "rollback-result.json")) }));
}
