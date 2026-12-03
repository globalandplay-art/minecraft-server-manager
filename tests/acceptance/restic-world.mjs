import assert from "node:assert/strict";
import { spawn } from "node:child_process";
import { createHash, randomBytes, randomUUID } from "node:crypto";
import { copyFile, lstat, mkdir, mkdtemp, readFile, readdir, writeFile } from "node:fs/promises";
import net from "node:net";
import path from "node:path";
import { setTimeout as delay } from "node:timers/promises";
import { fileURLToPath } from "node:url";
import { buildApp } from "../../apps/api/src/app.ts";
import { createLocalAdapters } from "../../apps/api/src/config/bootstrap.ts";
import { LocalRuntimeFactory } from "../../apps/api/src/infra/runtime/index.ts";
import { ActiveWorldStateStore } from "../../apps/api/src/services/active-world-state-store.ts";
import { JsonOperationStore } from "../../apps/api/src/services/operation-store.ts";
import { backupDirectoryIdentity } from "../../apps/api/src/services/backup-identity.ts";
import { readPrivatePropertiesFile } from "../../apps/api/src/services/properties-private-file.ts";
import { inventoryRestoreTree, restoreFilesChecksum } from "../../apps/api/src/services/restore-files.ts";
import { TransactionJournalStore } from "../../apps/api/src/services/transaction-journal.ts";

assert.equal(process.argv[2], "--execute");
const repeatRestore = process.argv[4] === "--repeat-restore";
const legacyQueue = process.argv[4] === "--legacy-queue";
const legacyStage = process.argv[4] === "--legacy-stage";
const scheduled = process.argv[4] === "--scheduled";
const freshProcess = repeatRestore && process.argv[5] === "--fresh-process";
const interruptRecovery = freshProcess && process.argv[6] === "--interrupt-recovery";
const interruptMove = repeatRestore && process.argv[5] === "--interrupt-world-move";
assert(process.argv.length === (interruptRecovery ? 7 : freshProcess || interruptMove ? 6 : repeatRestore || legacyQueue || legacyStage || scheduled ? 5 : 4));
if (interruptMove) assert(process.send, "Run the world-move fixture through its owned-process harness");
const workspace = fileURLToPath(new URL("../../", import.meta.url));
const artifact = path.resolve(process.argv[3]);
const evidenceRoot = path.join(workspace, "test-results");
const fixtureRoot = process.env.LT_TEST_RESTIC_FIXTURE_ROOT ?? evidenceRoot;
assert(path.isAbsolute(fixtureRoot));
if (freshProcess || interruptMove) assert.equal(fixtureRoot, evidenceRoot, "Owned restart harnesses require the workspace evidence root");
assert.equal(path.dirname(path.dirname(artifact)).toLowerCase(), evidenceRoot.toLowerCase());
const digest = bytes => createHash("sha256").update(bytes).digest("hex");
const version = "26.3";
const manager = path.join(workspace, ".manager");
const authorizationFile = path.join(manager, "test-instance-authorization.json");
const registryFile = path.join(manager, "config.json");
const [authorization, registered] = await Promise.all([authorizationFile, registryFile].map(async file => {
  const bytes = await readFile(file);
  return { digest: digest(bytes), data: JSON.parse(bytes) };
}));
const source = registered.data.servers.find(item => item.id === "vanilla-26-3");
assert.equal(authorization.data.serverId, source?.id);
assert.equal(authorization.data.minecraftVersion, version);
assert.equal(path.resolve(source.root).toLowerCase(), path.resolve(authorization.data.canonicalRoot).toLowerCase());
assert.equal(source.jarFile, authorization.data.observedJarFile);
assert.equal(path.basename(source.jarFile), source.jarFile);
await backupDirectoryIdentity(source.root);
await backupDirectoryIdentity(evidenceRoot);
await backupDirectoryIdentity(fixtureRoot);
for (const entry of registered.data.servers) {
  const relative = path.relative(path.resolve(entry.root), fixtureRoot);
  assert(relative && (path.isAbsolute(relative) || relative === ".." || relative.startsWith(".." + path.sep)),
    "Use an isolated fixture directory outside registered servers");
}
const sourceJar = path.join(source.root, source.jarFile);
const sourceEula = path.join(source.root, "eula.txt");
const sourceJarFile = await readPrivatePropertiesFile(sourceJar, 128 * 1024 ** 2);
assert.equal(sourceJarFile.checksum, authorization.data.observedJarSha256);
const eula = await readPrivatePropertiesFile(sourceEula, 16 * 1024);
assert.match(eula.bytes.toString("utf8"), /^\s*eula=true\s*$/mu);
const java = await readPrivatePropertiesFile(source.javaExecutable, 8 * 1024 ** 2);
const root = await mkdtemp(path.join(fixtureRoot, "restic-world-"));
const [server, managerRoot, repository] = ["server", "manager", "repo"].map(name => path.join(root, name));
await Promise.all([server, managerRoot, repository].map(dir => mkdir(dir)));
const copiedJar = path.join(server, "server.jar");
await copyFile(sourceJar, copiedJar);
assert.equal(digest(await readFile(copiedJar)), sourceJarFile.checksum);
await writeFile(path.join(server, "eula.txt"), eula.bytes);

