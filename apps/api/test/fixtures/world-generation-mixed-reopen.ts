import assert from "node:assert/strict";
import { lstat, realpath } from "node:fs/promises";
import { tmpdir } from "node:os";
import path from "node:path";
import type { LocalMinecraftServerAdapter } from "../../src/adapters/contract.js";
import { buildApp } from "../../src/app.js";
import { ActiveWorldStateStore } from "../../src/services/active-world-state-store.js";
import { backupDirectoryIdentity } from "../../src/services/backup-identity.js";
import { JsonOperationStore } from "../../src/services/operation-store.js";
import { TransactionJournalStore } from "../../src/services/transaction-journal.js";

const [directory, worldId, operationId] = process.argv.slice(2);
assert.equal(process.argv.length, 5);
assert(directory && worldId && operationId);
assert.match(worldId, /^worldv2-[0-9a-f-]{36}$/u);
assert.match(operationId, /^[0-9a-f-]{36}$/u);
const root = await realpath(directory);
assert.equal(path.dirname(root), await realpath(tmpdir()));
assert.match(path.basename(root), /^lt-generation-run-[a-zA-Z0-9]+$/u);
const managerRoot = path.join(root, "manager"), server = path.join(root, "server");
for (const dir of [managerRoot, server]) {
  const info = await lstat(dir);
  assert(info.isDirectory() && !info.isSymbolicLink());
  assert.equal(await realpath(dir), dir);
}
const serverId = "generation-run", serverInfo = { type: "vanilla", minecraftVersion: "26.3" };
const identity = { rootIdentity: await backupDirectoryIdentity(server), javaIdentity: "2".repeat(64),
  javaSha256: "3".repeat(64), launcherIdentity: "4".repeat(64), launcherSha256: "5".repeat(64) };
let runtimeAttempts = 0;
const forbidden = async () => { runtimeAttempts++; throw new Error("Runtime dispatch forbidden during fixture reopen"); };
const adapter = { serverId, mode: "local", plan: { rootPath: server, serverInfo },
  getStatus: async () => ({ state: "stopped", ownership: "none", recoveryRequired: false }),
  getServerInfo: async () => serverInfo, getCapabilities: async () => ({ worlds: true, backup: true }),
  getRegisteredExecutionIdentity: () => identity, getRuntime: () => undefined,
  revalidateBeforeStart: async () => { assert.equal(await backupDirectoryIdentity(server), identity.rootIdentity); },
  subscribe: () => () => undefined, closeObserver: async () => undefined,
  start: forbidden, stop: forbidden, stopOwnedForRecovery: forbidden } as unknown as LocalMinecraftServerAdapter;
const store = new JsonOperationStore(managerRoot), journal = new TransactionJournalStore(managerRoot);
const raw = await store.list();
assert(raw.some(record => record.operation.id === operationId && record.operation.serverId === serverId && record.operation.state === "succeeded"));
const app = buildApp({ mode: "local", adapters: [adapter], clock: { now: () => new Date("2026-10-28T12:00:00Z") },
  managerRoot, transactionJournal: journal, operationStore: store, activeWorldState: new ActiveWorldStateStore(managerRoot, [adapter]),
  backupSchedulerTimers: false, worldActivationExecution: true, worldGenerationSettlementRecovery: true, worldReplacementExecution: true });
const headers = { host: "127.0.0.1:8080", origin: "http://127.0.0.1:3000", "x-manager-intent": "local-ui" };
try {
  await app.ready();
  await app.managerRecovery.wait();
  const library = await app.inject({ url: `/api/v1/servers/${serverId}/world-library`, headers });
  assert.equal(library.statusCode, 200);
  const { activeWorldId, mutationsAvailable } = library.json().data;
  assert.equal(activeWorldId, worldId);
  assert.equal(mutationsAvailable, true);
  const operation = await app.inject({ url: `/api/v1/operations/${operationId}`, headers });
  assert.equal(operation.statusCode, 200);
  assert.equal(operation.json().data.state, "succeeded");
  assert.equal(operation.json().data.result.resourceId, worldId);
} finally { await app.close(); }
assert.deepEqual(await store.list(), raw);
assert.equal(runtimeAttempts, 0);
process.stdout.write(JSON.stringify({ pid: process.pid, worldId, operationId, runtimeAttempts }) + "\n");
