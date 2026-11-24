// Reopen a previously owned isolated real-Java fixture. Only lifecycle modes
// permit one ordinary managed launch.
import assert from 'node:assert/strict';
import { createHash, randomUUID } from 'node:crypto';
import { spawn } from 'node:child_process';
import { setTimeout as delay } from 'node:timers/promises';
import { lstat, open, readFile, realpath, writeFile } from 'node:fs/promises';
import { closeSync, fstatSync, lstatSync, openSync, readFileSync, realpathSync } from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
import { createLocalAdapters } from '../../apps/api/src/config/bootstrap.ts';
import { LocalRuntimeFactory } from '../../apps/api/src/infra/runtime/index.ts';
import { AdapterRegistry } from '../../apps/api/src/adapters/registry.ts';
import { ActiveWorldStateStore, worldIdentity } from '../../apps/api/src/services/active-world-state-store.ts';
import { JsonOperationStore } from '../../apps/api/src/services/operation-store.ts';
import { OperationService } from '../../apps/api/src/services/operation-service.ts';
import { TransactionJournalStore } from '../../apps/api/src/services/transaction-journal.ts';
import { BackupService } from '../../apps/api/src/services/backup-service.ts';
import { WorldLibraryStore } from '../../apps/api/src/services/world-library-store.ts';
import { WorldGenerationService } from '../../apps/api/src/services/world-generation-service.ts';
import { inventoryRestoreTree, restoreFilesChecksum } from '../../apps/api/src/services/restore-files.ts';
import { buildApp } from '../../apps/api/src/app.ts';
import { parseProperties } from '../../apps/api/src/config/properties.ts';
import { editablePropertyEntries } from '../../apps/api/src/services/properties-grammar.ts';
import { createRedactor, isSensitiveKey } from '../../apps/api/src/infra/runtime/redactor.ts';
import { WorldActivationPlanService } from '../../apps/api/src/services/world-activation-plan-service.ts';
import { WorldActivationHistoryProtection } from '../../apps/api/src/services/world-activation-history-protection.ts';
import { WorldActivationLiveHistory } from '../../apps/api/src/services/world-activation-live-history.ts';
import { WorldActivationService } from '../../apps/api/src/services/world-activation-service.ts';
import { verifyGenerationActivationSource, verifyGenerationActivationHistoryProtection } from '../../apps/api/src/services/world-generation-activation-source.ts';
import { verifyActivationProtection } from '../../apps/api/src/services/world-activation-protection.ts';
import { readPrivatePropertiesFile } from '../../apps/api/src/services/properties-private-file.ts';
import { generationReferenceObjectWitness } from '../../apps/api/src/services/world-generation-genesis-reference.ts';
import { worldTransitionEvent } from '../../apps/api/src/services/world-transition-records.ts';

assert.equal(process.argv.length, 5);
const [runId, mode, manifestName] = process.argv.slice(2);
assert.match(runId, /^worlds-v2-generation-real-[0-9a-f-]{36}$/u);
assert(['finalize', 'inspect', 'recover', 'lifecycle', 'switch-original', 'switch-generated', 'inspect-generation-history', 'recover-successor',
  'crash-switch-original', 'recover-crash', 'mixed-prepare', 'mixed-switch', 'mixed-recover', 'mixed-lifecycle'].includes(mode));
assert.match(manifestName, /^worlds-v2-settlement-candidate-[0-9a-f-]{36}\.json$/u);
const workspace = fileURLToPath(new URL('../../', import.meta.url));
const root = path.join(workspace, 'test-results', runId), manager = path.join(root, 'manager'), server = path.join(root, 'server');
const crashMode = mode === 'crash-switch-original', recoverCrash = mode === 'recover-crash';
const mixedSwitch = mode === 'mixed-switch';
const mixed = mixedSwitch || mode === 'mixed-recover' || mode === 'mixed-lifecycle';
const mixedPrepare = mode === 'mixed-prepare';
const lifecycle = mode === 'lifecycle' || mode === 'mixed-lifecycle';
const crashMarker = path.join(root, 'activation-head-crash.json');
const sha = bytes => createHash('sha256').update(bytes).digest('hex');
for (const directory of [workspace, path.join(workspace, 'test-results'), root, manager, server]) {
  const info = await lstat(directory);
  assert(info.isDirectory() && !info.isSymbolicLink());
  assert.equal((await realpath(directory)).toLowerCase(), path.resolve(directory).toLowerCase());
}
const owner = JSON.parse(await readFile(path.join(root, 'owner.json')));
const previous = JSON.parse(await readFile(path.join(root, 'result.json')));
assert.equal(owner.kind, 'lt-authorized-vanilla-fresh-copy'); assert.equal(owner.runId, runId);
assert.equal(previous.result, 'PASS'); assert(previous.managedLifecycle);
assert(previous.cleanup.childrenClosed && previous.cleanup.managerClosed && previous.cleanup.generationClosed);
assert.equal(previous.cleanup.forcedOwnedChildren, 0);
const manifestBytes = await readFile(path.join(workspace, 'test-results', manifestName));
const manifest = JSON.parse(manifestBytes);
const metadata = ['package.json', 'package-lock.json', 'apps/api/package.json', 'apps/api/tsconfig.json',
  'packages/contracts/package.json', 'packages/contracts/tsconfig.json', 'tsconfig.base.json'];
