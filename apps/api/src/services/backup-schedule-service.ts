import { createHash, randomUUID } from "node:crypto";
import { lstat, mkdir, realpath } from "node:fs/promises";
import path from "node:path";
import { Value } from "@sinclair/typebox/value";
import { backupScheduleResponseSchema, backupScheduleSettingsSchema, type BackupCreateRequest, type BackupScheduleResponse, type BackupScheduleRun,
  type BackupScheduleUpdate, type BackupScheduleRetentionReviewRequest, type Operation } from "@mcsm/contracts";
import type { AdapterRegistry } from "../adapters/registry.js";
import type { Clock } from "../clock.js";
import { readBoundedRegularFile } from "../config/properties.js";
import { DomainError } from "./domain-errors.js";
import { ServerNotFoundError } from "./server-service.js";
import { missingFile, plainRestoreDirectory, syncRestoreDirectory, writeRestoreJson } from "./restore-files.js";
import { backupRequestBody, type BackupService } from "./backup-service.js";
import type { OperationService } from "./operation-service.js";
import { resticBackupRequestBody } from "./restic-world-service.js";

type PublicSchedule = BackupScheduleResponse["data"];
type ResticTarget = NonNullable<PublicSchedule["settings"]["restic"]>;
const sameResticTarget = (a: ResticTarget | undefined, b: ResticTarget | undefined) =>
  a?.worldId === b?.worldId && a?.repositoryId === b?.repositoryId && a?.directoryIdentity === b?.directoryIdentity;
const legacyRequest = (run: BackupScheduleRun, allowStop: boolean): BackupCreateRequest =>
  ({ scope: "world-set", allowStop, label: `Scheduled ${run.localDate} ${run.localTime}` });
type StoredSchedule = Omit<PublicSchedule, "nextSlot"> & { schemaVersion: 1; serverId: string; rootIdentity: string;
  daysByZone: Record<string, string>; intervalMinute?: number; dailyFrom?: string; resticRetentionReviewTarget?: ResticTarget };
const hash = (text: string) => createHash("sha256").update(text).digest("hex");
const unsafe = () => new DomainError(409, "SCHEDULE_STATE_UNSAFE", "备份计划需要人工检查，未执行计划", "schedule-identity-or-metadata-invalid");
const fallback = { enabled: false, localTime: "02:00", timezone: "Asia/Shanghai", allowStop: false };
const calendarDate = (day: number) => new Date(day * 86_400_000).toISOString().slice(0, 10);
const calendarDay = (date: string) => Date.parse(`${date}T00:00:00Z`) / 86_400_000;
const validDate = (date: unknown): date is string => typeof date === "string" && /^\d{4}-\d{2}-\d{2}$/u.test(date) &&
  Number.isFinite(calendarDay(date)) && calendarDate(calendarDay(date)) === date;
const localSlotFormatter = (timezone: string) => {
  const format = new Intl.DateTimeFormat("en-CA", { timeZone: timezone, year: "numeric", month: "2-digit", day: "2-digit",
    hour: "2-digit", minute: "2-digit", hourCycle: "h23" });
  return (time: Date) => {
    const parts = format.formatToParts(time);
    const value = (type: string) => parts.find(part => part.type === type)!.value;
    return { localDate: `${value("year")}-${value("month")}-${value("day")}`, localTime: `${value("hour")}:${value("minute")}` };
  };
};

/** Durable claim before submission. Never replay a missed slot. */
export class BackupScheduleService {
  #tail: Promise<unknown> = Promise.resolve();
  #timer: ReturnType<typeof setInterval> | undefined;
  #closed = false;
  #tickPending = false;
  readonly #submitted = new Set<string>();
  constructor(private readonly registry: AdapterRegistry, private readonly operations: OperationService,
    private readonly backups: BackupService, private readonly managerRoot: string, private readonly clock: Clock,
    private readonly active: (serverId: string) => boolean,
    private readonly submitRestic?: (serverId: string, target: ResticTarget, key: string, check: () => Promise<void>) => Promise<Operation>,
    private readonly retainRestic?: (serverId: string, target: ResticTarget, operationId: string, keep: number) => Promise<number>,
    private readonly verifyResticRetention?: (target: ResticTarget) => Promise<void>) {}