const serverId = "isolated-restic-vanilla";
const password = randomBytes(32).toString("hex");
const rcon = randomBytes(32).toString("hex");
const ports = [];
const listeners = [net.createServer(), net.createServer()];
try {
  for (const listener of listeners) {
    await new Promise((resolve, reject) => {
      listener.once("error", reject);
      listener.listen({ host: "127.0.0.1", port: 0, exclusive: true }, resolve);
    });
    ports.push(listener.address().port);
  }
} finally {
  await Promise.all(listeners.filter(listener => listener.listening).map(listener => new Promise(resolve => listener.close(resolve))));
}
const properties = world => `server-ip=127.0.0.1\nserver-port=${ports[0]}\nenable-rcon=true\nrcon.port=${ports[1]}\nrcon.password=${rcon}\n`
  + `level-name=${world}\nlevel-seed=1729\nonline-mode=true\nmax-players=1\nview-distance=2\nsimulation-distance=2\n`;
const props = path.join(server, "server.properties");
await writeFile(props, properties("world"));
await writeFile(path.join(managerRoot, "config.json"), JSON.stringify({ schemaVersion: 1,
  servers: [{ id: serverId, name: "Isolated restic acceptance", root: server, javaExecutable: source.javaExecutable,
    jarFile: "server.jar", jvmArgs: ["-Xms512M", "-Xmx1G"], serverArgs: ["nogui"] }] }));

const launches = [];
const factory = new LocalRuntimeFactory({ spawnProcess(exe, args, options) {
  assert.equal(exe.toLowerCase(), source.javaExecutable.toLowerCase());
  assert.equal(options.cwd.toLowerCase(), server.toLowerCase());
  assert.equal(options.shell, false);
  assert.deepEqual([...args], ["-Xms512M", "-Xmx1G", "-jar", copiedJar, "nogui"]);
  assert(launches.length < (repeatRestore ? 4 : 3));
  const child = spawn(exe, [...args], options);
  const capture = { child, output: "", close: new Promise(resolve => child.once("close", (code, signal) => resolve({ code, signal }))) };
  for (const stream of [child.stdout, child.stderr]) stream.on("data", bytes => {
    capture.output = (capture.output + bytes.toString("utf8")).slice(-2 * 1024 * 1024);
  });
  launches.push(capture);
  return child;
} });
const base = `/api/v1/servers/${serverId}`;
const report = { result: "FAIL", steps: [], snapshots: [], javaStarts: 0 };
let app;
let secondMove;
let holdBackup;
async function assertSourceIntact() {
  assert.equal(digest(await readFile(authorizationFile)), authorization.digest);
  assert.equal(digest(await readFile(registryFile)), registered.digest);
  assert.equal((await readPrivatePropertiesFile(sourceJar, 128 * 1024 ** 2)).checksum, sourceJarFile.checksum);
  assert.equal((await readPrivatePropertiesFile(sourceEula, 16 * 1024)).checksum, eula.checksum);
}

