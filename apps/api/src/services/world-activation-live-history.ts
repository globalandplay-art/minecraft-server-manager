import { createHash } from "node:crypto";
import path from "node:path";
import type { AdapterRegistry } from "../adapters/registry.js";
import type { LocalMinecraftServerAdapter } from "../adapters/contract.js";
import { worldIdentity } from "./active-world-state-store.js";
import { backupDirectoryIdentity, directoryObjectIdentity } from "./backup-identity.js";
import { DomainError } from "./domain-errors.js";
import { editablePropertyEntries } from "./properties-grammar.js";
import { readPrivatePropertiesFile } from "./properties-private-file.js";
import { inventoryRestoreTree, restoreFilesChecksum, verifyRestoreTree } from "./restore-files.js";
import type { TransactionJournalStore } from "./transaction-journal.js";
import { assessWorldCompatibility, supportsVanillaWorldLayout } from "./world-compatibility.js";
import type { WorldActivationHistoryProtection } from "./world-activation-history-protection.js";
import type { WorldImportUploadService } from "./world-import-upload-service.js";
import { readWorldMetadata } from "./world-inventory-service.js";
import type { WorldLibraryStore } from "./world-library-store.js";
import { orderedActivationTransitions } from "./world-activation-source.js";
import { GenerationReadSnapshot } from "./world-generation-read-snapshot.js";
import { generationReferenceObjectWitness } from "./world-generation-genesis-reference.js";
import { verifyReplacementCurrentState } from "./world-replacement-live.js";
import type { BackupService } from "./backup-service.js";

const fail = () => new DomainError(409, "RECOVERY_REQUIRED", "World activation history requires physical inspection", "world-activation-live-history-unverified", true);
const digest = (value: unknown) => createHash("sha256").update(JSON.stringify(value)).digest("hex");

/** Read-only candidate. No operation confirmation, mutation, adoption or repair.
 * Must run before initialization that could create an active slot. Importer
 * proof consumption and startup coordination remain separate required Gates. */
export class WorldActivationLiveHistory {
  constructor(private readonly registry: AdapterRegistry, private readonly journal: TransactionJournalStore,
    private readonly library: WorldLibraryStore, private readonly protection: WorldActivationHistoryProtection,
    private readonly uploads: Pick<WorldImportUploadService, "withLease" | "validatedSource">, private readonly managerRoot: string,
    private readonly check: () => void = () => {}, private readonly replacementBackups?: Pick<BackupService, "exportSource">) {}

  async verify(serverId: string) {
    const result = await this.observe(serverId, "import");
    return result.history;
  }

  /** Headed generation filesystem observation. The startup consumer must
   * separately authenticate admission and reconcile the exact receipt group. */
  async inspectGenerationSuccessor(serverId: string) {
    const result = await this.observe(serverId, "generation");
    return { ...result.history, activeSlot: result.active, properties: result.config, inspectionOnly: true as const };
  }