for (const required of ['packages/contracts/dist/index.js', ...metadata,
  'apps/api/src/services/world-generation-service.ts', 'tests/acceptance/worlds-v2-settlement-reopen.mjs']) {
  assert(manifest.files.some(entry => entry.path === required), 'RUNTIME_CANDIDATE_INCOMPLETE');
}
for (const entry of manifest.files) {
  assert(metadata.includes(entry.path) || /^(?:apps\/api\/src|packages\/contracts\/src|tests\/acceptance)\/[a-zA-Z0-9_./-]+\.(?:ts|mjs)$/u.test(entry.path) ||
    /^packages\/contracts\/dist\/[a-zA-Z0-9_./-]+\.js$/u.test(entry.path));
  assert(!entry.path.split('/').includes('..'));
  assert.equal(sha(await readFile(path.join(workspace, entry.path))), entry.sha256, 'CANDIDATE_CHANGED');
}
const configBytes = await readFile(path.join(manager, 'config.json')), config = JSON.parse(configBytes);
assert.equal(config.servers.length, 1);
const registration = config.servers[0], serverId = 'v2-real-test';
assert.equal(registration.id, serverId);
assert.equal(path.resolve(registration.root).toLowerCase(), server.toLowerCase());
assert.equal(registration.jarFile, 'server.jar');
assert.deepEqual(registration.jvmArgs, ['-Xms512M', '-Xmx1G']);
assert.deepEqual(registration.serverArgs, ['nogui']);
assert.match((await readFile(path.join(server, 'eula.txt'))).toString('utf8'), /^\s*eula=true\s*$/mu);
function isolatedProperties() {
  const file = path.join(server, 'server.properties');
  assert.equal(realpathSync(file).toLowerCase(), file.toLowerCase());
  const before = lstatSync(file, { bigint: true });
  const identity = stat => `${stat.dev}:${stat.ino}:${stat.birthtimeNs}:${stat.size}:${stat.mtimeNs}:${stat.ctimeNs}`;
  assert(before.isFile() && !before.isSymbolicLink() && before.nlink === 1n && before.size <= 1024n * 1024n);
  const fd = openSync(file, 'r'); let bytes;
  try {
    assert.equal(identity(fstatSync(fd, { bigint: true })), identity(before));
    bytes = readFileSync(fd);
    assert.equal(identity(fstatSync(fd, { bigint: true })), identity(before));
    assert.equal(identity(lstatSync(file, { bigint: true })), identity(before));
    const text = new TextDecoder('utf-8', { fatal: true }).decode(bytes), entries = editablePropertyEntries(text);
    assert.equal(new Set(entries.map(([key]) => key)).size, entries.length, 'AMBIGUOUS_PROPERTIES');
    assert.equal(parseProperties(text).get('server-ip'), '127.0.0.1', 'LOOPBACK_REQUIRED');
    return { identity: identity(before), checksum: sha(bytes) };
  } finally { bytes?.fill(0); closeSync(fd); }
}
const propertiesAtAdmission = isolatedProperties();
const redactor = createRedactor({ secrets: () => [...parseProperties(readFileSync(path.join(server, 'server.properties'), 'utf8'))]
  .filter(([key]) => isSensitiveKey(key)).map(([, value]) => value) });
