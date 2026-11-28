import assert from "node:assert/strict";
import { randomBytes, randomUUID } from "node:crypto";
import { mkdir, mkdtemp, readdir, stat, unlink, writeFile } from "node:fs/promises";
import path from "node:path";
import { setTimeout as delay } from "node:timers/promises";
import { AdapterRegistry } from "../../apps/api/src/adapters/registry.ts";
import { ActiveWorldStateStore } from "../../apps/api/src/services/active-world-state-store.ts";
import { BackupScheduleService } from "../../apps/api/src/services/backup-schedule-service.ts";
import { BackupService } from "../../apps/api/src/services/backup-service.ts";
import { DomainError } from "../../apps/api/src/services/domain-errors.ts";
import { OperationService } from "../../apps/api/src/services/operation-service.ts";
import { JsonOperationStore } from "../../apps/api/src/services/operation-store.ts";
import { TransactionJournalStore } from "../../apps/api/src/services/transaction-journal.ts";
import { ResticAdapter } from "../../apps/api/src/services/restic-adapter.ts";
import { ResticBackupProvider } from "../../apps/api/src/services/restic-backup-provider.ts";
import { ResticWorldService } from "../../apps/api/src/services/restic-world-service.ts";
import { WorldLibraryStore } from "../../apps/api/src/services/world-library-store.ts";
import { WorldImportUploadService } from "../../apps/api/src/services/world-import-upload-service.ts";
import { testWorldLevel } from "../../apps/api/test/fixtures/world-library-content.ts";

assert.equal(process.argv[2], "--execute");
const daily = process.argv[4] === "--daily";
const reviewUncertain = process.argv[4] === "--review-uncertain";
assert.equal(process.argv.length, daily || reviewUncertain ? 5 : 4);
const root = await mkdtemp(path.resolve("test-results/restic-scheduled-"));
const manager = path.join(root, "manager"), repository = path.join(root, "repo"), server = path.join(root, "server");
await Promise.all([mkdir(manager), mkdir(repository), mkdir(path.join(server, "world"), { recursive: true })]);
await writeFile(path.join(server, "server.properties"), "level-name=world\n");
await writeFile(path.join(server, "world", "level.dat"), testWorldLevel("scheduled", true, 5023));
const temporaryPayload = path.join(server, "world", "first-snapshot-payload.bin");
await writeFile(temporaryPayload, randomBytes(256 * 1024));
let now = new Date("2026-11-24T00:00:00.000Z");
const clock = { now: () => now };
const adapter = { serverId: "restic-scheduled", mode: "local", plan: { rootPath: server, serverInfo: { type: "vanilla", minecraftVersion: "26.3" } },
  getStatus: async () => ({ state: "stopped", ownership: "none", recoveryRequired: false }),
  start: () => assert.fail("Java must never be started by a restic schedule"),
  stop: () => assert.fail("Java must never be stopped by a restic schedule") };
const registry = new AdapterRegistry([adapter]), states = new ActiveWorldStateStore(manager, [adapter]);
const journal = new TransactionJournalStore(manager), store = new JsonOperationStore(manager);
const operations = new OperationService(store, clock, journal);
await operations.initialize();
assert.equal((await states.initialize()).size, 0);
const library = new WorldLibraryStore(manager, clock), worldBinding = { serverId: adapter.serverId, rootPath: server };
await library.migrateLegacy(worldBinding, states.snapshot(adapter.serverId));
const worldId = (await library.list(worldBinding, states.snapshot(adapter.serverId))).activeWorldId;
assert(worldId);
const engine = await ResticAdapter.prepare(path.resolve(process.argv[3]), manager);
const password = randomBytes(32).toString("hex");
const provider = await ResticBackupProvider.connect(engine, { directory: repository, storageRoot: root, protectedRoots: [server, manager] },
  password, { initialize: true, managerRoot: manager });