  private serialize<T>(action: () => Promise<T>): Promise<T> {
    const next = this.#tail.then(action);
    this.#tail = next.catch(() => {});
    return next;
  }
  /** Registration changes drain scheduler work before acquiring the instance lock. */
  withRegistrationChange<T>(action: () => Promise<T>): Promise<T> { return this.serialize(action); }
  private adapter(serverId: string) {
    const adapter = this.registry.getLocal(serverId);
    if (!this.registry.get(serverId)) throw new ServerNotFoundError();
    if (!adapter || adapter.plan.serverInfo.type !== "vanilla") throw new DomainError(501, "CAPABILITY_UNSUPPORTED", "备份计划仅支持本地 Vanilla 实例", "unsupported-schedule");
    return adapter;
  }
  private async identity(serverId: string) {
    const root = this.adapter(serverId).plan.rootPath;
    await plainRestoreDirectory(root);
    const stat = await lstat(root, { bigint: true });
    const canonical = await realpath(root);
    return hash(`${process.platform === "win32" ? canonical.toLowerCase() : canonical}\0${stat.dev}\0${stat.ino}\0${stat.birthtimeNs}`);
  }
  private async file(serverId: string) {
    this.adapter(serverId);
    await plainRestoreDirectory(this.managerRoot);
    const directory = path.join(this.managerRoot, "backup-schedules");
    await mkdir(directory, { recursive: true, mode: 0o700 });
    await plainRestoreDirectory(directory);
    return path.join(directory, `${serverId}.json`);
  }
  private defaultRecord(serverId: string, rootIdentity: string): StoredSchedule {
    return { schemaVersion: 1, serverId, rootIdentity, revision: hash(`default\0${serverId}\0${rootIdentity}`),
      settings: { ...fallback }, runs: [], daysByZone: {} };
  }
  private public(record: StoredSchedule): PublicSchedule {
    return structuredClone({ revision: record.revision, settings: record.settings, runs: record.runs,
      ...(record.resticRetentionReviewRequired === undefined ? {} : { resticRetentionReviewRequired: record.resticRetentionReviewRequired }) });
  }

  private scheduleView(record: StoredSchedule): PublicSchedule {
    const view = this.public(record);
    const { enabled, timezone, intervalMinutes, localTime } = record.settings;
    if (!enabled) return view;
    const now = this.clock.now(), localSlot = localSlotFormatter(timezone);
    if (intervalMinutes !== undefined) {
      const minute = Math.floor(now.getTime() / 60_000), anchor = record.intervalMinute!;
      const periods = Math.max(1, Math.ceil((minute - anchor) / intervalMinutes));
      const due = new Date((anchor + periods * intervalMinutes) * 60_000);
      return Number.isFinite(due.getTime()) ? { ...view, nextSlot: localSlot(due) } : view;
    }
    const today = localSlot(now);
    const eligibleDate = calendarDay(today.localDate) + (today.localTime > localTime ? 1 : 0);
    const consumed = record.daysByZone[timezone];
    const next = Math.max(eligibleDate, record.dailyFrom ? calendarDay(record.dailyFrom) : eligibleDate,
      consumed ? calendarDay(consumed) + 1 : eligibleDate);
    return { ...view, nextSlot: { localDate: calendarDate(next), localTime } };
  }
  private recordMetrics(serverId: string, run: BackupScheduleRun, outcome: Operation | undefined): void {
    if (run.state !== "succeeded" || outcome?.serverId !== serverId || outcome.kind !== "backup") return;
    if (run.restic && outcome.result?.resticMetrics) run.resticMetrics = outcome.result.resticMetrics;
    if (!run.restic && outcome.result?.legacyMetrics) run.legacyMetrics = outcome.result.legacyMetrics;
  }
  private receiptFor(record: StoredSchedule, run: BackupScheduleRun): Operation | undefined {
    const candidate = run.operationId ? this.operations.get(run.operationId) :
      this.operations.readScheduledBackupReceipt(record.serverId, run.id, run.restic
        ? resticBackupRequestBody(run.restic.worldId, run.restic.repositoryId, true)
        : backupRequestBody(legacyRequest(run, record.settings.allowStop), "auto"));
    if (candidate?.serverId !== record.serverId || candidate.kind !== "backup" ||
        (!run.operationId && run.restic && candidate.state === "succeeded" &&
          !sameResticTarget(run.restic, candidate.result?.automaticResticTarget))) return undefined;
    return candidate;
  }