async function open(withStorage = false) {
  assert.equal((await readPrivatePropertiesFile(source.javaExecutable, 8 * 1024 ** 2)).checksum, java.checksum);
  const adapters = await createLocalAdapters(managerRoot, factory);
  assert.equal(adapters.length, 1);
  const info = await adapters[0].getServerInfo();
  assert.equal(info.type, "vanilla");
  assert.equal(info.minecraftVersion, version);
  assert.match(info.java.runtimeVersion, /^(?:1\.)?25(?:\.|$)/u);
  const journal = new TransactionJournalStore(managerRoot);
  if (legacyQueue && withStorage) {
    const create = journal.createIntent.bind(journal);
    journal.createIntent = async intent => {
      if (intent.kind === "backup") await holdBackup;
      return create(intent);
    };
  }
  if (interruptMove) {
    const append = journal.appendCheckpoint.bind(journal);
    journal.appendCheckpoint = async (...args) => {
      const record = await append(...args);
      const transition = record.intent.worldReplacement;
      if (args[2].name !== "replacement-old-world-preserved" || transition?.sequence !== 2) return record;
      assert(secondMove && transition.uploadId === secondMove.uploadId && transition.previousWorldId === secondMove.currentWorldId);
      assert.equal(record.state, "active");
      await assert.rejects(lstat(path.join(server, "world")), { code: "ENOENT" });
      assert.equal(launches.length, 3);
      assert(launches.every(({ child }) => child.exitCode === 0 && child.signalCode === null));
      await assertSourceIntact();
      const nonce = randomUUID(), operationId = record.intent.operationId, expectedWorldId = transition.worldId;
      await writeFile(path.join(root, "restart-owner.json"), JSON.stringify({ nonce, operationId, expectedWorldId,
        directoryIdentity: await backupDirectoryIdentity(root) }), { flag: "wx" });
      await writeFile(path.join(root, "move-interruption.json"), JSON.stringify({ pid: process.pid, transactionId: record.transactionId,
        plan: secondMove, javaStarts: launches.length, javaClosed: true }), { flag: "wx" });
      process.send({ root, nonce, operationId, expectedWorldId }, error => {
        if (error) throw error;
        process.exit(92);
      });
      await new Promise(() => {});
    };
  }
  app = buildApp({ mode: "local", adapters, managerRoot, backupSchedulerTimers: withStorage && scheduled,
    ...(withStorage ? { operationStore: new JsonOperationStore(managerRoot), transactionJournal: journal,
      activeWorldState: new ActiveWorldStateStore(managerRoot, adapters), worldReplacementExecution: true, resticExecutable: artifact } : {}) });
  await app.ready();
  if (withStorage) await app.managerRecovery.wait();
}
async function request(url, body) {
  const response = await app.inject({ method: body === undefined ? "GET" : "POST", url,
    headers: { host: "127.0.0.1:8080", origin: "http://127.0.0.1:3000", "x-manager-intent": "local-ui", "idempotency-key": randomUUID() },
    ...(body === undefined ? {} : { payload: body }) });
  const json = response.json();
  if (response.statusCode >= 300) throw Object.assign(new Error(`HTTP ${response.statusCode} ${json.error?.code ?? ""}`), { code: json.error?.code });
  return json.data;
}
async function waitForOperation(read) {
  for (let index = 0; index < 400; index++) {
    const operation = await read();
    if (["failed", "interrupted", "succeeded"].includes(operation?.state)) {
      assert.equal(operation.state, "succeeded", operation.error?.code);
      return operation;
    }
    await delay(250);
  }
  throw new Error("OPERATION_DEADLINE");
}
async function lifecycle(action) {
  const { operation } = await request(`${base}/actions/${action}`, {});
  await waitForOperation(() => request(`/api/v1/operations/${operation.id}`));
}
async function start(world) {
  await lifecycle("start");
  assert.match(launches.at(-1).output, /Done \(\d+(?:\.\d+)?s\)!/u);
  assert(launches.at(-1).output.includes(`Preparing level "${world}"`));
}
async function stop() {
  await lifecycle("stop");
  const last = launches.at(-1);
  assert.deepEqual(await last.close, { code: 0, signal: null });
  assert.match(last.output, /Saving (?:chunks|worlds)|All dimensions are saved/u);
  assert.doesNotMatch(last.output, /Failed to save|Could not save|A crash report has been saved/iu);
}

