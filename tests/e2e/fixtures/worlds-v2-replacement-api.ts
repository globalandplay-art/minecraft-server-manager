// Actual Fastify/files/journals with synthetic NBT and forbidden Java execution.
import { randomUUID } from 'node:crypto';
import { mkdir, mkdtemp, open, readFile, readdir, writeFile } from 'node:fs/promises';
import path from 'node:path';
import { Readable } from 'node:stream';
import { setTimeout as delay } from 'node:timers/promises';
import { buildApp } from '../../../apps/api/src/app.js';
import { createMockAdapters } from '../../../apps/api/src/fixtures/servers.js';
import type { LocalMinecraftServerAdapter } from '../../../apps/api/src/adapters/contract.js';
import { AdapterRegistry } from '../../../apps/api/src/adapters/registry.js';
import { systemClock } from '../../../apps/api/src/clock.js';
import { ActiveWorldStateStore } from '../../../apps/api/src/services/active-world-state-store.js';
import { BackupService } from '../../../apps/api/src/services/backup-service.js';
import { WorldLibraryStore } from '../../../apps/api/src/services/world-library-store.js';
import { OperationService } from '../../../apps/api/src/services/operation-service.js';
import { JsonOperationStore } from '../../../apps/api/src/services/operation-store.js';
import { TransactionJournalStore } from '../../../apps/api/src/services/transaction-journal.js';
import { WorldImportUploadService } from '../../../apps/api/src/services/world-import-upload-service.js';
import { WorldLibraryImportService } from '../../../apps/api/src/services/world-library-import-service.js';
import { WorldReplacementRecovery } from '../../../apps/api/src/services/world-replacement-recovery.js';
import { WorldReplacementService } from '../../../apps/api/src/services/world-replacement-service.js';
import { testWorldLevel, testWorldZip } from '../../../apps/api/test/fixtures/world-library-content.js';

