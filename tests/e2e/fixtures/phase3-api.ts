// Synthetic local filesystem only. No Minecraft process is launched.
import { randomUUID } from 'node:crypto';
import { mkdir, mkdtemp, readFile, writeFile } from 'node:fs/promises';
import { tmpdir } from 'node:os';
import path from 'node:path';
import { buildApp } from '../../../apps/api/src/app.js';
import { AdapterRegistry } from '../../../apps/api/src/adapters/registry.js';
import type { LocalMinecraftServerAdapter } from '../../../apps/api/src/adapters/contract.js';
import { createMockAdapters } from '../../../apps/api/src/fixtures/servers.js';
import { systemClock } from '../../../apps/api/src/clock.js';
import { BackupService } from '../../../apps/api/src/services/backup-service.js';
import { OperationService } from '../../../apps/api/src/services/operation-service.js';
import { MemoryOperationStore } from '../../../apps/api/src/services/operation-store.js';
import { TransactionJournalStore } from '../../../apps/api/src/services/transaction-journal.js';
import { testWorldLevel } from '../../../apps/api/test/fixtures/world-library-content.js';

const restoreQueue = process.env.MCSM_RESTORE_QUEUE_E2E === '1';
const parent = await mkdtemp(path.join(tmpdir(), 'mcsm-export-e2e-'));
const managerRoot = path.join(parent, 'manager'); const serverRoot = path.join(parent, 'synthetic-world');
await mkdir(managerRoot);
await mkdir(path.join(serverRoot, 'world', 'region'), { recursive: true });
const marker = path.join(serverRoot, 'world', 'region', 'r.0.0.mca');
await writeFile(path.join(serverRoot, 'world', 'level.dat'), restoreQueue ? testWorldLevel('queued-restore', true, 5023) : 'synthetic level data');
await writeFile(marker, 'synthetic region data');
await writeFile(path.join(serverRoot, 'server.properties'), 'level-name=world\nrcon.password=synthetic-private-sentinel\n');
await writeFile(path.join(serverRoot, 'server.jar'), 'synthetic jar, never executed');
await writeFile(path.join(serverRoot, 'eula.txt'), 'eula=false');
const mock = createMockAdapters(systemClock)[0]!;
const serverInfo = { ...await mock.getServerInfo(), id: 'vanilla-test', name: 'Synthetic export fixture', type: 'vanilla' as const,
  ...(restoreQueue ? { minecraftVersion: '26.3' } : {}) };
let javaAttempts = 0;
const adapter = { mode: 'local', serverId: serverInfo.id,
  plan: { rootPath: serverRoot, jarPath: path.join(serverRoot, 'server.jar'), serverInfo, eulaAccepted: false },
  getServerInfo: async () => serverInfo, getCapabilities: () => mock.getCapabilities(),
  getStatus: async () => ({ state: 'stopped', ownership: 'none', source: 'process', observedAt: new Date().toISOString(), activeOperationId: null, recoveryRequired: false }),
  getCommandTransport: async () => 'unavailable', getMetrics: () => mock.getMetrics(), getActivity: () => mock.getActivity(), getAlerts: () => mock.getAlerts(),
  start: () => { javaAttempts++; throw new Error('Java forbidden in synthetic fixture'); },
  stop: () => { javaAttempts++; throw new Error('Java forbidden in synthetic fixture'); },
  subscribe: () => () => {}, closeObserver: async () => {}
} as unknown as LocalMinecraftServerAdapter;
const journal = new TransactionJournalStore(managerRoot); await journal.initialize();
const store = new MemoryOperationStore(); const operations = new OperationService(store, systemClock, journal); await operations.initialize();
const backups = new BackupService(new AdapterRegistry([adapter]), operations, journal, managerRoot, systemClock);
for (const scope of ['world-set', 'server-snapshot'] as const) {
  const op = await backups.create(adapter.serverId, { scope, allowStop: false,
    label: restoreQueue && scope === 'world-set' ? 'Queue source backup' : 'Export browser fixture' }, randomUUID());
  const deadline = Date.now() + 10_000;
  while (!['succeeded', 'failed', 'interrupted'].includes(operations.get(op.id)?.state ?? '')) {
    if (Date.now() > deadline) throw new Error('fixture backup timed out');
    await new Promise((resolve) => setTimeout(resolve, 20));
  }
  if (operations.get(op.id)?.state !== 'succeeded') throw new Error('fixture backup failed');
}
const app = buildApp({ adapters: [adapter], mode: 'local', managerRoot, transactionJournal: journal, transactionRecovery: journal, operationStore: store });
let release = () => {};
if (restoreQueue) {
  await writeFile(marker, 'world was changed after backup');
  const held = new Promise<void>(resolve => { release = resolve; });
  const createIntent = journal.createIntent.bind(journal);
  journal.createIntent = async intent => {
    if (intent.kind === 'backup') await held;
    return createIntent(intent);
  };
  app.post('/api/v1/test/restore-queue/release', async (_request, reply) => { release(); return reply.code(204).send(); });
  app.get('/api/v1/test/restore-queue/world', async () => ({ restored: await readFile(marker, 'utf8') === 'synthetic region data', javaAttempts }));
}
await app.listen({ host: '127.0.0.1', port: 8080 });
console.log(`Synthetic export API PID ${process.pid}; no Minecraft process`);
const close = () => { release(); void app.close().then(() => process.exit(javaAttempts ? 1 : 0), () => process.exit(1)); };
for (const signal of ['SIGINT', 'SIGTERM'] as const) process.once(signal, close);
process.on('message', message => {
  if (message && typeof message === 'object' && 'type' in message && message.type === 'close') close();
});