async function verifyScheduledRestic() {
  const { repositoryId, directoryIdentity } = await request("/api/v1/restic", { directory: repository, password, initialize: true });
  const { activeWorldId: worldId } = await request(`${base}/world-library`);
  assert(worldId && repositoryId && directoryIdentity);
  const world = path.join(server, "world");
  const original = restoreFilesChecksum(await inventoryRestoreTree(world));
  const { operation: manual } = await request(`${base}/restic/snapshots`, { worldId });
  const manualId = (await waitForOperation(() => request(`/api/v1/operations/${manual.id}`))).result.resourceId;
  const schedule = `${base}/backup-schedule`;
  const previous = await request(schedule);
  const saved = await request(schedule, { revision: previous.revision, settings: { ...previous.settings,
    enabled: true, timezone: "UTC", intervalMinutes: 1, resticRetainCount: 1,
    restic: { worldId, repositoryId, directoryIdentity } } });
  assert(saved.nextSlot);
  const completed = async count => {
    const deadline = performance.now() + 100_000;
    while (performance.now() < deadline) {
      const { runs } = await request(schedule);
      const automatic = runs.filter(run => run.intervalMinutes === 1 && run.state === "succeeded" && run.resticRetention?.state === "completed");
      if (automatic.length >= count) return automatic;
      assert(!runs.some(run => run.state === "failed" || run.state === "interrupted" || run.state === "skipped"),
        JSON.stringify(runs.map(({ state, code }) => ({ state, code }))));
      await delay(1000);
    }
    throw new Error("SCHEDULED_RESTIC_DEADLINE");
  };
  const [first] = await completed(1);
  assert.equal(first.resticRetention.removed, 0);
  const [second, earlier] = await completed(2);
  assert.equal(earlier.id, first.id);
  assert.equal(second.resticRetention.removed, 1);
  const results = await Promise.all([first, second].map(run => request(`/api/v1/operations/${run.operationId}`)));
  const [removedId, keptId] = results.map(result => result.result.resourceId);
  assert.equal(new Set([manualId, removedId, keptId]).size, 3);
  const current = await request(schedule);
  await request(schedule, { revision: current.revision, settings: { ...current.settings, enabled: false } });
  const { items } = await request(`${base}/restic/snapshots?worldId=${encodeURIComponent(worldId)}`);
  assert.equal(items.length, 2);
  assert(items.some(item => item.snapshotId === manualId && item.origin === "manual"));
  assert(items.some(item => item.snapshotId === keptId && item.origin === "automatic"));
  assert(!items.some(item => item.snapshotId === removedId));
  assert.equal(restoreFilesChecksum(await inventoryRestoreTree(world)), original);
  assert.equal(launches.length, 1);
  await assertSourceIntact();
  report.snapshots = items;
  report.steps.push("wall-clock timer completed two restic backups of a stopped Vanilla world",
    "retention kept the latest automatic backup and the manual snapshot; world contents unchanged");
}

async function verifyLegacyRestoreQueue() {
  const world = path.join(server, "world");
  const checksum = async () => restoreFilesChecksum(await inventoryRestoreTree(world));
  const operation = id => request(`/api/v1/operations/${id}`);
  const backup = label => request(`${base}/backups`, { scope: "world-set", allowStop: false, label });
  const original = await checksum();
  const first = await backup("Queue source backup");
  const source = (await waitForOperation(() => operation(first.operation.id))).result.resourceId;
  await start("world");
  assert.equal((await request(`${base}/commands`, { command: "time set 5000" })).status, "executed");
  await stop();
  const changed = await checksum();
  assert.notEqual(changed, original);
  let release;
  holdBackup = new Promise(resolve => { release = resolve; });
  let queued;
  try {
    await backup("Active queue fixture backup");
    const endpoint = `${base}/backups/${source}/restore`;
    const { worldRevision } = await request(endpoint);
    queued = (await request(endpoint, { restoreScope: "world-set", confirmWorldName: "world", worldRevision, allowStop: true,
      startAfterRestore: false })).operation;
    assert.equal(queued.step, "waiting");
    assert.equal(await checksum(), changed);
  } finally { release(); holdBackup = undefined; }
  const restored = await waitForOperation(() => operation(queued.id));
  assert.equal(await checksum(), original);
  const guardRoot = path.join(managerRoot, "backups", serverId, restored.result.resourceId);
  const guard = path.join(guardRoot, "payload", "world");
  assert.equal(JSON.parse(await readFile(path.join(guardRoot, "manifest.json"), "utf8")).pinned, true);
  assert.equal(restoreFilesChecksum(await inventoryRestoreTree(guard)), changed);
  await start("world");
  await stop();
  assert.equal(restoreFilesChecksum(await inventoryRestoreTree(guard)), changed);
  await assertSourceIntact();
  report.steps.push("legacy restore waited behind an active backup, restored exact bytes and retained the pinned guard",
    "restored world loaded, saved and stopped normally");
}