  private recordRecoveredOutcome(record: StoredSchedule, run: BackupScheduleRun, outcome: Operation | undefined): void {
    if (outcome) run.operationId = outcome.id;
    run.state = outcome?.state === "succeeded" ? "succeeded" : outcome?.state === "failed" ? "failed" : "interrupted";
    run.code = outcome?.error?.code ?? (run.state === "interrupted" ? "SCHEDULE_INTERRUPTED" : null);
    this.recordMetrics(record.serverId, run, outcome);
  }
  private async load(serverId: string): Promise<StoredSchedule> {
    this.adapter(serverId);
    const identity = await this.identity(serverId).catch(() => { throw unsafe(); });
    const file = await this.file(serverId).catch(() => { throw unsafe(); });
    try {
      const metadata = await lstat(file);
      if (!metadata.isFile() || metadata.isSymbolicLink() || metadata.nlink !== 1) throw unsafe();
      const value = JSON.parse(await readBoundedRegularFile(file, 64 * 1024, "备份计划")) as StoredSchedule;
      if (!value || value.schemaVersion !== 1 || value.serverId !== serverId || value.rootIdentity !== identity ||
        !Value.Check(backupScheduleResponseSchema.properties.data, this.public(value)) ||
        !value.daysByZone || typeof value.daysByZone !== "object" || Array.isArray(value.daysByZone) || Object.keys(value.daysByZone).length > 64 ||
        !Object.entries(value.daysByZone).every(([zone, day]) => this.validZone(zone) && validDate(day)) ||
        Object.keys(value).some((key) => !["schemaVersion", "serverId", "rootIdentity", "revision", "settings", "runs", "daysByZone", "intervalMinute", "dailyFrom", "resticRetentionReviewRequired", "resticRetentionReviewTarget"].includes(key)) ||
        (value.resticRetentionReviewTarget !== undefined && (!value.resticRetentionReviewRequired ||
          !Value.Check(backupScheduleSettingsSchema.properties.restic, value.resticRetentionReviewTarget))) ||
        (value.settings.intervalMinutes !== undefined && (!Number.isSafeInteger(value.intervalMinute) || value.intervalMinute! < 0)) ||
        (value.dailyFrom !== undefined && (!validDate(value.dailyFrom) || value.settings.intervalMinutes !== undefined || !value.settings.enabled)) ||
        !this.validZone(value.settings.timezone) ||
        value.runs.some((run) => !this.validZone(run.timezone) || !Number.isFinite(Date.parse(run.claimedAt)) ||
          (run.missedSlots !== undefined && (run.state !== "skipped" || run.code !== "BACKUP_SCHEDULE_MISSED" || run.operationId !== null)) ||
          (run.intervalMinutes === undefined && (value.daysByZone[run.timezone] ?? "") < run.localDate)) ||
        new Set(value.runs.map((run) => run.id)).size !== value.runs.length) throw unsafe();
      // Older latches stored their repository only in the run history.
      // Carry it forward before a settings update or history compaction.
      if (value.resticRetentionReviewRequired && value.resticRetentionReviewTarget === undefined) {
        const latest = value.runs.find(run => run.resticRetention?.state === "pending" || run.resticRetention?.state === "unknown");
        if (latest?.restic) value.resticRetentionReviewTarget = latest.restic;
      }
      return value;
    } catch (error) { if (missingFile(error)) return this.defaultRecord(serverId, identity); throw unsafe(); }
  }
  private validZone(zone: string): boolean {
    if (!/^(?:UTC|[A-Za-z0-9_+-]+\/[A-Za-z0-9_+-]+(?:\/[A-Za-z0-9_+-]+)?)$/u.test(zone)) return false;
    try { new Intl.DateTimeFormat("en-US", { timeZone: zone }).format(new Date()); return true; } catch { return false; }
  }
  private async save(record: StoredSchedule) {
    if (record.rootIdentity !== await this.identity(record.serverId)) throw unsafe();
    const file = await this.file(record.serverId);
    await writeRestoreJson(file, record);
    await syncRestoreDirectory(this.managerRoot);
  }
  async get(serverId: string): Promise<PublicSchedule> {
    return this.serialize(async () => this.scheduleView(await this.load(serverId)));
  }
  async reviewRetention(serverId: string, request: BackupScheduleRetentionReviewRequest, admit: () => void): Promise<PublicSchedule> {
    const verify = this.verifyResticRetention;
    const unavailable = () => new DomainError(409, "BACKUP_RETENTION_REVIEW_UNAVAILABLE", "The affected restic repository could not be bound.");
    if (!verify) throw unavailable();
    const { record, target } = await this.serialize(async () => {
      admit();
      const record = await this.load(serverId);
      if (request.confirm !== true || request.revision !== record.revision) {
        throw new DomainError(409, "SCHEDULE_REVISION_CONFLICT", "The schedule changed before retention review.");
      }
      const target = record.resticRetentionReviewTarget;
      if (this.#closed || !record.resticRetentionReviewRequired || !target) throw unavailable();
      return { record, target };
    });
    await verify(target);
    return this.serialize(() => this.operations.runExclusive(serverId, async () => {
      admit();
      const current = await this.load(serverId);
      if (this.#closed || current.rootIdentity !== record.rootIdentity || current.revision !== record.revision ||
          !current.resticRetentionReviewRequired || !sameResticTarget(current.resticRetentionReviewTarget, target)) throw unsafe();
      admit();
      delete current.resticRetentionReviewRequired;
      delete current.resticRetentionReviewTarget;
      current.revision = hash(randomUUID());
      await this.save(current);
      return this.scheduleView(current);
    }));
  }
  async update(serverId: string, body: BackupScheduleUpdate): Promise<PublicSchedule> {
    return this.serialize(() => this.operations.runExclusive(serverId, async () => {
      if (!Value.Check(backupScheduleSettingsSchema, body.settings) || !this.validZone(body.settings.timezone) ||
          (body.settings.restic && (body.settings.allowStop || this.adapter(serverId).plan.serverInfo.minecraftVersion !== "26.3")) ||
          (body.settings.resticRetainCount !== undefined && !body.settings.restic)) {
        throw new DomainError(400, "VALIDATION_ERROR", "计划时间或 IANA 时区无效", "invalid-schedule-settings");
      }
      const record = await this.load(serverId);
      if (body.revision !== record.revision) throw new DomainError(409, "SCHEDULE_REVISION_CONFLICT", "计划已变化，请刷新后重新确认", "schedule-revision-conflict");
      if (record.settings.enabled && record.runs.some((run) => run.state === "submitted" && ["queued", "running"].includes(this.operations.get(run.operationId!)?.state ?? ""))) {
        throw new DomainError(409, "OPERATION_CONFLICT", "计划备份尚未结束", "scheduled-backup-active");
      }
      const timezone = new Intl.DateTimeFormat("en-US", { timeZone: body.settings.timezone }).resolvedOptions().timeZone;
      if (!(timezone in record.daysByZone) && Object.keys(record.daysByZone).length >= 64) throw unsafe();
      const targetChanged = !sameResticTarget(record.settings.restic, body.settings.restic);
      if (body.settings.intervalMinutes === undefined) {
        delete record.intervalMinute;
        if (!body.settings.enabled) delete record.dailyFrom;
        else if (!record.dailyFrom || timezone !== record.settings.timezone || record.settings.localTime !== body.settings.localTime || targetChanged) {
          const slot = localSlotFormatter(timezone)(this.clock.now());
          record.dailyFrom = calendarDate(calendarDay(slot.localDate) + (slot.localTime > body.settings.localTime ? 1 : 0));
        }
      }
      else if (record.settings.intervalMinutes !== body.settings.intervalMinutes || record.settings.enabled !== body.settings.enabled ||
          targetChanged) {
        record.intervalMinute = Math.floor(this.clock.now().getTime() / 60_000);
      }
      if (body.settings.intervalMinutes !== undefined) delete record.dailyFrom;
      record.settings = { ...body.settings, timezone };
      record.revision = hash(randomUUID());
      await this.save(record);
      return this.scheduleView(record);
    }));
  }
  async initialize(check = () => {}): Promise<void> {
    check();
    await this.serialize(async () => {
      for (const adapter of this.registry.list()) {
        check();
        if (this.registry.getLocal(adapter.serverId)?.plan.serverInfo.type !== "vanilla") continue;
        try {
          const record = await this.load(adapter.serverId);
          let changed = false;
          for (const run of record.runs) {
            if (!["claimed", "submitted"].includes(run.state)) continue;
            this.recordRecoveredOutcome(record, run, this.receiptFor(record, run));
            changed = true;
          }
          check(); if (changed) await this.save(record); check();
        } catch { /* Isolate corrupt plans: GET remains 409; lifecycle/recovery APIs stay reachable. */ }
      }
    });
    check();
  }
  start(): void {
    if (this.#timer || this.#closed) return;
    this.#timer = setInterval(() => {
      if (this.#tickPending || this.#closed) return;
      this.#tickPending = true;
      void this.tick().catch(() => {}).finally(() => { this.#tickPending = false; });
    }, 15_000);
    this.#timer.unref();
  }
  async close(): Promise<void> {
    this.#closed = true; clearInterval(this.#timer); await this.#tail;
    await Promise.all([...this.#submitted].map((id) => new Promise<void>((resolve) => {
      // Waiting work cannot execute once closed and must not hold shutdown
      // open behind another operation. Its receipt remains for restart.
      const terminal = () => {
        const operation = this.operations.get(id);
        return operation?.state !== "running" && (operation?.state !== "queued" || operation.step === "waiting");
      };
      if (terminal()) { resolve(); return; }
      const unsubscribe = this.operations.subscribe((operation) => { if (operation.id === id && terminal()) { unsubscribe(); resolve(); } });
      if (terminal()) { unsubscribe(); resolve(); }
    })));
  }
  async tick(): Promise<void> {
    return this.serialize(async () => {
      if (this.#closed) return;
      for (const adapter of this.registry.list()) {
        if (this.registry.getLocal(adapter.serverId)?.plan.serverInfo.type !== "vanilla") continue;
        // One unavailable instance does not stop other instances; invalid metadata remains untouched.
        try { await this.tickServer(adapter.serverId); } catch { /* get() exposes invalid state instead of fabricated success. */ }
      }
    });
  }
  private async tickServer(serverId: string): Promise<void> {
    const record = await this.load(serverId);
    let changed = false;
    const completed: BackupScheduleRun[] = [];
    for (const run of record.runs) {
      if (run.state === "claimed" && !run.operationId) {
        // A prior tick can persist the claim and operation, then fail to
        // save their link. Observe the original task without dispatching it.
        const receipt = this.receiptFor(record, run);
        if (receipt && (receipt.state === "queued" || receipt.state === "running")) {
          run.operationId = receipt.id;
          run.state = "submitted";
          this.#submitted.add(receipt.id);
        } else {
          this.recordRecoveredOutcome(record, run, receipt);
          if (receipt) this.#submitted.delete(receipt.id);
        }
        changed = true;
        continue;
      }
      if (run.state !== "submitted" || !run.operationId) continue;
      const outcome = this.operations.get(run.operationId);
      if (outcome && !["queued", "running"].includes(outcome.state)) {
        run.state = outcome.state === "succeeded" ? "succeeded" : outcome.state === "failed" ? "failed" : "interrupted";
        run.code = outcome.error?.code ?? null;
        this.recordMetrics(serverId, run, outcome);
        if (run.state === "succeeded" && run.restic && run.resticRetainCount !== undefined) completed.push(run);
        this.#submitted.delete(run.operationId);
        changed = true;
      }
    }
    if (changed) await this.save(record);
    for (const run of completed) await this.applyResticRetention(record, run);
    if (!record.settings.enabled) return;
    const now = this.clock.now();
    const { timezone, intervalMinutes } = record.settings;
    const localSlot = localSlotFormatter(timezone);
    const slot = localSlot(now);
    let missed = 0, missedSlot = slot, due = true;
    if (intervalMinutes === undefined) {
      const today = calendarDay(slot.localDate), scheduled = record.settings.localTime;
      const migrate = record.dailyFrom === undefined;
      // Existing records lack a reliable date for when their current policy
      // took effect. Start observing from the first eligible date we know.
      record.dailyFrom ??= calendarDate(today + (slot.localTime > scheduled ? 1 : 0));
      const consumed = record.daysByZone[timezone];
      const first = Math.max(calendarDay(record.dailyFrom), consumed ? calendarDay(consumed) + 1 : -Infinity);
      const latest = today - (slot.localTime < scheduled ? 1 : 0);
      if (latest < first) {
        if (migrate) await this.save(record);
        return;
      }
      due = slot.localTime === scheduled;
      missed = latest - first + (due ? 0 : 1);
      if (missed > 0) missedSlot = { localDate: calendarDate(latest - (due ? 1 : 0)), localTime: scheduled };
      record.daysByZone[timezone] = calendarDate(latest);
    } else {
      const minute = Math.floor(now.getTime() / 60_000), anchor = record.intervalMinute!;
      const periods = Math.floor((minute - anchor) / intervalMinutes);
      if (periods < 1) return;
      record.intervalMinute = anchor + periods * intervalMinutes;
      due = minute === record.intervalMinute;
      missed = periods - (due ? 1 : 0);
      if (missed > 0) missedSlot = localSlot(new Date((record.intervalMinute - (due ? intervalMinutes : 0)) * 60_000));
    }
    const overrun = record.runs.some(run => run.state === "submitted");
    const run: BackupScheduleRun = { id: randomUUID(), ...slot, timezone,
      claimedAt: now.toISOString(), operationId: null, state: "claimed", code: null };
    if (intervalMinutes !== undefined) run.intervalMinutes = intervalMinutes;
    if (record.settings.restic) run.restic = record.settings.restic;
    if (record.settings.resticRetainCount !== undefined) run.resticRetainCount = record.settings.resticRetainCount;
    if (missed > 0) record.runs.unshift({ ...run, ...missedSlot, id: randomUUID(),
      state: "skipped", code: "BACKUP_SCHEDULE_MISSED", missedSlots: missed });
    if (overrun) {
      run.state = "skipped";
      run.code = "BACKUP_SCHEDULE_OVERRUN";
    }
    if (due) record.runs.unshift(run);
    while (record.runs.length > 30) {
      const oldestFinished = record.runs.findLastIndex(item => item.state !== "submitted" && item.state !== "claimed");
      if (oldestFinished > 0) record.runs.splice(oldestFinished, 1);
      else record.runs.pop();
    }
    // Claim is consumed even if submission fails or Manager stops immediately after this write.
    await this.save(record);
    if (!due || overrun) return;
    try {
      if (!this.active(serverId)) throw new DomainError(409, "NO_ACTIVE_WORLD", "没有可计划备份的活动世界");
      const assertActive = async () => {
        const current = await this.load(serverId);
        if (record.rootIdentity !== current.rootIdentity) throw unsafe();
        if (!current.settings.enabled || current.revision !== record.revision) {
          throw new DomainError(409, "SCHEDULE_REVISION_CONFLICT", "The scheduled backup settings changed before execution.");
        }
        if (this.#closed) throw new DomainError(409, "SCHEDULE_CLOSED", "管理器正在关闭，未启动计划备份");
        if (!this.active(serverId)) throw new DomainError(409, "NO_ACTIVE_WORLD", "没有可计划备份的活动世界");
      };
      await assertActive();
      if (record.settings.restic && !this.submitRestic) {
        throw new DomainError(409, "BACKUP_ENGINE_UNAVAILABLE", "The scheduled restic engine is unavailable.");
      }
      const operation = record.settings.restic
        ? await this.submitRestic!(serverId, record.settings.restic, run.id, assertActive)
        : await this.backups.queueScheduledWorldBackup(serverId, legacyRequest(run, record.settings.allowStop), run.id, assertActive);
      run.operationId = operation.id; run.state = "submitted";
      this.#submitted.add(operation.id);
    } catch (error) { run.state = "skipped"; run.code = error instanceof DomainError ? error.code : "SCHEDULE_SUBMISSION_FAILED"; }
    await this.save(record);
  }

  private async applyResticRetention(record: StoredSchedule, run: BackupScheduleRun): Promise<void> {
    if (!this.retainRestic || this.#closed || !record.settings.enabled || record.resticRetentionReviewRequired ||
        !run.restic || !run.operationId || run.resticRetainCount === undefined ||
        !sameResticTarget(record.settings.restic, run.restic) || record.settings.resticRetainCount !== run.resticRetainCount) return;
    run.resticRetention = { state: "pending", removed: 0, code: null };
    record.resticRetentionReviewRequired = true;
    record.resticRetentionReviewTarget = structuredClone(run.restic);
    await this.save(record);
    try {
      const removed = await this.retainRestic(record.serverId, run.restic, run.operationId, run.resticRetainCount);
      run.resticRetention = { state: "completed", removed, code: null };
      delete record.resticRetentionReviewRequired;
      delete record.resticRetentionReviewTarget;
    } catch (error) {
      const code = error instanceof DomainError ? error.code : "BACKUP_RETENTION_UNKNOWN";
      const unknown = code === "BACKUP_RETENTION_UNKNOWN";
      run.resticRetention = { state: unknown ? "unknown" : "blocked", removed: 0, code };
      if (!unknown) {
        delete record.resticRetentionReviewRequired;
        delete record.resticRetentionReviewTarget;
      }
    }
    await this.save(record);
  }
}
