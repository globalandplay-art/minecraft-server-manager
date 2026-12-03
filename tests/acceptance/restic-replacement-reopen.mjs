import assert from "node:assert/strict";
import { spawn } from "node:child_process";
import { randomUUID } from "node:crypto";
import { readFile, writeFile } from "node:fs/promises";
import path from "node:path";
import { setTimeout as delay } from "node:timers/promises";
import { fileURLToPath } from "node:url";
import { buildApp } from "../../apps/api/src/app.ts";
import { AdapterRegistry } from "../../apps/api/src/adapters/registry.ts";
import { systemClock } from "../../apps/api/src/clock.ts";
import { createLocalAdapters } from "../../apps/api/src/config/bootstrap.ts";
import { LocalRuntimeFactory } from "../../apps/api/src/infra/runtime/index.ts";
import { ActiveWorldStateStore } from "../../apps/api/src/services/active-world-state-store.ts";
import { backupDirectoryIdentity } from "../../apps/api/src/services/backup-identity.ts";
import { BackupService } from "../../apps/api/src/services/backup-service.ts";
import { OperationService } from "../../apps/api/src/services/operation-service.ts";
import { JsonOperationStore } from "../../apps/api/src/services/operation-store.ts";
import { readPrivatePropertiesFile } from "../../apps/api/src/services/properties-private-file.ts";
import { TransactionJournalStore } from "../../apps/api/src/services/transaction-journal.ts";
import { WorldImportUploadService } from "../../apps/api/src/services/world-import-upload-service.ts";
import { WorldLibraryStore } from "../../apps/api/src/services/world-library-store.ts";
import { WorldReplacementRecovery } from "../../apps/api/src/services/world-replacement-recovery.ts";

assert(process.argv.length === 6 || process.argv.length === 7);
const [, , root, nonce, operationId, expectedWorldId, mode] = process.argv;
const acceptRollback = mode === "--accept-rollback";
const reopenRollback = mode === "--reopen-rollback";
const exerciseRollback = mode === "--exercise-accepted-rollback";
assert(mode === undefined || mode === "--interrupt-after-save" || mode === "--observe-pending-move" || acceptRollback || reopenRollback || exerciseRollback);
const workspace = fileURLToPath(new URL("../../", import.meta.url));
assert.equal(path.dirname(root).toLowerCase(), path.join(workspace, "test-results").toLowerCase());
assert.match(path.basename(root), /^restic-world-[a-zA-Z0-9]+$/u);
const owner = JSON.parse(await readFile(path.join(root, "restart-owner.json"), "utf8"));
assert.equal(owner.nonce, nonce);
assert.equal(owner.directoryIdentity, await backupDirectoryIdentity(root));
assert.equal(owner.operationId, operationId);
assert.equal(owner.expectedWorldId, expectedWorldId);