async function verifyLegacyCatalogRestore() {
  await request("/api/v1/restic", { directory: repository, password, initialize: true });
  const world = path.join(server, "world");
  const checksum = async () => restoreFilesChecksum(await inventoryRestoreTree(world));
  const operation = id => request(`/api/v1/operations/${id}`);
  const catalog = () => request(`${base}/world-library`);
  const snapshots = worldId => request(`${base}/restic/snapshots?worldId=${encodeURIComponent(worldId)}`);
  const snapshot = async worldId => {
    const { operation: started } = await request(`${base}/restic/snapshots`, { worldId });
    return (await waitForOperation(() => operation(started.id))).result.resourceId;
  };
  const initialWorldId = (await catalog()).activeWorldId, original = await checksum();
  assert(initialWorldId);
  const oldSnapshot = await snapshot(initialWorldId);
  const backup = await request(`${base}/backups`, { scope: "world-set", allowStop: false, label: "Legacy stage fixture" });
  const backupId = (await waitForOperation(() => operation(backup.operation.id))).result.resourceId;
  await start("world");
  assert.equal((await request(`${base}/commands`, { command: "time set 5000" })).status, "executed");
  await stop();
  const changed = await checksum();
  assert.notEqual(changed, original);
  const staged = await request(`${base}/backups/${backupId}/stage-world`, {});
  assert.equal(await checksum(), changed);
  assert.equal((await catalog()).activeWorldId, initialWorldId);
  const restored = await verifyReplacement(await replaceWithStagedWorld(staged.id, initialWorldId));
  const current = await catalog(), nextWorldId = restored.result.resourceId;
  assert.equal(current.state, "ready");
  assert.equal(current.activeWorldId, nextWorldId);
  assert.notEqual(nextWorldId, initialWorldId);
  assert.equal(current.items.find(item => item.worldId === initialWorldId).state, "retired");
  assert.equal(await checksum(), original);
  const nextSnapshot = await snapshot(nextWorldId);
  assert.deepEqual((await snapshots(initialWorldId)).items.map(item => item.snapshotId), [oldSnapshot]);
  assert.deepEqual((await snapshots(nextWorldId)).items.map(item => item.snapshotId), [nextSnapshot]);
  await start("world");
  await stop();
  await assertSourceIntact();
  report.steps.push("legacy backup staged without live writes and restored with a new catalog identity",
    "restic snapshots remained bound to their separate world identities", "restored world loaded, saved and stopped normally");
}

async function replaceWithStagedWorld(uploadId, expectedWorldId) {
  const plan = await request(`${base}/world-library/replacement-plan`, { uploadId });
  assert(plan.executionAvailable);
  assert.equal(plan.currentWorldId, expectedWorldId);
  const approval = Object.fromEntries(["uploadId", "uploadRevision", "libraryRevision", "currentWorldId",
    "currentWorldRevision", "currentContentRevision", "propertiesRevision"].map(key => [key, plan[key]]));
  const replacement = await request(`${base}/world-library/replace`, { ...approval, confirmWorldName: plan.currentWorldName });
  await waitForOperation(() => request(`/api/v1/operations/${replacement.operation.id}`));
  return replacement.operation.id;
}

const verifyReplacement = operationId => request(`${base}/world-library/replacement-verification`, {
  operationId, intent: "confirm-current-state",
});