  /** Compose admission and physical observations under the caller's recovery
   * lease. The operation consumer still owns receipt and cause reconciliation. */
  async inspectAdmittedGenerationSuccessor(serverId: string, stopId: string, assertCurrent: () => undefined) {
    const adapter = this.registry.getLocal(serverId);
    if (!adapter) throw fail();
    const root = adapter.plan.rootPath, binding = { serverId, rootPath: root };
    const snapshot = new GenerationReadSnapshot(this.managerRoot, serverId, stopId);
    const activePath = path.join(this.managerRoot, "active-worlds", `${serverId}.json`);
    const propertiesPath = path.join(root, "server.properties");
    let registeredDigest: string | undefined;
    let baseline: string | undefined;
    let closeAdmission: (() => void) | undefined;
    const check = () => {
      this.check();
      const result: unknown = assertCurrent();
      if (result !== undefined) { void Promise.resolve(result).catch(() => undefined); throw fail(); }
      if (this.registry.getLocal(serverId) !== adapter || adapter.plan.rootPath !== root) throw fail();
      const identity = adapter.getRegisteredExecutionIdentity?.();
      if (registeredDigest && (!identity || digest(identity) !== registeredDigest)) throw fail();
    };
    const close = () => {
      check();
      if (!closeAdmission) throw fail();
      closeAdmission();
      snapshot.close();
    };
    const recheck = async () => {
      closeAdmission = undefined;
      check();
      const replacementBackups = this.replacementBackups;
      const scoped = replacementBackups ? (await this.journal.scan()).records.filter(record => record.intent.serverId === serverId) : [];
      const replacement = replacementBackups !== undefined && scoped.some(record => record.intent.worldReplacement) &&
        !scoped.some(record => record.intent.worldActivation);
      const live = replacement ? await this.observeReplacement(adapter, replacementBackups, check) : await this.observe(serverId, "generation");
      const historical = await this.library.inspectSuccessorAdmission(binding, live.history.catalogRevision);
      const admission = historical.admission;
      const identity = adapter.getRegisteredExecutionIdentity?.();
      if (!identity || admission.stopOperationId !== stopId || admission.registeredExecutionDigest !== digest(identity)) throw fail();
      registeredDigest = admission.registeredExecutionDigest;
      // Independent import and the first same-name replacement do not write the
      // active slot. Their recovery must retain the admitted file object.
      if ((replacement || !live.history.transactionIds.length) && (live.active.checksum !== admission.activeSlot.checksum ||
          await generationReferenceObjectWitness(activePath) !== admission.activeSlot.objectIdentity)) throw fail();
      const active = await snapshot.run(() => readPrivatePropertiesFile(activePath, 16 * 1024));
      try {
        if (active.identity !== live.active.identity || active.checksum !== live.active.checksum) throw fail();
      } finally { active.bytes.fill(0); }
      await snapshot.pinCurrentFile(propertiesPath, 1024 * 1024, live.config, () => readPrivatePropertiesFile(propertiesPath));
      const selected = live.selected;
      if (!selected) throw fail();
      const levelPath = path.join(root, live.active.state.levelName, "level.dat");
      const level = await readPrivatePropertiesFile(levelPath, 8 * 1024 * 1024);
      try {
        if (level.checksum !== selected.levelChecksum) throw fail();
        await snapshot.pinCurrentFile(levelPath, 8 * 1024 * 1024, level, () => readPrivatePropertiesFile(levelPath, 8 * 1024 * 1024));
      } finally { level.bytes.fill(0); }
      await snapshot.pinCurrentDirectory(path.dirname(levelPath), selected.directoryIdentity);
      await snapshot.pinCurrentDirectory(root, admission.rootIdentity);
      const fingerprint = digest({ live, admission });
      if (baseline !== undefined && baseline !== fingerprint) throw fail();
      check();
      historical.close();
      snapshot.close();
      baseline = fingerprint;
      closeAdmission = historical.close;
      return { ...live.history, admission, activeSlot: live.active, properties: live.config };
    };
    try {
      const evidence = await recheck();
      return { evidence, recheck: async () => { await recheck(); }, close,
        dispose: () => snapshot.dispose(), inspectionOnly: true as const };
    } catch (error) { snapshot.dispose(); throw error; }
  }

  private async observeReplacement(adapter: LocalMinecraftServerAdapter, backups: Pick<BackupService, "exportSource">, check: () => void) {
    return this.uploads.withLease(async () => {
      check(); await adapter.revalidateBeforeStart(); check();
      const proof = await verifyReplacementCurrentState(adapter, this.managerRoot, this.journal, this.library, backups, this.uploads, check);
      check();
      return { ...proof.observation, history: { serverId: proof.serverId, worldId: proof.worldId,
        catalogRevision: proof.catalogRevision, historyDigest: proof.journalDigest, transactionIds: [proof.transactionId],
        verifiedOperations: [...proof.verifiedImports.map(({ operationId, transactionId, recordDigest }) =>
          ({ operationId, transactionId, journalDigest: recordDigest })),
        { operationId: proof.operationId, transactionId: proof.transactionId, journalDigest: proof.recordDigest }] } };
    });
  }