const redact = text => redactor.redactText(text).split(server).join('[ISOLATED_SERVER]').split(workspace).join('[WORKSPACE]')
  .replace(/(?:file:\/*)?[A-Z]:[\\/][^\r\n"<>|]*/giu, '[LOCAL_PATH]');
for (const [file, expected] of [[path.join(server, 'server.jar'), previous.sourceJarSha256], [registration.javaExecutable, previous.javaSha256]]) {
  assert(path.isAbsolute(file)); const info = await lstat(file);
  assert(info.isFile() && !info.isSymbolicLink() && info.nlink === 1);
  assert.equal((await realpath(file)).toLowerCase(), path.resolve(file).toLowerCase());
  assert.equal(sha(await readFile(file)), expected);
}
let adapters = [], generation, app, launches = 0, owned, activationOwner;
let closing = false;
const lifecycleIds = [];
const result = { result: 'BLOCKED', mode, nodePid: process.pid, minecraftLaunches: 0, candidateManifestSha256: sha(manifestBytes),
  scope: crashMode || recoverCrash ? 'Independent Node exit and reopen at the durable activation head; zero Minecraft launches.' :
    mode === 'inspect-generation-history' ? 'Read-only generation/activation protection and inactive-target provenance; recovery gate retained; zero Minecraft.' :
    mode === 'switch-original' ? 'Metadata-only first schema15 activation to original world in the owned isolated fixture; zero Minecraft launches.' :
    mode === 'switch-generated' ? 'Return to generated world through local API in the owned isolated fixture; zero Minecraft launches.' :
    lifecycle ? 'One ordinary managed Java start/save/stop in the confirmed owned isolated world; no source changes.' :
    mixedPrepare ? 'Replace from the confirmed pinned original-world backup. Runtime dispatch forbidden.' :
    mixedSwitch ? 'Independently recover the replacement, then switch to the original and back. Runtime dispatch forbidden.' :
    mixed ? 'Independent Node startup of the mixed replacement and activation history. Runtime dispatch forbidden.' : mode === 'recover' ? 'Independent Node buildApp; opt-in admitted-current startup settlement; no Minecraft. Pinned Java version probe permitted.' :
    'Independent Node process; metadata-only explicit settlement or opt-in-disabled inspection. Pinned Java version probe permitted.' };
try {
  adapters = await createLocalAdapters(manager, new LocalRuntimeFactory({ spawnProcess(executable, args, options) {
    assert(lifecycle, 'MINECRAFT_START_FORBIDDEN');
    assert.equal(launches, 0, 'SINGLE_OWNED_LAUNCH_ONLY');
    assert.equal(executable, registration.javaExecutable); assert.equal(options.cwd, server);
    assert.deepEqual([...args], ['-Xms512M', '-Xmx1G', '-jar', path.join(server, 'server.jar'), 'nogui']);
    assert.equal(options.shell, false); assert.equal(options.windowsHide, true);
    assert.deepEqual(isolatedProperties(), propertiesAtAdmission, 'PROPERTIES_CHANGED_BEFORE_SPAWN');
    const child = spawn(executable, args, options); launches++;
    owned = { child, pid: child.pid, closed: false, code: null, signal: null, output: '', stdout: '', stderr: '', overflow: false };
    for (const channel of ['stdout', 'stderr']) child[channel].on('data', bytes => {
      if (owned.output.length + bytes.length > 8 * 1024 ** 2) owned.overflow = true;
      else { const text = bytes.toString('utf8'); owned.output += text; owned[channel] += text; }
    });
    child.once('close', (code, signal) => { owned.closed = true; owned.code = code; owned.signal = signal; });
    child.stdin.on('error', () => {});
    return child;
  } }));
  const adapter = adapters.find(item => item.serverId === serverId);
  assert(adapter); assert.equal(adapter.plan.serverInfo.type, 'vanilla'); assert.equal(adapter.plan.serverInfo.minecraftVersion, '26.3');
  const registry = new AdapterRegistry(adapters), clock = { now: () => new Date() };
  const journal = new TransactionJournalStore(manager), store = new JsonOperationStore(manager);
  const returning = mode === 'switch-generated';
  const successorRecovery = mode === 'recover-successor' || returning || crashMode || recoverCrash || mixed;
  const inspectOnly = mode === 'inspect-generation-history' || successorRecovery;
  const operations = new OperationService(store, clock, journal);
  if (!inspectOnly) await operations.initialize();
  const states = new ActiveWorldStateStore(manager, adapters);
  const slotPath = path.join(manager, 'active-worlds', serverId + '.json');
  const slotWitness = async () => {
    const identity = await generationReferenceObjectWitness(slotPath), file = await readPrivatePropertiesFile(slotPath, 16 * 1024);
    try { assert.equal(await generationReferenceObjectWitness(slotPath), identity); return { identity, checksum: file.checksum }; }
    finally { file.bytes.fill(0); }
  };
  const slotBefore = inspectOnly && !returning && !crashMode && !lifecycle && !mixedSwitch ? await slotWitness() : undefined;
  const protectedSlots = inspectOnly ? new Set([serverId]) : undefined;
  const library = new WorldLibraryStore(manager, clock, { journal, receipts: store, registeredExecutionDigest: binding => {
    const identity = adapter.getRegisteredExecutionIdentity?.();
    return identity && binding.serverId === serverId && binding.rootPath === server ? sha(JSON.stringify(identity)) : undefined;
  } });
  const backups = new BackupService(registry, operations, journal, manager, clock);
  generation = new WorldGenerationService(registry, operations, journal, backups, manager, library, store, false, states);
  const raw = await store.list(), stopId = previous.managedLifecycle.stopOperationId;
  const receiptFiles = async () => {
    const values = [];
    for (const record of raw) {
      const file = path.join(manager, 'operations', record.operation.id + '.json');
      const identity = await generationReferenceObjectWitness(file), value = await readPrivatePropertiesFile(file, 64 * 1024);
      try {
        assert.equal(await generationReferenceObjectWitness(file), identity);
        values.push({ id: record.operation.id, checksum: value.checksum, objectIdentity: identity });
      } finally { value.bytes.fill(0); }
    }
    return values;
  };
  result.rawReceiptFilesBefore = await receiptFiles();
  let crash;
  if (recoverCrash) {
    crash = JSON.parse(await readFile(crashMarker, 'utf8'));
    assert.equal(crash.runId, runId); assert.notEqual(crash.nodePid, process.pid);
    assert.equal(crash.candidateManifestSha256, result.candidateManifestSha256);
    assert.equal(crash.boundary, 'committed-head-before-terminal-receipt');
    assert.equal(crash.minecraftLaunches, 0);
    assert.deepEqual(crash.slot, slotBefore);
    assert.deepEqual(result.rawReceiptFilesBefore.find(value => value.id === crash.operationId), crash.receipt);
    for (const witness of crash.preexistingReceipts) {
      assert.deepEqual(result.rawReceiptFilesBefore.find(value => value.id === witness.id), witness);
    }
    const parked = raw.find(value => value.operation.id === crash.operationId)?.operation;
    assert.equal(parked?.state, 'running'); assert.equal(parked.result, null);
  }
  assert.deepEqual([...await states.initialize(undefined, undefined, undefined, undefined, undefined, protectedSlots)], []);
  const snapshot = states.snapshot(serverId); assert(snapshot?.levelName && snapshot.state === 'active');
  const world = path.join(server, snapshot.levelName), before = restoreFilesChecksum(await inventoryRestoreTree(world));
  const originalWorld = path.join(server, 'world');
  if (mode === 'inspect-generation-history' || returning) assert.equal(world.toLowerCase(), originalWorld.toLowerCase());
  if (!inspectOnly) assert.notEqual(world.toLowerCase(), originalWorld.toLowerCase());
  const originalBefore = restoreFilesChecksum(await inventoryRestoreTree(originalWorld));
  if (recoverCrash) assert.equal(originalBefore, crash.worlds.original);
  let inactiveGenerated;
  let mixedHistory;
  if (successorRecovery) {
    const current = await library.list({ serverId, rootPath: server }, snapshot);
    const generated = current.items.find(item => item.worldId === previous.candidateWorldId && item.state === 'present');
    assert.equal(current.state, 'ready');
    if (mixed) {
      const scan = await journal.scanExisting();
      assert(!scan.issues.some(issue => !issue.serverId || issue.serverId === serverId), 'MIXED_SCAN_UNVERIFIED');
      mixedHistory = scan.records.filter(item => item.intent.serverId === serverId &&
        (item.intent.worldReplacement || item.intent.worldActivation)).sort((a, b) => worldTransitionEvent(a).sequence - worldTransitionEvent(b).sequence);
      assert.deepEqual(mixedHistory.map(record => record.schemaVersion), mixedSwitch ? [13] : [13, 15, 11], 'MIXED_HISTORY_REQUIRED');
      const events = mixedHistory.map(worldTransitionEvent);
      assert.deepEqual(events.map(event => event.sequence), mixedSwitch ? [1] : [1, 2, 3]);
      assert(mixedHistory.every(record => record.state === 'committed'));
      assert.equal(events[0].previous.worldId, previous.candidateWorldId);
      if (!mixedSwitch) {
        assert.equal(events[1].predecessorTransactionId, events[0].transactionId);
        assert.equal(events[2].predecessorTransactionId, events[1].transactionId);
        assert.deepEqual(events[1].previous, events[0].next);
        assert.deepEqual(events[2].previous, events[1].next);
        assert.deepEqual(events[2].next, events[0].next);
      }
      assert.equal(current.activeWorldId, events.at(-1).next.worldId);
      assert(!generated && world.toLowerCase() !== originalWorld.toLowerCase());
      result.mixedHistory = mixedHistory.map(record => ({ schemaVersion: record.schemaVersion,
        operationId: record.intent.operationId, digest: sha(JSON.stringify(record)) }));
    } else assert(generated);
    if (generated && generated.levelName !== snapshot.levelName) {
      const directory = path.join(server, generated.levelName);
      inactiveGenerated = { directory, checksum: restoreFilesChecksum(await inventoryRestoreTree(directory)) };
    }
    if (recoverCrash) assert.equal(inactiveGenerated?.checksum, crash.worlds.generated);
  }
  let expectedActiveWorldId = previous.candidateWorldId;
  if (!inspectOnly) assert.equal(operations.getServerState(serverId).recoveryRequired, true);
  if (mode === 'finalize') {
    try { await store.readWorldGenerationSettlement(stopId); }
    catch (error) { if (error.code !== 'ENOENT') throw error; await generation.recordFirstManagedStopSettlement(serverId, stopId, () => undefined); }
    await generation.publishFirstManagedStopSettlement(serverId, stopId, () => undefined);
    await generation.projectFirstManagedStopSettlement(serverId, stopId, () => undefined);
    const projected = await generation.releaseFirstManagedStopSettlement(serverId, stopId, () => undefined);
    assert.equal(projected.length, 4); assert(projected.every(operation => operation.state === 'succeeded'));
    assert.equal(operations.getServerState(serverId).recoveryRequired, false);
    result.terminalProjection = 'PASS'; result.initialRecoveryRelease = 'PASS';
  } else if (mode === 'switch-original') {
    const restored = await generation.reconcileInitialSettledGeneration(serverId, () => undefined);
    assert.equal(restored.state, 'settled'); assert.equal(restored.recoveryRequired, false);
    const listed = await library.list({ serverId, rootPath: server }, states.snapshot(serverId));
    assert.equal(listed.state, 'ready'); assert.equal(listed.activeWorldId, previous.candidateWorldId);
    const original = listed.items.find(item => item.levelName === 'world'); assert(original && original.worldId !== listed.activeWorldId);
    const sourceProof = (id, worldId, revision) => {
      assert.equal(id, serverId); assert.equal(worldId, original.worldId);
      return verifyGenerationActivationSource(adapter, manager, library, journal, backups, worldId, revision, () => {
        assert(!closing, 'ACCEPTANCE_CLOSING'); return undefined;
      });
    };
    const protection = new WorldActivationHistoryProtection(registry, journal, library, backups, manager);
    const plans = new WorldActivationPlanService(registry, operations, library, states,
      async (id, worldId, revision) => { await sourceProof(id, worldId, revision); });
    const controller = new WorldActivationService(registry, operations, journal, library, plans, states, backups, manager,
      clock, async () => { assert(!closing, 'ACCEPTANCE_CLOSING'); }, protection, sourceProof);
    const plan = await plans.plan(serverId, original.worldId);
    const operation = await controller.activate(serverId, { ...plan, confirmWorldName: plan.levelName }, randomUUID());
    activationOwner = { operations, id: operation.id };
    lifecycleIds.push(operation.id);
    result.activationOperationId = operation.id;
    const deadline = performance.now() + 120_000;
    let terminal;
    while (performance.now() < deadline) {
      terminal = operations.get(operation.id);
      if (['succeeded', 'failed', 'interrupted'].includes(terminal.state)) break;
      await delay(100);
    }
    result.activationState = terminal.state; result.activationErrorCode = terminal.error?.code ?? null;
    assert.equal(terminal.state, 'succeeded', terminal.error?.code ?? 'ACTIVATION_NOT_COMPLETED');
    const records = (await journal.scan()).records.filter(record => record.intent.operationId === operation.id);
    assert.equal(records.length, 1);
    const record = records[0], value = record.intent.worldActivation;
    assert.equal(record.schemaVersion, 15); assert.equal(record.state, 'committed');
    assert.equal(value.sequence, 1); assert.equal(value.predecessorTransactionId, null);
    assert.equal(value.previousWorldId, previous.candidateWorldId); assert.equal(value.worldId, original.worldId);
    assert(value.sourceGeneration && value.guardBackupId !== value.sourceGeneration.guardBackupId);
    const protectionProof = await verifyActivationProtection(record, server, manager, backups); await protectionProof.recheck();
    const newGuard = await backups.exportSource(serverId, value.guardBackupId);
    assert.equal(newGuard.manifest.pinned, true);
    const payloadChecksum = restoreFilesChecksum(await inventoryRestoreTree(path.join(newGuard.directory, 'payload', value.previousName)));
    assert.equal(payloadChecksum, value.currentContentChecksum);
    result.protectiveBackup = { id: value.guardBackupId, pinned: newGuard.manifest.pinned,
      manifestChecksum: newGuard.manifest.checksumSha256, payloadChecksum };
    assert.equal(states.snapshot(serverId).levelName, 'world');
    assert.equal(operations.getServerState(serverId).recoveryRequired, false);
    expectedActiveWorldId = original.worldId;
    result.firstGenerationActivation = 'PASS_SERVICE_LAYER';
    result.activationTransactionId = record.transactionId; result.selectedWorldId = original.worldId;
    result.protectiveBackupId = value.guardBackupId;
  } else if (mode === 'inspect-generation-history') {
    const protection = new WorldActivationHistoryProtection(registry, journal, library, backups, manager, async id => {
      assert.equal(id, serverId);
      return verifyGenerationActivationHistoryProtection(adapter, manager, library, journal, backups, () => undefined);
    });
    const listed = await library.list({ serverId, rootPath: server }, states.snapshot(serverId));
    assert.equal(listed.state, 'ready');
    const original = listed.items.find(item => item.levelName === 'world'), generated = listed.items.find(item => item.worldId === previous.candidateWorldId);
    assert(original && generated); assert.equal(listed.activeWorldId, original.worldId);
    const generatedPath = path.join(server, generated.levelName), generatedBefore = restoreFilesChecksum(await inventoryRestoreTree(generatedPath));
    const history = await protection.verify(serverId); await history.recheckProtection();
    assert.equal(history.records.length, 1); assert.equal(history.records[0].schemaVersion, 15);
    assert.equal(history.generationCandidate.genesis.worldId, previous.candidateWorldId);
    const target = await protection.verifyTarget(serverId, generated.worldId, listed.revision);
    assert.equal(target.kind, 'activation-guard'); assert.equal(target.transactionId, history.records[0].transactionId);
    assert.equal(target.guardBackupId, history.records[0].intent.worldActivation.guardBackupId);
    assert.equal(target.checksum, generatedBefore);
    await target.historyProof.recheckProtection();
    const liveHistory = new WorldActivationLiveHistory(registry, journal, library, protection, {
      withLease() { throw new Error('NO_IMPORT_LEASE_EXPECTED'); },
      validatedSource() { throw new Error('NO_IMPORTED_SOURCE_EXPECTED'); }
    }, manager);
    let revoked = false;
    const proof = await liveHistory.inspectAdmittedGenerationSuccessor(serverId, stopId, () => {
      assert(!revoked, 'SUCCESSOR_INSPECTION_REVOKED');
    });
    const successor = proof.evidence;
    try {
    assert.equal(proof.inspectionOnly, true);
    assert.equal(successor.admission.worldId, generated.worldId);
    assert.equal(successor.admission.stopOperationId, stopId);
    await assert.rejects(library.inspectSuccessorAdmission({ serverId, rootPath: server }, '0'.repeat(64)));
    assert.equal(successor.worldId, original.worldId);
    assert.equal(successor.activeSlot.state.levelName, original.levelName);
    assert.deepEqual(successor.transactionIds, history.records.map(record => record.transactionId));
    assert.deepEqual(successor.verifiedOperations.map(item => item.operationId), history.records.map(record => record.intent.operationId));
    await proof.recheck();
    proof.close();
    revoked = true;
    await assert.rejects(proof.recheck(), /SUCCESSOR_INSPECTION_REVOKED/u);
    } finally { proof.dispose(); }
    result.successorHistoricalAdmission = 'PASS_READ_ONLY';
    result.successorLiveObservation = 'PASS_READ_ONLY';
    assert.equal(restoreFilesChecksum(await inventoryRestoreTree(generatedPath)), generatedBefore);
    expectedActiveWorldId = original.worldId;
    result.historicalGenerationProtection = 'PASS_READ_ONLY'; result.latestDepartureTarget = 'PASS';
    result.recoveryConsumerInvoked = false; result.generatedWorldUnchanged = true;
  } else if (mode === 'recover' || mode === 'lifecycle' || successorRecovery || mixedPrepare) {
    if (successorRecovery && !returning && !mixed) {
      await operations.initialize();
      const foreign = randomUUID();
      operations.requireTransactionRecovery(serverId, foreign);
      let inspected = false;
      await assert.rejects(operations.restoreGenerationSuccessorSettlement(serverId, stopId, () => undefined, async () => {
        inspected = true; throw new Error('UNRELATED_RECOVERY_CAUSE_ACCEPTED');
      }));
      assert.equal(inspected, false);
      assert.equal(operations.getServerState(serverId).recoveryRequired, true);
      assert.equal(operations.get(stopId).state, 'interrupted');
      result.unrelatedCauseRejected = true;
    }
    app = buildApp({ mode: 'local', adapters, managerRoot: manager, transactionJournal: journal, operationStore: store,
      activeWorldState: states, backupSchedulerTimers: false, worldGenerationSettlementRecovery: true, worldActivationExecution: true,
      worldReplacementExecution: mixed || mixedPrepare });
    await app.ready(); await app.managerRecovery.wait();
    const response = await app.inject({ url: `/api/v1/servers/${serverId}/world-library`, headers: { host: '127.0.0.1:8080' } });
    assert.equal(response.statusCode, 200); assert.equal(response.json().data.state, 'ready');
    if (successorRecovery) {
      const selected = response.json().data.items.find(item => item.levelName === snapshot.levelName && item.state === 'present');
      assert(selected); expectedActiveWorldId = selected.worldId;
      const anchor = await store.readWorldGenerationAdmission(stopId), scan = await journal.scanExisting();
      const activation = scan.records.filter(item => item.intent.serverId === serverId && item.intent.worldActivation);
      activation.sort((a, b) => a.intent.worldActivation.sequence - b.intent.worldActivation.sequence);
      if (mixedSwitch) assert.equal(activation.length, 0);
      else assert(activation.length && activation.at(-1).intent.worldActivation.worldId === expectedActiveWorldId);
      const ids = [...anchor.rawRecords.map(item => item.operationId), ...(mixedHistory ?? activation).map(item => item.intent.operationId)];
      for (const id of ids) {
        const view = await app.inject({ url: `/api/v1/operations/${id}`, headers: { host: '127.0.0.1:8080' } });
        assert.equal(view.statusCode, 200); assert.equal(view.json().data.state, 'succeeded');
        if (recoverCrash && id === crash.operationId) assert.equal(view.json().data.result?.resourceId, crash.targetWorldId);
      }
      result.projectedSuccessorOperations = ids.length;
      if (recoverCrash) {
        const head = activation.at(-1);
        assert.equal(head.transactionId, crash.transactionId);
        assert.equal(head.intent.operationId, crash.operationId);
        assert.equal(expectedActiveWorldId, crash.targetWorldId);
        assert.equal(response.json().data.revision, crash.headRevision);
        assert.equal(sha(JSON.stringify(head)), crash.transactionDigest);
        result.recoveredCrashOperationId = crash.operationId;
        result.crashedNodePid = crash.nodePid;
        result.rawCrashReceiptPreserved = true;
      }
      if (returning || crashMode) {
        assert.equal(activation.length, crashMode ? 2 : 1); assert.equal(activation[0].schemaVersion, 15);
        const departure = activation.at(-1);
        const target = crashMode ? activation[0].intent.worldActivation.worldId : previous.candidateWorldId;
        if (crashMode) {
          assert.equal(expectedActiveWorldId, previous.candidateWorldId);
          await assert.rejects(lstat(crashMarker), { code: 'ENOENT' });
        }
        assert.notEqual(target, expectedActiveWorldId);
        const route = `/api/v1/servers/${serverId}/world-library`;
        const headers = { host: '127.0.0.1:8080', origin: 'http://127.0.0.1:3000', 'x-manager-intent': 'local-ui' };
        const planResponse = await app.inject({ method: 'POST', url: `${route}/activation-plan`, headers, payload: { worldId: target } });
        assert.equal(planResponse.statusCode, 200, 'RETURN_PLAN_REJECTED');
        const plan = planResponse.json().data;
        assert.equal(plan.executionAvailable, true); assert.equal(plan.currentWorldId, expectedActiveWorldId);
        assert.equal(plan.targetContentRevision, departure.intent.worldActivation.currentContentChecksum);
        const approval = Object.fromEntries(['worldId', 'libraryRevision', 'currentWorldId', 'currentWorldRevision', 'targetWorldRevision',
          'currentContentRevision', 'targetContentRevision', 'propertiesRevision'].map(key => [key, plan[key]]));
        const key = randomUUID();
        if (crashMode) {
          const complete = WorldLibraryStore.prototype.completeActivation;
          WorldLibraryStore.prototype.completeActivation = async function (binding, revision, records) {
            assert.equal(binding.serverId, serverId); assert.equal(binding.rootPath, server);
            const head = records.find(item => item.intent.worldActivation?.sequence === 3 && item.intent.serverId === serverId);
            assert.equal(head?.state, 'committed'); assert.equal(head.schemaVersion, 11);
            assert.equal(head.intent.worldActivation.predecessorTransactionId, departure.transactionId);
            assert.equal(head.intent.worldActivation.worldId, target);
            const rawReceipt = await store.read(head.intent.operationId);
            const { operation, idempotencyKey } = rawReceipt;
            assert.equal(idempotencyKey, key); assert.equal(operation.state, 'running'); assert.equal(operation.result, null);
            const headRevision = await complete.call(this, binding, revision, records);
            const receiptPath = path.join(manager, 'operations', `${operation.id}.json`);
            const objectIdentity = await generationReferenceObjectWitness(receiptPath);
            const receiptFile = await readPrivatePropertiesFile(receiptPath, 64 * 1024);
            const receipt = { id: operation.id, checksum: receiptFile.checksum, objectIdentity };
            try { assert.equal(await generationReferenceObjectWitness(receiptPath), objectIdentity); }
            finally { receiptFile.bytes.fill(0); }
            assert.deepEqual(await store.read(operation.id), rawReceipt);
            assert.equal(launches, 0);
            assert.equal(restoreFilesChecksum(await inventoryRestoreTree(originalWorld)), originalBefore);
            assert.equal(restoreFilesChecksum(await inventoryRestoreTree(world)), before);
            const evidence = { runId, nodePid: process.pid, candidateManifestSha256: result.candidateManifestSha256,
              boundary: 'committed-head-before-terminal-receipt', headRevision, operationId: operation.id,
              transactionId: head.transactionId, transactionDigest: sha(JSON.stringify(head)), targetWorldId: target,
              receipt, preexistingReceipts: result.rawReceiptFilesBefore, slot: await slotWitness(), minecraftLaunches: launches,
              worlds: { original: originalBefore, generated: before } };
            const marker = await open(crashMarker, 'wx');
            try { await marker.writeFile(JSON.stringify(evidence) + '\n'); await marker.sync(); }
            finally { await marker.close(); }
            process.exit(86);
          };
        }
        const action = await app.inject({ method: 'POST', url: `${route}/activate`, headers: { ...headers, 'idempotency-key': key },
          payload: { ...approval, confirmWorldName: plan.levelName } });
        assert.equal(action.statusCode, 202, 'RETURN_ACTIVATION_REJECTED');
        const id = action.json().data.operation.id;
        result.activationOperationId = id; lifecycleIds.push(id);
        const get = async () => {
          const view = await app.inject({ url: `/api/v1/operations/${id}`, headers });
          assert.equal(view.statusCode, 200); return view.json().data;
        };
        activationOwner = { get };
        const deadline = performance.now() + 120_000;
        let operation;
        while (performance.now() < deadline) {
          operation = await get();
          if (['succeeded', 'failed', 'interrupted'].includes(operation.state)) break;
          await delay(100);
        }
        assert.equal(operation?.state, 'succeeded', operation?.error?.code ?? 'RETURN_ACTIVATION_NOT_COMPLETED');
        assert(!crashMode, 'CRASH_BOUNDARY_NOT_REACHED');
        assert.equal(operation.result.resourceId, target);
        const updated = (await journal.scanExisting()).records.find(item => item.intent.operationId === id);
        assert.equal(updated?.state, 'committed'); assert.equal(updated.schemaVersion, 11);
        assert.equal(updated.intent.worldActivation.sequence, 2);
        assert.equal(updated.intent.worldActivation.predecessorTransactionId, departure.transactionId);
        assert.equal(updated.intent.worldActivation.worldId, target);
        await (await verifyActivationProtection(updated, server, manager, backups)).recheck();
        result.returnGenerationActivation = 'PASS_LOCAL_API';
        result.activationTransactionId = updated.transactionId; result.selectedWorldId = target;
      }
    }
    result.finalVerificationStage = 'startup-availability';
    assert.equal(response.json().data.activeWorldId, expectedActiveWorldId, 'ACTIVE_WORLD_PROJECTION_MISMATCH');
    assert.equal(response.json().data.activationAvailable, true, 'ACTIVATION_REMAINS_GATED');
    result.startupAutomaticRelease = successorRecovery ? 'PASS_ADMITTED_SUCCESSOR' : 'PASS_ADMITTED_CURRENT';
    if (returning) expectedActiveWorldId = previous.candidateWorldId;
    if (mixedPrepare || mixedSwitch) {
      const route = `/api/v1/servers/${serverId}/world-library`;
      const headers = { host: '127.0.0.1:8080', origin: 'http://127.0.0.1:3000', 'x-manager-intent': 'local-ui' };
      const post = async (url, payload) => app.inject({ method: 'POST', url, payload, headers: { ...headers, 'idempotency-key': randomUUID() } });
      const get = async url => app.inject({ url, headers });
      const wait = async accepted => {
        assert.equal(accepted.statusCode, 202, accepted.json().error?.code ?? 'MIXED_OPERATION_REJECTED');
        const { id } = accepted.json().data.operation;
        lifecycleIds.push(id);
        activationOwner = { get: async () => {
          const view = await get(`/api/v1/operations/${id}`);
          assert.equal(view.statusCode, 200);
          return view.json().data;
        } };
        const deadline = performance.now() + 120_000;
        while (performance.now() < deadline) {
          const operation = await activationOwner.get();
          if (['succeeded', 'failed', 'interrupted'].includes(operation.state)) {
            assert.equal(operation.state, 'succeeded', operation.error?.code ?? 'MIXED_OPERATION_FAILED');
            return operation;
          }
          await delay(100);
        }
        throw new Error('MIXED_OPERATION_DEADLINE');
      };
      const fields = (data, keys) => Object.fromEntries(keys.map(key => [key, data[key]]));
      if (mixedPrepare) {
        const admission = await store.readWorldGenerationAdmission(stopId);
        const scan = await journal.scanExisting();
        assert(!scan.issues.some(issue => !issue.serverId || issue.serverId === serverId));
        const scoped = scan.records.filter(record => record.intent.serverId === serverId);
        assert(!scoped.some(record => record.intent.worldReplacement || record.intent.worldActivation || record.intent.worldLibraryImport));
        const parent = scoped.find(record => record.intent.operationId === admission.preparationOperationId);
        assert.equal(parent?.schemaVersion, 14);
        const guardId = parent.intent.worldChange?.generation?.guardBackupId;
        assert.match(guardId ?? '', /^[a-f0-9-]{36}$/u);
        const guard = (await backups.exportSource(serverId, guardId)).manifest;
        assert.equal(guard.pinned, true); assert.deepEqual(guard.includedRoots, ['world']);
        const backup = `/api/v1/servers/${serverId}/backups/${guardId}`;
        assert(guard.sizeBytes < 128 * 1024 * 1024);
        await wait(await post(`${backup}/exports`, {}));
        const archive = await get(`${backup}/download`);
        assert.equal(archive.statusCode, 200);
        assert(archive.rawPayload.length > 0 && archive.rawPayload.length <= 128 * 1024 * 1024);
        assert.equal(sha(archive.rawPayload), archive.headers['x-archive-sha256']);
        const upload = await app.inject({ method: 'POST', url: `/api/v1/servers/${serverId}/worlds/import-uploads`,
          headers: { ...headers, 'content-type': 'application/zip', 'x-upload-filename': 'pinned-original.zip' }, payload: archive.rawPayload });
        assert.equal(upload.statusCode, 201, upload.json().error?.code ?? 'MIXED_UPLOAD_REJECTED');
        const preview = await post(`${route}/replacement-plan`, { uploadId: upload.json().data.id });
        assert.equal(preview.statusCode, 200);
        const plan = preview.json().data;
        assert.equal(plan.currentWorldId, previous.candidateWorldId);
        const replaced = await wait(await post(`${route}/replace`, { ...fields(plan, ['uploadId', 'uploadRevision', 'libraryRevision',
          'currentWorldId', 'currentWorldRevision', 'currentContentRevision', 'propertiesRevision']), confirmWorldName: plan.currentWorldName }));
        const replacementId = replaced.result.resourceId;
        assert(replacementId && replacementId !== previous.candidateWorldId);
        expectedActiveWorldId = replacementId;
        const final = await journal.scanExisting();
        assert(!final.issues.some(issue => !issue.serverId || issue.serverId === serverId));
        const replacement = final.records.find(record => record.intent.operationId === replaced.id);
        assert.equal(replacement.schemaVersion, 13);
        const preserved = replacement.intent.worldReplacement;
        assert.equal(restoreFilesChecksum(await inventoryRestoreTree(path.join(server, preserved.workspaceName, 'previous-world'))), before);
        result.mixedPrepared = true;
        result.replacementWorldId = replacementId;
      } else {
        const replacementId = expectedActiveWorldId;
        const original = response.json().data.items.find(item => item.levelName === 'world' && item.state === 'present');
        assert(original && original.worldId !== replacementId);
        async function activate(worldId) {
          const preview = await post(`${route}/activation-plan`, { worldId });
          assert.equal(preview.statusCode, 200);
          const plan = preview.json().data;
          assert.equal(plan.executionAvailable, true);
          const operation = await wait(await post(`${route}/activate`, { ...fields(plan, ['worldId', 'libraryRevision', 'currentWorldId',
            'currentWorldRevision', 'targetWorldRevision', 'currentContentRevision', 'targetContentRevision', 'propertiesRevision']),
            confirmWorldName: plan.levelName }));
          assert.equal(operation.result.resourceId, worldId);
        }
        await activate(original.worldId);
        const retired = await post(`${route}/activation-plan`, { worldId: previous.candidateWorldId });
        assert.equal(retired.statusCode, 409);
        await activate(replacementId);
        expectedActiveWorldId = replacementId;
        const final = await journal.scanExisting();
        assert(!final.issues.some(issue => !issue.serverId || issue.serverId === serverId));
        const transitions = final.records.filter(record => record.intent.serverId === serverId && (record.intent.worldActivation || record.intent.worldReplacement));
        assert.deepEqual(transitions.sort((a, b) => worldTransitionEvent(a).sequence - worldTransitionEvent(b).sequence).map(record => record.schemaVersion), [13, 15, 11]);
        assert.deepEqual(transitions[0], mixedHistory[0]);
        assert.equal(transitions[2].intent.worldActivation.sourceGuard?.transactionId, transitions[1].transactionId);
        const selected = worldTransitionEvent(transitions[2]).next;
        const activeSlot = await readPrivatePropertiesFile(slotPath, 16 * 1024);
        try {
          const expected = { schemaVersion: 1, serverId, state: 'active', levelName: selected.levelName,
            worldId: worldIdentity(serverId, selected.levelName) };
          assert.deepEqual(JSON.parse(activeSlot.bytes.toString('utf8')), expected);
          result.finalActiveSlotSha256 = activeSlot.checksum;
        } finally { activeSlot.bytes.fill(0); }
        mixedHistory = transitions;
        result.mixedSwitched = true;
      }
    }
    if (lifecycle) {
      const levelBefore = sha(await readFile(path.join(world, 'level.dat')));
      result.levelDataBeforeSha256 = levelBefore; result.normalOperations = [];
      const request = async (url, body) => {
        const response = await app.inject({ method: body === undefined ? 'GET' : 'POST', url,
          headers: { host: '127.0.0.1:8080', origin: 'http://127.0.0.1:3000', 'x-manager-intent': 'local-ui',
            'idempotency-key': randomUUID() }, ...(body === undefined ? {} : { payload: body }) });
        assert(response.statusCode < 300, `HTTP_${response.statusCode}`); return response.json().data;
      };
      const action = async kind => {
        const { operation } = await request(`/api/v1/servers/${serverId}/actions/${kind}`, {});
        lifecycleIds.push(operation.id);
        result.normalOperations.push({ id: operation.id, kind });
        const deadline = performance.now() + 120_000;
        while (performance.now() < deadline) {
          const current = await request(`/api/v1/operations/${operation.id}`);
          if (['succeeded', 'failed', 'interrupted'].includes(current.state)) {
            assert.equal(current.state, 'succeeded', current.error?.code ?? 'LIFECYCLE_FAILED'); return;
          }
          await delay(200);
        }
        throw new Error('BOUNDED_OPERATION_DEADLINE');
      };
      await action('start'); assert(owned && !owned.closed && owned.pid > 0);
      assert(/Done \(\d+(?:\.\d+)?s\)!/u.test(owned.output));
      assert(owned.output.includes(`Preparing level "${snapshot.levelName}"`));
      await action('stop');
      const deadline = performance.now() + 10_000;
      while (!owned.closed && performance.now() < deadline) await delay(50);
      assert(owned.closed && owned.code === 0 && owned.signal === null && !owned.overflow, 'NORMAL_CLOSE_REQUIRED');
      assert(/Saving (?:chunks|worlds)|All dimensions are saved/u.test(owned.output));
      assert(!/Failed to save|Could not save|Couldn't save|Encountered an unexpected exception|A crash report has been saved/iu.test(owned.output));
      result.levelDataAfterSha256 = sha(await readFile(path.join(world, 'level.dat')));
      assert.notEqual(result.levelDataAfterSha256, levelBefore, 'ACTUAL_SAVE_CHANGE_REQUIRED');
      result.normalManagedLifecycle = 'PASS'; result.actualLevelDataChanged = true;
      result.ownedChild = { pid: owned.pid, code: owned.code, signal: owned.signal, closed: owned.closed };
    }
  } else {
    assert.equal(operations.get(stopId).state, 'interrupted');
    result.startupAutomaticRelease = 'OPT_IN_DISABLED_GATE_RETAINED';
  }
  result.finalVerificationStage = 'catalog';
  // App-owned mutations advance its library instance. A reader which pinned
  // the old revision is expected to refuse that revision change.
  let catalog;
  if (app) {
    const response = await app.inject({ url: `/api/v1/servers/${serverId}/world-library`, headers: { host: '127.0.0.1:8080' } });
    assert.equal(response.statusCode, 200, 'FINAL_CATALOG_API_UNAVAILABLE');
    catalog = response.json().data;
  } else catalog = await library.list({ serverId, rootPath: server }, states.snapshot(serverId));
  assert.equal(catalog.state, 'ready'); assert.equal(catalog.activeWorldId, expectedActiveWorldId);
  result.finalVerificationStage = 'operation-record-set';
  assert.deepEqual((await store.list()).filter(record => !lifecycleIds.includes(record.operation.id)), raw);
  result.finalVerificationStage = 'operation-file-witnesses';
  result.rawReceiptFilesAfter = await receiptFiles();
  assert.deepEqual(result.rawReceiptFilesAfter, result.rawReceiptFilesBefore);
  if (slotBefore) {
    result.finalVerificationStage = 'active-slot';
    assert.deepEqual(await slotWitness(), slotBefore);
    result.activeSlotUnchanged = true;
  }
  result.finalVerificationStage = 'world-and-registration';
  if (!lifecycle && !mixedPrepare) assert.equal(restoreFilesChecksum(await inventoryRestoreTree(world)), before);
  if (mixedHistory) {
    const scan = await journal.scanExisting();
    assert(!scan.issues.some(issue => !issue.serverId || issue.serverId === serverId));
    const transitions = scan.records.filter(item => item.intent.serverId === serverId && (item.intent.worldReplacement || item.intent.worldActivation));
    assert.deepEqual(transitions.sort((a, b) => worldTransitionEvent(a).sequence - worldTransitionEvent(b).sequence), mixedHistory);
  }
  assert.equal(sha(await readFile(path.join(manager, 'config.json'))), sha(configBytes));
  assert.equal(restoreFilesChecksum(await inventoryRestoreTree(originalWorld)), originalBefore);
  if (inactiveGenerated) {
    assert.equal(restoreFilesChecksum(await inventoryRestoreTree(inactiveGenerated.directory)), inactiveGenerated.checksum);
    result.generatedWorldUnchanged = true;
  }
  result.originalWorldUnchanged = true;
  result.catalog = 'PASS'; result.rawReceiptsUnchanged = true; result.worldUnchanged = !lifecycle && !mixedPrepare; result.result = 'PASS';
  result.finalVerificationStage = 'complete';
} catch (error) {
  result.error = { name: error.name, code: error.code ?? 'ACCEPTANCE_ASSERTION_FAILED' }; process.exitCode = 1;
} finally {
  closing = true;
  let safeToDispose = true;
  if (activationOwner) {
    const deadline = performance.now() + 10_000;
    const get = activationOwner.get ?? (() => activationOwner.operations.get(activationOwner.id));
    let operation;
    try {
      do {
        operation = await get();
        if (['succeeded', 'failed', 'interrupted'].includes(operation?.state)) break;
        await delay(50);
      } while (performance.now() < deadline);
    } catch { /* Retain observers when the operation state cannot be observed. */ }
    const terminal = ['succeeded', 'failed', 'interrupted'].includes(operation?.state);
    result.activationCleanup = { terminal, state: operation?.state ?? 'UNKNOWN' };
    if (!terminal) { safeToDispose = false; result.result = 'BLOCKED'; result.cleanup = 'CLEANUP_BLOCKED'; process.exitCode = 1; }
  }
  if (owned && !owned.closed) {
    try {
      const runtime = adapters[0].getRuntime(), observation = runtime.getOwnedLaunchObservation?.();
      assert(observation?.processId === owned.pid && observation.serverId === serverId);
      await runtime.stopOwnedForRecovery({ operationId: observation.ownerOperationId, signal: new AbortController().signal,
        onStep: async () => undefined }, observation.ownerOperationId);
      const deadline = performance.now() + 10_000;
      while (!owned.closed && performance.now() < deadline) await delay(50);
      assert(owned.closed);
    } catch { result.result = 'BLOCKED'; result.cleanup = 'CLEANUP_BLOCKED'; process.exitCode = 1; }
  }
  if (owned && !owned.closed) safeToDispose = false;
  try {
    if (safeToDispose) { await generation?.close(); if (app) await app.close(); else await Promise.all(adapters.map(adapter => adapter.closeObserver())); }
    else result.observersRetainedForOwnedWriter = true;
  }
  catch { result.result = 'BLOCKED'; result.cleanup = 'CLEANUP_BLOCKED'; process.exitCode = 1; }
  result.minecraftLaunches = launches;
  if (launches && !lifecycle || owned && !owned.closed) { result.result = 'BLOCKED'; process.exitCode = 1; }
  if (owned) {
    result.logEvidence = {};
    for (const channel of ['stdout', 'stderr']) {
      const name = `settlement-${mode}-${process.pid}.${channel}.log`, text = redact(owned[channel]);
      await writeFile(path.join(root, name), text, { flag: 'wx' });
      result.logEvidence[channel] = { file: name, sha256: sha(text) };
    }
  }
  await writeFile(path.join(root, `settlement-${mode}-${process.pid}.json`), JSON.stringify(result, null, 2), { flag: 'wx' });
  console.log(`${result.result}; independent settlement ${mode}; Minecraft launches=${launches}`);
}