const worldService = new ResticWorldService(registry, operations, states, library, provider);
const uploads = new WorldImportUploadService(registry, operations, manager, undefined, journal, clock);
const scheduler = new BackupScheduleService(registry, operations, new BackupService(registry, operations, journal, manager, clock),
  manager, clock, () => true, (serverId, target, key, check) => {
    assert.equal(target.repositoryId, provider.binding.repositoryId);
    assert.equal(target.directoryIdentity, provider.binding.directoryIdentity);
    return worldService.create(serverId, target.worldId, key, undefined, check);
  }, async (serverId, target, operationId, keep) => {
    const removed = await worldService.retainAutomatic(serverId, target.worldId, operationId, keep, uploads);
    if (reviewUncertain && removed > 0) throw new DomainError(409, "BACKUP_RETENTION_UNKNOWN", "Simulated lost retention result");
    return removed;
  }, async target => {
    assert.equal(target.repositoryId, provider.binding.repositoryId);
    assert.equal(target.directoryIdentity, provider.binding.directoryIdentity);
    await provider.check();
  });
const evidence = path.join(root, "result.json");
let releaseBusy, busy;
try {
  const { settings, revision } = await scheduler.get(adapter.serverId);
  assert.equal(settings.enabled, false);
  const restic = { worldId, repositoryId: provider.binding.repositoryId, directoryIdentity: provider.binding.directoryIdentity };
  await scheduler.update(adapter.serverId, { revision, settings: { ...settings, enabled: true,
    ...(daily ? { localTime: "08:15" } : { intervalMinutes: 15 }), restic, resticRetainCount: 1 } });
  let entered;
  const held = new Promise(resolve => { releaseBusy = resolve; });
  const occupied = new Promise(resolve => { entered = resolve; });
  busy = operations.runExclusive(adapter.serverId, async () => { entered(); await held; });
  await occupied;
  now = new Date("2026-11-24T00:15:00.000Z");
  scheduler.start();
  const deadline = performance.now() + 30_000;
  let run, sawWaiting = false;
  while (performance.now() < deadline) {
    run = (await scheduler.get(adapter.serverId)).runs[0];
    if (!sawWaiting && run?.operationId) {
      assert.equal(operations.get(run.operationId)?.step, "waiting");
      sawWaiting = true; releaseBusy(); await busy;
    }
    if (run?.operationId && operations.get(run.operationId)?.state === "succeeded") break;
    await delay(250);
  }
  assert(sawWaiting);
  assert.equal(operations.get(run?.operationId)?.state, "succeeded");
  await scheduler.tick();
  assert.equal((await scheduler.get(adapter.serverId)).runs.length, 1);
  const finished = (await scheduler.get(adapter.serverId)).runs[0];
  assert.equal(finished.state, "succeeded");
  assert(finished.resticMetrics.durationMs > 0);
  assert(finished.resticMetrics.processedBytes > 0);
  const worldSnapshots = await worldService.list(adapter.serverId, worldId);
  assert.equal(worldSnapshots.length, 1);
  assert.equal(worldSnapshots[0].origin, "automatic");
  assert.equal(worldSnapshots[0].snapshotId, operations.get(run.operationId).result.resourceId);
  const automatic = JSON.parse(await engine.run(repository, password, "snapshots", ["--json", "--tag", "lt-automatic"]));
  assert.deepEqual(automatic.map(snapshot => snapshot.id), [worldSnapshots[0].snapshotId]);
  await unlink(temporaryPayload);
  const world = { serverId: adapter.serverId, worldId, directory: path.join(server, "world") };
  const manual = await provider.backup(world, randomUUID());
  const unverified = await provider.backup(world, randomUUID(), undefined, "automatic");
  now = new Date(daily ? "2026-11-27T00:15:00.000Z" : "2026-11-24T01:00:00.000Z");
  await scheduler.tick();
  const secondDeadline = performance.now() + 30_000;
  while (performance.now() < secondDeadline) {
    const latest = (await scheduler.get(adapter.serverId)).runs[0];
    if (latest?.operationId && operations.get(latest.operationId)?.state === "succeeded") break;
    await delay(250);
  }
  await scheduler.tick();
  const [retained, missed] = (await scheduler.get(adapter.serverId)).runs;
  assert.equal(missed.code, "BACKUP_SCHEDULE_MISSED");
  assert.equal(missed.missedSlots, 2);
  assert.equal(missed.localTime, daily ? "08:15" : "08:45");
  if (daily) assert.equal(missed.localDate, "2026-11-26");
  assert.equal(missed.operationId, null);
  assert.equal(retained.state, "succeeded");
  if (reviewUncertain) {
    assert.deepEqual(retained.resticRetention, { state: "unknown", removed: 0, code: "BACKUP_RETENTION_UNKNOWN" });
    const uncertain = await scheduler.get(adapter.serverId);
    assert.equal(uncertain.resticRetentionReviewRequired, true);
    const before = await worldService.list(adapter.serverId, worldId);
    const reviewed = await scheduler.reviewRetention(adapter.serverId, { revision: uncertain.revision, confirm: true }, () => {});
    assert.equal(reviewed.resticRetentionReviewRequired, undefined);
    assert.deepEqual(reviewed.runs, uncertain.runs);
    assert.deepEqual(await worldService.list(adapter.serverId, worldId), before);
  } else assert.deepEqual(retained.resticRetention, { state: "completed", removed: 1, code: null });
  const snapshots = await worldService.list(adapter.serverId, worldId);
  assert.equal(snapshots.find(item => item.snapshotId === unverified.snapshotId)?.origin, "unknown");
  assert.equal(snapshots.find(item => item.snapshotId === manual.snapshotId)?.origin, "unknown");
  const final = snapshots.map(item => item.snapshotId);
  assert(!final.includes(worldSnapshots[0].snapshotId));
  assert(final.includes(manual.snapshotId));
  assert(final.includes(unverified.snapshotId));
  assert(final.includes(operations.get(retained.operationId).result.resourceId));
  assert.equal(final.length, 3);
  await provider.check();
  async function dataBytes() {
    const data = path.join(repository, "data");
    const entries = await readdir(data, { recursive: true, withFileTypes: true });
    const sizes = await Promise.all(entries.filter(entry => entry.isFile())
      .map(entry => stat(path.join(entry.parentPath, entry.name)).then(item => item.size)));
    return sizes.reduce((total, size) => total + size, 0);
  }
  const beforePrune = await dataBytes();
  assert.equal(await provider.startMaintenance("prune", () => {}), "pruning");
  await provider.waitForMaintenance();
  assert.deepEqual(await provider.maintenanceStatus(), { state: "completed" });
  const afterPrune = await dataBytes();
  assert(afterPrune < beforePrune, "expected the unique payload formerly referenced by the forgotten snapshot to be reclaimed");
  assert.deepEqual((await worldService.list(adapter.serverId, worldId)).map(item => item.snapshotId).sort(), final.sort());
  assert.equal(await provider.startMaintenance("verify", () => {}), "checking");
  await provider.waitForMaintenance();
  assert.deepEqual(await provider.maintenanceStatus(), { state: "verified" });
  await writeFile(evidence, JSON.stringify({ result: "PASS", realTimer: true, schedule: daily ? "daily" : "interval",
    operations: 2, firstQueuedBehindInstanceLease: sawWaiting, missedSlots: missed.missedSlots, javaStarts: 0,
    uncertainCleanupReviewedWithoutAdditionalDeletion: reviewUncertain,
    resticRetention: retained.resticRetention, manualPreserved: true, unverifiedPreserved: true,
    metrics: finished.resticMetrics, prune: "completed", reclaimedDataBytes: beforePrune - afterPrune,
    fullRepositoryVerification: "verified" }), { flag: "wx" });
  console.log(path.relative(process.cwd(), evidence));
} finally {
  releaseBusy?.();
  await busy;
  await scheduler.close();
  provider.clearCredential();
  await engine.close();
}