  private async observe(serverId: string, origin: "import" | "generation") {
    this.check();
    const protectedHistory = await this.protection.verify(serverId), history = protectedHistory.records;
    const generation = protectedHistory.generationCandidate;
    if (Boolean(generation) !== (origin === "generation")) throw fail();
    const latest = history.at(-1)?.intent.worldActivation;
    const selected = latest ?? (generation && { worldId: generation.genesis.worldId, nextName: generation.genesis.levelName,
      catalogId: generation.genesis.catalogId });
    if (!selected) throw fail();
    const adapter = this.registry.getLocal(serverId)!;
    const root = adapter.plan.rootPath, binding = { serverId, rootPath: root };
    const assertAdapter = () => {
      this.check();
      if (generation) {
        const identity = adapter.getRegisteredExecutionIdentity?.();
        if (!identity || this.registry.getLocal(serverId) !== adapter || adapter.plan.rootPath !== root ||
            digest(identity) !== generation.genesis.registeredExecutionDigest) throw fail();
      }
    };
    if (generation) { assertAdapter(); await adapter.revalidateBeforeStart(); assertAdapter(); }
    const activePath = path.join(this.managerRoot, "active-worlds", `${serverId}.json`);
    const readActive = async () => {
      const file = await readPrivatePropertiesFile(activePath, 16 * 1024);
      try {
        const parsed = JSON.parse(file.bytes.toString("utf8"));
        const state = { schemaVersion: 1 as const, serverId, state: "active" as const, levelName: selected.nextName, worldId: worldIdentity(serverId, selected.nextName) };
        if (!parsed || Array.isArray(parsed) || Object.keys(parsed).length !== 5 ||
            Object.entries(state).some(([key, value]) => parsed[key] !== value)) throw fail();
        return { state, identity: file.identity, checksum: file.checksum };
      } finally { file.bytes.fill(0); }
    };
    const readConfig = async () => {
      const file = await readPrivatePropertiesFile(path.join(root, "server.properties"));
      try {
        const text = file.bytes.toString("utf8"), entries = editablePropertyEntries(text).filter(([key]) => key === "level-name");
        if (!file.bytes.equals(Buffer.from(text, "utf8")) || text.startsWith("\ufeff") || text.includes("\0") ||
            entries.length !== 1 || entries[0]![1] !== selected.nextName) throw fail();
        return { identity: file.identity, checksum: file.checksum };
      } finally { file.bytes.fill(0); }
    };
    const active = await readActive(), config = await readConfig(), list = await this.library.list(binding, active.state);
    if (list.state !== "ready" || !list.revision || list.activeWorldId !== selected.worldId) throw fail();
    const scan = await this.journal.scan();
    if (scan.issues.some(issue => !issue.serverId || issue.serverId === serverId)) throw fail();
    const records = scan.records.filter(record => record.intent.serverId === serverId), snapshot = digest(records);
    if (records.some(record => record.intent.worldArchive || ["active", "recovery-required"].includes(record.state)) ||
        digest(orderedActivationTransitions(serverId, records, generation?.genesis)) !== digest(history)) throw fail();
    const replacement = history.find(record => record.intent.worldReplacement);
    if (replacement) await this.library.auditReplacementImportBindings(binding, records, replacement);
    else await this.library.auditImportBindings(binding, records);
    await this.library.auditActivationHead(binding, records);
    // Use retained import evidence or the separately verified Vanilla 26.3 generation profile.
    const imports = records.filter(record => record.intent.worldLibraryImport);
    if ((!imports.length && (!generation || !history.length)) || imports.some(record => record.state !== "committed")) throw fail();
    let dataVersion: number | null = generation ? 5023 : null;
    const verifySources = async () => {
      if (!imports.length) return;
      await this.uploads.withLease(async () => {
      for (const record of imports) {
        this.check();
        const imported = record.intent.worldLibraryImport!;
        if (imported.rootIdentity !== protectedHistory.rootIdentity) throw fail();
        const source = await this.uploads.validatedSource(serverId, imported.uploadId, imported.uploadRevision, record.intent.operationId);
        const version = await readWorldMetadata(path.join(source.directory, "world"));
        if (source.checksumSha256 !== imported.importedChecksum || !version.readable || version.version !== "26.3" ||
            !supportsVanillaWorldLayout(source.files, version) || version.dataVersion === null || (dataVersion !== null && dataVersion !== version.dataVersion)) throw fail();
        dataVersion = version.dataVersion;
        const target = path.join(root, imported.targetName), staged = record.checkpoints.find(point => point.name === "independent-world-staged")?.details?.filesystemIdentity;
        if (!staged || await directoryObjectIdentity(target) !== staged ||
            record.checkpoints.find(point => point.name === "independent-world-installed")?.details?.filesystemIdentity !== staged ||
            !record.checkpoints.some(point => point.name === "independent-identity-installed" && point.details?.resourceId === imported.worldId &&
              point.details.checksumSha256 === imported.importedChecksum)) throw fail();
      }
      });
    };
    await verifySources();
    const observed = [];
    for (const entry of list.items.filter(item => item.state === "present")) {
      this.check();
      const physical = await this.library.activationBinding(binding, entry.worldId, list.revision);
      const world = path.join(root, entry.levelName), files = await inventoryRestoreTree(world), version = await readWorldMetadata(world);
      if (physical.catalogId !== selected.catalogId || !supportsVanillaWorldLayout(files, version) || dataVersion === null ||
          assessWorldCompatibility(version, { serverType: "vanilla", version: "26.3", dataVersion }).status !== "compatible") throw fail();
      const departure = [...history].reverse().find(record => record.intent.worldActivation?.previousWorldId === entry.worldId);
      const imported = imports.find(record => record.intent.worldLibraryImport!.worldId === entry.worldId);
      if (entry.worldId !== selected.worldId) {
        const checksum = departure?.intent.worldActivation!.currentContentChecksum ?? imported?.intent.worldLibraryImport!.importedChecksum ??
          (generation?.genesis.previousWorldId === entry.worldId ? generation?.checksum : undefined);
        if (!checksum || restoreFilesChecksum(files) !== checksum) throw fail();
      }
      observed.push({ world, files, worldId: entry.worldId, directoryIdentity: physical.directoryIdentity });
    }
    const status = await adapter.getStatus();
    if (status.state !== "stopped" || status.ownership !== "none" || status.recoveryRequired) throw fail();
    const fresh = await this.journal.scan();
    if (fresh.issues.some(issue => !issue.serverId || issue.serverId === serverId) ||
        digest(fresh.records.filter(record => record.intent.serverId === serverId)) !== snapshot) throw fail();
    await this.library.auditActivationHead(binding, fresh.records);
    if (JSON.stringify(await readActive()) !== JSON.stringify(active) || JSON.stringify(await readConfig()) !== JSON.stringify(config)) throw fail();
    await verifySources();
    for (const item of observed) {
      this.check();
      await this.library.activationBinding(binding, item.worldId, list.revision);
      await verifyRestoreTree(item.world, item.files);
    }
    await protectedHistory.recheckProtection();
    if (await backupDirectoryIdentity(root) !== protectedHistory.rootIdentity) throw fail();
    const finalScan = await this.journal.scan();
    if (finalScan.issues.some(issue => !issue.serverId || issue.serverId === serverId) ||
        digest(finalScan.records.filter(record => record.intent.serverId === serverId)) !== snapshot) throw fail();
    if (generation) {
      const stopped = await adapter.getStatus();
      if (stopped.state !== "stopped" || stopped.ownership !== "none" || stopped.recoveryRequired ||
          JSON.stringify(await readActive()) !== JSON.stringify(active) || JSON.stringify(await readConfig()) !== JSON.stringify(config)) throw fail();
    }
    assertAdapter();
    const selectedWorld = generation ? observed.find(item => item.worldId === selected.worldId) : undefined;
    return { active, config, ...(selectedWorld ? {
      selected: { directoryIdentity: selectedWorld.directoryIdentity, levelChecksum: selectedWorld.files.find(file => file.path === "level.dat")?.sha256 }
    } : {}), ...(generation ? { treeDigest: digest(observed.map(item => ({
      worldId: item.worldId, directoryIdentity: item.directoryIdentity, checksum: restoreFilesChecksum(item.files)
    }))) } : {}), history: { serverId, worldId: selected.worldId, catalogRevision: list.revision, historyDigest: digest(history),
      transactionIds: history.map(record => record.transactionId),
      verifiedOperations: [...imports, ...history].map(record => ({ operationId: record.intent.operationId,
        transactionId: record.transactionId, journalDigest: digest(record) })) } };
  }
}