await mkdir('test-results', { recursive: true });
const fixtureRoot = process.env.LT_TEST_REPLACEMENT_FIXTURE_ROOT ?? 'test-results';
const root = await mkdtemp(path.resolve(fixtureRoot, 'worlds-v2-replacement-browser-')), managerRoot = path.join(root, 'manager');
await mkdir(managerRoot); await writeFile(path.join(root, 'owner.json'), JSON.stringify({ kind: 'lt-synthetic-replacement-browser', nonce: randomUUID(), javaAllowed: false }));
const interruptedExport = process.env.LT_TEST_RESTIC_INTERRUPTED_EXPORT === '1';
if (interruptedExport) {
  const abandoned = path.join(managerRoot, 'restic-export-workspace');
  await mkdir(abandoned);
  await writeFile(path.join(abandoned, 'fixture-evidence'), 'preserve interrupted export');
}
const adapters: LocalMinecraftServerAdapter[] = []; let javaAttempts = 0;
const fixtureMode = process.env.LT_TEST_REPLACEMENT_ROLLBACK;
const rediscover = fixtureMode === 'rediscover';
const beforeDisplace = fixtureMode === 'before-displace';
const legacyStage = fixtureMode === 'legacy-stage' || fixtureMode === 'legacy-stage-lost';
for (const width of rediscover ? ['rediscover'] : beforeDisplace ? ['before-displace'] : legacyStage ? ['legacy-stage'] :
  fixtureMode === '1' ? ['rollback', 'rollback-768', 'rollback-1440'] : [360, 768, 1440]) {
  const serverRoot = path.join(root, `server-${width}`); await mkdir(path.join(serverRoot, 'world'), { recursive: true });
  await writeFile(path.join(serverRoot, 'world', 'level.dat'), testWorldLevel(`original-${width}`, true, 5023));
  if (width === 'legacy-stage' && process.env.LT_TEST_LARGE_WORLD === '1') {
    const region = path.join(serverRoot, 'world', 'region');
    await mkdir(region);
    for (let index = 0; index < 5; index++) {
      const file = await open(path.join(region, `r.${index}.0.mca`), 'wx');
      try { await file.truncate(103 * 1024 ** 2); } finally { await file.close(); }
    }
  }
  await writeFile(path.join(serverRoot, 'server.properties'), '# retained\nlevel-name=world\nmax-players=20\n');
  const mock = createMockAdapters(systemClock)[0]!;
  const serverInfo = { ...await mock.getServerInfo(), id: `replace-${width}`, name: `Synthetic replacement ${width}`, type: 'vanilla' as const, minecraftVersion: '26.3' };
  const status = () => ({ state: 'stopped', ownership: 'none', source: 'process', observedAt: new Date().toISOString(), activeOperationId: null, recoveryRequired: false });
  adapters.push({ mode: 'local', serverId: serverInfo.id, plan: { rootPath: serverRoot, serverInfo, eulaAccepted: false },
    getServerInfo: async () => serverInfo, getStatus: async () => status(), getCapabilities: async () => ({ ...await mock.getCapabilities(), worlds: true }),
    getCommandTransport: async () => 'unavailable', getMetrics: () => mock.getMetrics(), getActivity: () => mock.getActivity(), getAlerts: () => mock.getAlerts(),
    subscribe: () => () => {}, closeObserver: async () => {},
    start: async () => { javaAttempts++; throw new Error('Java forbidden in synthetic fixture'); }, stop: async () => { javaAttempts++; throw new Error('Java forbidden in synthetic fixture'); },
    streamSnapshot: async () => ({ streamId: `synthetic-${width}`, latestSequence: 0, status: status(), logs: [] })
  } as unknown as LocalMinecraftServerAdapter);
}
const registry = new AdapterRegistry(adapters), journal = new TransactionJournalStore(managerRoot), store = new JsonOperationStore(managerRoot);
const append = journal.appendCheckpoint.bind(journal);
journal.appendCheckpoint = async (...args) => {
  const record = await append(...args);
  if (beforeDisplace && args[2].name === 'replacement-displace-intent') throw new Error('Synthetic interruption before first move');
  if (args[0].startsWith('replace-rollback') && args[2].name === 'replacement-old-world-preserved') throw new Error('Synthetic pre-install interruption');
  return record;
};
const operations = new OperationService(store, systemClock, journal); await operations.initialize();
const states = new ActiveWorldStateStore(managerRoot, adapters); await states.initialize();
const library = new WorldLibraryStore(managerRoot, systemClock), uploads = new WorldImportUploadService(registry, operations, managerRoot, undefined, journal, systemClock);
for (const adapter of adapters) {
  await library.migrateLegacy({ serverId: adapter.serverId, rootPath: adapter.plan.rootPath }, states.snapshot(adapter.serverId)!);
  if (beforeDisplace || fixtureMode === 'legacy-stage-lost') {
    // These cases exercise an existing stage, independently of ZIP upload.
    await uploads.stageRestoredWorld(adapter.serverId, async () => async target => {
      await mkdir(target);
      await writeFile(path.join(target, 'level.dat'), testWorldLevel('existing-stage', true, 5023));
    }, { engine: 'restic', worldId: `worldv2-${randomUUID()}`, snapshotId: 'a'.repeat(64) });
    continue;
  }
  if (fixtureMode !== 'legacy-stage' && !process.env.LT_TEST_RESTIC_ARTIFACT) {
    const stage = (name: string) => uploads.upload(adapter.serverId, 'synthetic.zip', Readable.from([testWorldZip(testWorldLevel(name, true, 5023))]));
    const upload = await stage(`new-${adapter.serverId}`);
    if (rediscover) {
      const serverId = adapter.serverId;
      const imports = new WorldLibraryImportService(registry, operations, journal, library, uploads, states, systemClock);
      const backups = new BackupService(registry, operations, journal, managerRoot, systemClock);
      let moves = 0;
      const service = new WorldReplacementService(operations, journal, library, imports, uploads, backups, managerRoot, systemClock, async step => {
        if (step === 'replacement-old-world-preserved' && ++moves === 2) throw new Error('Synthetic pre-install interruption');
      });
      const admit = () => undefined, now = () => systemClock.now().toISOString();
      const recovery = new WorldReplacementRecovery(registry, operations, journal, library, uploads, backups, managerRoot, admit);
      const replace = async (id: string, expected: string) => {
        const { currentWorldName, uploadId, uploadRevision, libraryRevision, currentWorldId, currentWorldRevision,
          currentContentRevision, propertiesRevision } = await service.plan(serverId, { uploadId: id });
        const operation = await service.replace(serverId, { uploadId, uploadRevision, libraryRevision, currentWorldId,
          currentWorldRevision, currentContentRevision, propertiesRevision, confirmWorldName: currentWorldName }, randomUUID());
        for (let attempt = 0; attempt < 100; attempt++) {
          if (operations.get(operation.id)?.state === expected && !operations.getServerState(serverId).activeOperationId) return operation.id;
          await delay(100);
        }
        throw new Error('Synthetic predecessor fixture did not reach expected state');
      };
      try {
        const first = await replace(upload.id, 'succeeded');
        await recovery.verify(serverId, first, admit);
        const second = await replace((await stage('second')).id, 'interrupted');
        const approval = await recovery.inspect(serverId, second, admit);
        await recovery.rollbackDisplacedWorld(serverId, second, approval, admit, now);
      } finally { await recovery.close(); }
    }
  }
}
const app = buildApp({ mode: 'local', adapters, managerRoot, transactionJournal: journal, operationStore: store,
  activeWorldState: states, backupSchedulerTimers: false, worldReplacementExecution: true,
  ...(process.env.LT_TEST_RESTIC_ARTIFACT ? { resticExecutable: process.env.LT_TEST_RESTIC_ARTIFACT } : {}) });
await app.listen({ host: '127.0.0.1', port: 8080 });
console.log('Owned replacement browser API ready; synthetic worlds; Java forbidden.');
let closing = false;
function close() {
  if (closing) return; closing = true;
  void app.close().then(async () => {
    const names = await readdir(managerRoot);
    const resticLeftovers = names.filter(name => name.startsWith('restic-engine-') || name === 'restic-export-workspace');
    const quarantine = names.filter(name => name.startsWith('restic-export-quarantine-'));
    const exportEvidencePreserved = !interruptedExport || quarantine.length === 1 &&
      await readFile(path.join(managerRoot, quarantine[0]!, 'workspace', 'fixture-evidence'), 'utf8').catch(() => '') === 'preserve interrupted export';
    await writeFile(path.join(root, 'closed.json'), JSON.stringify({ managerClosed: true, javaAttempts, resticLeftovers,
      ...(interruptedExport ? { exportEvidencePreserved } : {}) }));
    console.log(`Manager shutdown evidence: ${path.relative(process.cwd(), path.join(root, 'closed.json'))}`);
    process.exit(javaAttempts || resticLeftovers.length || !exportEvidencePreserved ? 1 : 0);
  });
}
for (const signal of ['SIGINT', 'SIGTERM'] as const) process.on(signal, close);
process.on('message', message => { if (message && typeof message === 'object' && 'type' in message && message.type === 'close') close(); });
process.send?.({ type: 'ready' });