const managerRoot = path.join(root, "manager"), server = path.join(root, "server"), serverId = "isolated-restic-vanilla";
const config = JSON.parse(await readFile(path.join(managerRoot, "config.json"), "utf8"));
assert.equal(config.servers.length, 1);
assert.equal(config.servers[0].id, serverId);
assert.equal(path.resolve(config.servers[0].root), server);
await backupDirectoryIdentity(managerRoot);
await backupDirectoryIdentity(server);
let launchAttempts = 0;
let launched;
const factory = new LocalRuntimeFactory({ spawnProcess(exe, args, options) {
  launchAttempts++;
  assert(acceptRollback || reopenRollback || exerciseRollback, "Java launch forbidden in the restart probe");
  assert.equal(launchAttempts, 1);
  assert.equal(options.cwd.toLowerCase(), server.toLowerCase());
  assert.equal(options.shell, false);
  assert.equal(exe.toLowerCase(), config.servers[0].javaExecutable.toLowerCase());
  assert.deepEqual(args, ["-Xms512M", "-Xmx1G", "-jar", path.join(server, "server.jar"), "nogui"]);
  const child = spawn(exe, [...args], options);
  const capture = { child, output: "", close: new Promise(resolve => child.once("close", (code, signal) => resolve({ code, signal }))) };
  for (const stream of [child.stdout, child.stderr]) stream.on("data", bytes => {
    capture.output = (capture.output + bytes.toString("utf8")).slice(-2 * 1024 * 1024);
  });
  launched = capture;
  return child;
} });
const adapters = await createLocalAdapters(managerRoot, factory);
assert.equal(adapters.length, 1);
assert.equal(adapters[0].serverId, serverId);
assert.equal(adapters[0].plan.rootPath, server);
const journal = new TransactionJournalStore(managerRoot);
const store = new JsonOperationStore(managerRoot);
let rollback, predecessorOperationId;
if (acceptRollback || reopenRollback || exerciseRollback) {
  const scan = await journal.scan();
  assert.deepEqual(scan.issues, []);
  const record = scan.records.find(item => item.intent.operationId === operationId);
  assert.equal(record?.intent.serverId, serverId);
  rollback = record.intent.worldReplacement;
  assert.equal(rollback.worldId, expectedWorldId);
  assert.equal(rollback.levelName, "world");
  const evidence = JSON.parse(await readFile(path.join(root, "move-interruption.json"), "utf8"));
  assert.equal(evidence.transactionId, record.transactionId);
  assert.equal(evidence.javaClosed, true);
  assert.equal(evidence.plan.currentWorldId, rollback.previousWorldId);
  const predecessor = scan.records.find(item => item.transactionId === rollback.predecessorTransactionId);
  assert.equal(predecessor?.state, "committed");
  assert.equal(predecessor.intent.worldReplacement.worldId, rollback.previousWorldId);
  predecessorOperationId = predecessor.intent.operationId;
  const [adapter] = adapters;
  const { state, ownership } = await adapter.getStatus();
  assert.equal(state, "stopped"); assert.equal(ownership, "none");
  if (acceptRollback) {
    const operations = new OperationService(store, systemClock, journal);
    await operations.initialize();
    const registry = new AdapterRegistry(adapters);
    const recovery = new WorldReplacementRecovery(registry, operations, journal,
      new WorldLibraryStore(managerRoot, systemClock), new WorldImportUploadService(registry, operations, managerRoot, undefined, journal, systemClock),
      new BackupService(registry, operations, journal, managerRoot, systemClock), managerRoot, () => undefined);
    const admit = () => undefined, now = () => systemClock.now().toISOString();
    try {
      const approval = await recovery.inspect(serverId, operationId, admit);
      assert.equal(approval.originalWorldId, rollback.previousWorldId);
      await recovery.restoreDisplacedWorld(serverId, operationId, approval, admit, now);
      await recovery.settleDisplacedCatalog(serverId, operationId, admit, now);
      const receipt = await recovery.acceptDisplacedRollback(serverId, operationId, admit, now);
      assert.equal(receipt.step, "rollback-verified");
    } finally { await recovery.close(); }
  } else assert.equal(record.state, "rolled-back");
}
if (mode === "--interrupt-after-save") {
  const save = store.save.bind(store);
  store.save = async record => {
    await save(record);
    const result = record.operation;
    if (result.id !== operationId || result.state !== "succeeded" || result.step !== "replacement-verified-recovery") return;
    assert.equal(result.result.resourceId, expectedWorldId);
    assert.equal(launchAttempts, 0);
    await writeFile(path.join(root, "restart-interruption.json"), JSON.stringify({
      pid: process.pid, operationId, activeWorldId: expectedWorldId, boundary: "after-receipt-save-before-response", launchAttempts,
    }), { flag: "wx" });
    process.exit(91);
  };
}
const app = buildApp({ mode: "local", adapters, managerRoot, backupSchedulerTimers: false, worldReplacementExecution: true,
  operationStore: store, transactionJournal: journal, activeWorldState: new ActiveWorldStateStore(managerRoot, adapters) });
const base = `/api/v1/servers/${serverId}`;
let inspection;
let discoveredCompletion;
const send = (url, payload) => app.inject({ method: payload === undefined ? "GET" : "POST", url,
  headers: { host: "127.0.0.1:8080", origin: "http://127.0.0.1:3000", "x-manager-intent": "local-ui", "idempotency-key": randomUUID() },
  ...(payload === undefined ? {} : { payload }) });