async function verifyFreshProcess(operationId, expectedWorldId, predecessorId) {
  const nonce = randomUUID();
  await writeFile(path.join(root, "restart-owner.json"), JSON.stringify({ nonce, operationId, expectedWorldId,
    directoryIdentity: await backupDirectoryIdentity(root) }), { flag: "wx" });
  const entry = fileURLToPath(new URL("./restic-replacement-reopen.mjs", import.meta.url));
  const runChild = (...mode) => {
    const child = spawn(process.execPath, ["--import", "tsx", entry, root, nonce, operationId, expectedWorldId, ...mode],
      { cwd: workspace, shell: false, windowsHide: true, stdio: ["ignore", "inherit", "inherit"] });
    return new Promise((resolve, reject) => {
      child.once("error", reject);
      child.once("close", (code, signal) => resolve({ pid: child.pid, code, signal }));
    });
  };
  if (interruptRecovery) {
    const interrupted = await runChild("--interrupt-after-save");
    assert.equal(interrupted.code, 91);
    assert.equal(interrupted.signal, null);
    const marker = JSON.parse(await readFile(path.join(root, "restart-interruption.json"), "utf8"));
    assert.deepEqual(marker, { pid: interrupted.pid, operationId, activeWorldId: expectedWorldId,
      boundary: "after-receipt-save-before-response", launchAttempts: 0 });
    const store = new JsonOperationStore(managerRoot);
    const latest = (await store.read(operationId)).operation;
    assert.equal(latest.state, "succeeded");
    assert.equal(latest.result.resourceId, expectedWorldId);
    assert.equal((await store.read(predecessorId)).operation.state, "interrupted");
    report.recoveryInterruption = { ...interrupted, boundary: marker.boundary, latestReceipt: latest.state, predecessorReceipt: "interrupted" };
  }
  const { pid, ...outcome } = await runChild();
  assert.deepEqual(outcome, { code: 0, signal: null });
  const evidence = JSON.parse(await readFile(path.join(root, "restart-result.json"), "utf8"));
  assert.deepEqual(evidence, { pid, operationId, activeWorldId: expectedWorldId,
    earlyStart: "RECOVERY_REQUIRED", discoveredCompletion: true, launchAttempts: 0, closed: true });
  assert.notEqual(evidence.pid, process.pid);
  report.freshProcessRecovery = { parentPid: process.pid, childPid: evidence.pid, ...outcome,
    earlyStart: evidence.earlyStart, discoveredCompletion: evidence.discoveredCompletion, launchAttempts: 0 };
}

try {
  await open();
  await start("world");
  await stop();
  report.steps.push("fresh world generated and saved");
  await app.close(); app = undefined;
  await open(true);
  if (scheduled) {
    await verifyScheduledRestic();
    report.result = "PASS";
  } else if (legacyQueue || legacyStage) {
    await (legacyQueue ? verifyLegacyRestoreQueue() : verifyLegacyCatalogRestore());
    report.result = "PASS";
  } else {
  assert.deepEqual(await request("/api/v1/restic"), { configured: true, connected: false });
  await request("/api/v1/restic", { directory: repository, password, initialize: true });
  const worldId = (await request(`${base}/world-library`)).activeWorldId;
  assert(worldId);
  const originalFiles = await inventoryRestoreTree(path.join(server, "world"));
  const original = restoreFilesChecksum(originalFiles);
  const backup = async () => {
    const { operation } = await request(`${base}/restic/snapshots`, { worldId });
    const done = await waitForOperation(() => request(`/api/v1/operations/${operation.id}`));
    return done.result.resourceId;
  };
  const first = await backup();
  await start("world");
  await assert.rejects(request(`${base}/restic/snapshots`, { worldId }), { code: "SERVER_MUST_BE_STOPPED" });
  const changed = await request(`${base}/commands`, { command: "time set 5000" });
  assert.equal(changed.status, "executed");
  assert.match(changed.output, /5000/u);
  await stop();
  const changedChecksum = restoreFilesChecksum(await inventoryRestoreTree(path.join(server, "world")));
  assert.notEqual(changedChecksum, original);
  const second = await backup();
  assert.notEqual(first, second);
  report.snapshots = (await request(`${base}/restic/snapshots?worldId=${encodeURIComponent(worldId)}`)).items;
  const firstInfo = report.snapshots.find(item => item.snapshotId === first), secondInfo = report.snapshots.find(item => item.snapshotId === second);
  assert.equal(report.snapshots.length, 2);
  assert.equal(secondInfo.parentId, first);
  assert(secondInfo.transferredBytes >= 0 && secondInfo.transferredBytes < firstInfo.transferredBytes);
  assert(secondInfo.processedBytes > secondInfo.transferredBytes);
  const upload = await request(`${base}/restic/stage-restore`, { worldId, snapshotId: first });
  const restored = path.join(managerRoot, "world-imports", upload.id, "world");
  assert.equal(restoreFilesChecksum(await inventoryRestoreTree(restored)), original);
  report.steps.push("two snapshots, incremental parent and byte-identical staging restore");
  const replacement = await replaceWithStagedWorld(upload.id, worldId);
  assert.equal(restoreFilesChecksum(await inventoryRestoreTree(path.join(server, "world"))), original);
  const backupRoot = path.join(managerRoot, "backups", serverId);
  const guards = await readdir(backupRoot);
  assert.equal(guards.length, 1);
  const protection = path.join(backupRoot, guards[0]);
  assert.equal(JSON.parse(await readFile(path.join(protection, "manifest.json"), "utf8")).pinned, true);
  assert.equal(restoreFilesChecksum(await inventoryRestoreTree(path.join(protection, "payload", "world"))), changedChecksum);
  report.steps.push("existing guarded replacement installed the snapshot and preserved the previous world");
  const verified = await verifyReplacement(replacement);
  assert.equal(verified.state, "succeeded");
  assert.equal((await request(`${base}/world-library`)).activeWorldId, verified.result.resourceId);
  assert.equal((await request(`${base}/restic/snapshots?worldId=${encodeURIComponent(worldId)}`)).items.length, 2);
  report.steps.push("replacement verified and active UUID published through the existing API");
  await start("world");
  await stop();
  if (repeatRestore) {
    const firstWorldId = verified.result.resourceId;
    const beforeSecond = restoreFilesChecksum(await inventoryRestoreTree(path.join(server, "world")));
    const staged = await request(`${base}/restic/stage-restore`, { worldId, snapshotId: second, mode: "replace" });
    if (interruptMove) secondMove = { uploadId: staged.id, currentWorldId: firstWorldId, beforeSecond, restored: changedChecksum };
    const next = await replaceWithStagedWorld(staged.id, firstWorldId);
    assert.equal(restoreFilesChecksum(await inventoryRestoreTree(path.join(server, "world"))), changedChecksum);
    const secondGuard = (await readdir(backupRoot)).filter(id => id !== guards[0]);
    assert.equal(secondGuard.length, 1);
    const guardRoot = path.join(backupRoot, secondGuard[0]);
    assert.equal(JSON.parse(await readFile(path.join(guardRoot, "manifest.json"), "utf8")).pinned, true);
    assert.equal(restoreFilesChecksum(await inventoryRestoreTree(path.join(guardRoot, "payload", "world"))), beforeSecond);
    report.steps.push("retired snapshot installed and both guard backups retained");
    const intendedActive = (await request(`${base}/world-library`)).activeWorldId;
    assert(intendedActive && intendedActive !== worldId && intendedActive !== firstWorldId);
    await app.close(); app = undefined;
    if (freshProcess) await verifyFreshProcess(next, intendedActive, replacement);
    await open(true);
    await assert.rejects(request(`${base}/actions/start`, {}), { code: "RECOVERY_REQUIRED" });
    assert.equal(launches.length, 3);
    const updated = await verifyReplacement(next);
    assert.equal(updated.state, "succeeded");
    const library = await request(`${base}/world-library`);
    assert.equal(library.activeWorldId, updated.result.resourceId);
    assert.equal(new Set([worldId, firstWorldId, library.activeWorldId]).size, 3);
    for (const retired of [worldId, firstWorldId]) assert.equal(library.items.find(item => item.worldId === retired)?.state, "retired");
    report.steps.push("rebuilt Fastify Manager rejected early start and then verified the full replacement chain");
    await start("world");
    await stop();
    assert.equal(restoreFilesChecksum(await inventoryRestoreTree(path.join(guardRoot, "payload", "world"))), beforeSecond);
  }
  assert.equal(restoreFilesChecksum(await inventoryRestoreTree(path.join(protection, "payload", "world"))), changedChecksum);
  await assertSourceIntact();
  report.steps.push("restored world loaded and saved, source and prior world unchanged");
  report.result = "PASS";
  }
} catch (error) {
  report.error = String(error?.stack ?? error).replaceAll(password, "[redacted]").replaceAll(rcon, "[redacted]")
    .replaceAll(workspace, "[workspace]").replaceAll(source.root, "[source]").replaceAll(root, "[fixture]");
  process.exitCode = 1;
} finally {
  if (app) {
    if (launches.some(({ child }) => child.exitCode === null && child.signalCode === null)) await stop().catch(() => undefined);
    await app.close();
  }
  report.javaStarts = launches.length;
  report.liveJava = launches.filter(({ child }) => child.exitCode === null && child.signalCode === null).length;
  if (report.liveJava) { report.result = "FAIL"; process.exitCode = 1; }
  await writeFile(path.join(root, "result.json"), JSON.stringify(report, null, 2), { flag: "wx" });
  console.log(JSON.stringify({ ...report, evidence: path.relative(workspace, path.join(root, "result.json")) }));
}