if (rollback) {
  let result;
  const level = path.join(server, rollback.levelName, "level.dat");
  const checksum = async () => (await readPrivatePropertiesFile(level, 8 * 1024 ** 2)).checksum;
  const lifecycle = async action => {
    const response = await send(`${base}/actions/${action}`, {});
    assert.equal(response.statusCode, 202, response.json().error?.code);
    const id = response.json().data.operation.id;
    for (let attempt = 0; attempt < 400; attempt++) {
      const operation = (await send(`/api/v1/operations/${id}`)).json().data;
      if (["failed", "interrupted", "succeeded"].includes(operation?.state)) {
        assert.equal(operation.state, "succeeded", operation.error?.code);
        return;
      }
      await delay(250);
    }
    throw new Error("ROLLBACK_LIFECYCLE_DEADLINE");
  };
  try {
    const initialWorldDigest = await checksum();
    await app.ready(); await app.managerRecovery.wait();
    const receipt = (await send(`/api/v1/operations/${operationId}`)).json();
    assert.equal(receipt.data?.step, "rollback-verified", receipt.data?.error?.code);
    assert.equal(receipt.data.result.resourceId, rollback.previousWorldId);
    const library = (await send(`${base}/world-library`)).json();
    assert.equal(library.data?.activeWorldId, rollback.previousWorldId);
    assert.equal(await checksum(), initialWorldDigest);
    assert.equal(launchAttempts, 0);
    const stillProtected = await send(`${base}/actions/start`, {});
    assert.equal(stillProtected.statusCode, 409);
    assert.equal(stillProtected.json().error.code, "RECOVERY_REQUIRED");
    assert.equal(launchAttempts, 0);
    const confirmed = await send(`${base}/world-library/replacement-verification`, {
      operationId: predecessorOperationId, intent: "confirm-current-state",
    });
    assert.equal(confirmed.statusCode, 200, confirmed.json().error?.code);
    assert.equal(confirmed.json().data.result.resourceId, rollback.previousWorldId);
    await lifecycle("start");
    assert.match(launched.output, /Done \(\d+(?:\.\d+)?s\)!/u);
    assert(launched.output.includes(`Preparing level "${rollback.levelName}"`));
    await lifecycle("stop");
    assert.deepEqual(await launched.close, { code: 0, signal: null });
    assert.match(launched.output, /Saving (?:chunks|worlds)|All dimensions are saved/u);
    assert.doesNotMatch(launched.output, /Failed to save|Could not save|A crash report has been saved/iu);
    result = { pid: process.pid, activeWorldId: rollback.previousWorldId, initialWorldDigest,
      savedWorldDigest: await checksum(), javaExit: launched.child.exitCode, predecessorConfirmed: true, closed: true };
  } finally {
    if (launched && launched.child.exitCode === null && launched.child.signalCode === null) await lifecycle("stop").catch(() => undefined);
    await app.close();
  }
  assert.equal(launchAttempts, 1);
  await writeFile(path.join(root, reopenRollback ? "rollback-reopened.json" : "rollback-accepted.json"),
    JSON.stringify(result, null, 2), { flag: "wx" });
  process.exitCode = 0;
} else {
try {
  await app.ready();
  await app.managerRecovery.wait();
  const denied = await send(`${base}/actions/start`, {});
  assert.equal(denied.json().error?.code, "RECOVERY_REQUIRED");
  const discovery = `${base}/world-library/pending-replacement-inspection`;
  if (!mode) {
    const response = await send(discovery);
    assert.equal(response.statusCode, 200);
    const discovered = response.json().data;
    const record = (await journal.scan()).records.find(item => item.intent.operationId === operationId);
    assert.equal(record?.state, "committed");
    assert.deepEqual(discovered, { operationId, completion: {
      worldId: expectedWorldId, previousWorldId: record.intent.worldReplacement.previousWorldId, worldName: "world",
    } });
    assert.equal((await send(`${base}/actions/start`, {})).json().error?.code, "RECOVERY_REQUIRED");
    discoveredCompletion = true;
  }
  const recovery = await send(`${base}/world-library/replacement-verification`, { operationId, intent: "confirm-current-state" });
  if (mode === "--observe-pending-move") {
    assert.equal(recovery.statusCode, 409);
    assert.equal(recovery.json().error?.code, "RECOVERY_REQUIRED");
    const readback = await send(`/api/v1/operations/${operationId}`);
    assert.equal(readback.statusCode, 200);
    assert.equal(readback.json().data.state, "interrupted");
    const retained = await send(`${base}/world-library/replacement-inspection`, { operationId });
    assert.equal(retained.statusCode, 200);
    inspection = retained.json().data;
    assert.equal(inspection.operationId, operationId);
    assert.equal(inspection.state, "preserved-before-install");
    assert.equal((await send(`${base}/actions/start`, {})).json().error?.code, "RECOVERY_REQUIRED");
  } else {
    assert.equal(recovery.statusCode, 200);
    assert.equal(recovery.json().data.state, "succeeded");
    assert.equal(recovery.json().data.result.resourceId, expectedWorldId);
    const library = await send(`${base}/world-library`);
    assert.equal(library.statusCode, 200);
    assert.equal(library.json().data.activeWorldId, expectedWorldId);
    if (discoveredCompletion) assert.equal((await send(discovery)).json().data, null);
  }
  assert.equal(launchAttempts, 0);
} finally {
  await app.close();
}
await writeFile(path.join(root, "restart-result.json"), JSON.stringify({
  pid: process.pid, operationId, ...(mode === "--observe-pending-move" ? { verification: "RECOVERY_REQUIRED", inspection } : { activeWorldId: expectedWorldId }),
  ...(discoveredCompletion ? { discoveredCompletion } : {}),
  earlyStart: "RECOVERY_REQUIRED", launchAttempts, closed: true,
}), { flag: "wx" });
}
