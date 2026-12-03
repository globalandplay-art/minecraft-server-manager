import { type Static, Type, type TSchema } from "@sinclair/typebox";

const strictObject = <T extends Record<string, TSchema>>(properties: T) =>
  Type.Object(properties, { additionalProperties: false });

export const modeSchema = Type.Union([Type.Literal("mock"), Type.Literal("local")]);
export type Mode = Static<typeof modeSchema>;

export const timestampSchema = Type.String({
  pattern: "^\\d{4}-\\d{2}-\\d{2}T\\d{2}:\\d{2}:\\d{2}(?:\\.\\d{3})?Z$"
});

export const featureStateSchema = strictObject({
  implemented: Type.Boolean(),
  phase: Type.Integer({ minimum: 1, maximum: 7 })
});
export type FeatureState = Static<typeof featureStateSchema>;

export const featuresSchema = strictObject({
  dashboard: featureStateSchema,
  servers: featureStateSchema,
  lifecycle: featureStateSchema,
  console: featureStateSchema,
  worlds: featureStateSchema,
  backups: featureStateSchema,
  players: featureStateSchema,
  properties: featureStateSchema,
  addons: featureStateSchema,
  performance: featureStateSchema,
  crashAnalysis: featureStateSchema,
  remoteAccess: featureStateSchema
});
export type Features = Static<typeof featuresSchema>;

export const serverTypeSchema = Type.Union([
  Type.Literal("vanilla"),
  Type.Literal("paper"),
  Type.Literal("spigot"),
  Type.Literal("purpur"),
  Type.Literal("fabric"),
  Type.Literal("forge"),
  Type.Literal("neoforge"),
  Type.Literal("unknown")
]);
export type ServerType = Static<typeof serverTypeSchema>;

export const serverInfoSchema = strictObject({
  id: Type.String({ pattern: "^[a-z0-9](?:[a-z0-9-]{0,62})$" }),
  name: Type.String({ minLength: 1, maxLength: 128 }),
  type: serverTypeSchema,
  minecraftVersion: Type.Union([Type.String({ minLength: 1, maxLength: 64 }), Type.Null()]),
  java: strictObject({
    runtimeVersion: Type.Union([Type.String({ minLength: 1, maxLength: 64 }), Type.Null()]),
    requiredMajor: Type.Union([Type.Integer({ minimum: 1 }), Type.Null()])
  }),
  detection: strictObject({
    confidence: Type.Union([
      Type.Literal("high"),
      Type.Literal("medium"),
      Type.Literal("low")
    ]),
    evidence: Type.Array(Type.String({ minLength: 1, maxLength: 128 }), { maxItems: 32 }),
    warnings: Type.Array(Type.String({ minLength: 1, maxLength: 256 }), { maxItems: 32 })
  })
});
export type ServerInfo = Static<typeof serverInfoSchema>;

export const capabilitiesSchema = strictObject({
  mods: Type.Boolean(),
  plugins: Type.Boolean(),
  rcon: Type.Boolean(),
  console: Type.Boolean(),
  backup: Type.Boolean(),
  worlds: Type.Boolean(),
  properties: Type.Boolean()
});
export type Capabilities = Static<typeof capabilitiesSchema>;

export const actionAvailabilitySchema = Type.Union([
  strictObject({ allowed: Type.Literal(true), reason: Type.Null() }),
  strictObject({
    allowed: Type.Literal(false),
    reason: Type.String({ minLength: 1, maxLength: 128 })
  })
]);
export type ActionAvailability = Static<typeof actionAvailabilitySchema>;

export const readinessSchema = strictObject({
  start: actionAvailabilitySchema,
  stop: actionAvailabilitySchema,
  restart: actionAvailabilitySchema,
  commands: actionAvailabilitySchema,
  backup: actionAvailabilitySchema,
  restore: actionAvailabilitySchema,
  worldChanges: actionAvailabilitySchema,
  addonChanges: actionAvailabilitySchema,
  propertiesChanges: actionAvailabilitySchema,
  commandTransport: Type.Union([
    Type.Literal("rcon"),
    Type.Literal("stdin"),
    Type.Literal("unavailable")
  ])
});
export type Readiness = Static<typeof readinessSchema>;

export const serverStatusSchema = strictObject({
  state: Type.Union([
    Type.Literal("stopped"),
    Type.Literal("starting"),
    Type.Literal("running"),
    Type.Literal("stopping"),
    Type.Literal("crashed"),
    Type.Literal("unknown")
  ]),
  ownership: Type.Union([
    Type.Literal("managed"),
    Type.Literal("external"),
    Type.Literal("none"),
    Type.Literal("unknown")
  ]),
  source: Type.Union([
    Type.Literal("mock"),
    Type.Literal("process"),
    Type.Literal("status-query")
  ]),
  observedAt: timestampSchema,
  activeOperationId: Type.Union([Type.String({ minLength: 1, maxLength: 128 }), Type.Null()]),
  recoveryRequired: Type.Boolean()
});
export type ServerStatus = Static<typeof serverStatusSchema>;

export const serverSummarySchema = strictObject({
  server: serverInfoSchema,
  capabilities: capabilitiesSchema,
  status: serverStatusSchema,
  readiness: readinessSchema
});
export type ServerSummary = Static<typeof serverSummarySchema>;

export const metricSourceSchema = Type.Union([
  Type.Literal("mock"),
  Type.Literal("process"),
  Type.Literal("filesystem"),
  Type.Literal("status-query"),
  Type.Literal("rcon"),
  Type.Literal("log"),
  Type.Literal("plugin"),
  Type.Literal("jmx")
]);
export type MetricSource = Static<typeof metricSourceSchema>;

const metric = <T extends TSchema>(value: T) =>
  Type.Union([
    strictObject({
      status: Type.Literal("available"),
      value,
      source: metricSourceSchema,
      sampledAt: timestampSchema
    }),
    strictObject({
      status: Type.Literal("unavailable"),
      value: Type.Null(),
      source: Type.Null(),
      sampledAt: Type.Null(),
      reason: Type.String({ minLength: 1, maxLength: 128 })
    }),
    strictObject({
      status: Type.Literal("stale"),
      value,
      source: metricSourceSchema,
      sampledAt: timestampSchema,
      reason: Type.String({ minLength: 1, maxLength: 128 })
    })
  ]);

export const playersMetricSchema = metric(strictObject({
  online: Type.Integer({ minimum: 0 }),
  max: Type.Integer({ minimum: 0 })
}));
export const numberMetricSchema = metric(Type.Number({ minimum: 0 }));
export const cpuMetricSchema = metric(Type.Number({ minimum: 0, maximum: 100 }));
export const ramMetricSchema = metric(strictObject({
  rssBytes: Type.Integer({ minimum: 0 })
}));
export const diskMetricSchema = metric(strictObject({
  totalBytes: Type.Integer({ minimum: 0 }),
  freeBytes: Type.Integer({ minimum: 0 }),
  usedBytes: Type.Integer({ minimum: 0 })
}));
export const uptimeMetricSchema = metric(Type.Integer({ minimum: 0 }));

export const metricsSchema = strictObject({
  players: playersMetricSchema,
  tps: numberMetricSchema,
  mspt: numberMetricSchema,
  cpu: cpuMetricSchema,
  ram: ramMetricSchema,
  disk: diskMetricSchema,
  uptime: uptimeMetricSchema
});
export type Metrics = Static<typeof metricsSchema>;


export const worldFieldSourceSchema = Type.Union([
  Type.Literal("level-dat"),
  Type.Literal("world-data"),
  Type.Literal("server-properties"),
  Type.Literal("filesystem"),
  Type.Null()
]);
export type WorldFieldSource = Static<typeof worldFieldSourceSchema>;

export const worldDimensionSchema = strictObject({
  id: Type.String({
    minLength: 1,
    maxLength: 256,
    pattern: "^[a-z0-9_.-]+:[a-z0-9_./-]+$"
  }),
  kind: Type.Union([
    Type.Literal("overworld"),
    Type.Literal("nether"),
    Type.Literal("end"),
    Type.Literal("custom")
  ])
});
export type WorldDimension = Static<typeof worldDimensionSchema>;

const worldBooleanMetric = metric(Type.Boolean());
const worldIntegerMetric = metric(Type.Integer({ minimum: 0 }));

export const worldInfoSchema = strictObject({
  worldId: Type.String({ minLength: 1, maxLength: 128, pattern: "^[a-z0-9-]+$" }),
  worldRevision: Type.Optional(Type.Union([Type.String({ pattern: "^[0-9a-f]{64}$" }), Type.Null()])),
  active: Type.Boolean(),
  dimensions: Type.Array(worldDimensionSchema, { minItems: 1, maxItems: 256 }),
  name: metric(Type.String({ minLength: 1, maxLength: 128 })),
  seed: metric(Type.String({
    minLength: 1,
    maxLength: 20,
    pattern: "^-?(?:0|[1-9][0-9]{0,18})$"
  })),
  minecraftVersion: metric(Type.String({ minLength: 1, maxLength: 64 })),
  sizeBytes: worldIntegerMetric,
  difficulty: metric(Type.Union([
    Type.Literal("peaceful"),
    Type.Literal("easy"),
    Type.Literal("normal"),
    Type.Literal("hard")
  ])),
  gameMode: metric(Type.Union([
    Type.Literal("survival"),
    Type.Literal("creative"),
    Type.Literal("adventure"),
    Type.Literal("spectator")
  ])),
  hardcore: worldBooleanMetric,
  pvp: worldBooleanMetric,
  viewDistance: worldIntegerMetric,
  simulationDistance: worldIntegerMetric,
  fieldSources: strictObject({
    name: worldFieldSourceSchema,
    seed: worldFieldSourceSchema,
    minecraftVersion: worldFieldSourceSchema,
    sizeBytes: worldFieldSourceSchema,
    difficulty: worldFieldSourceSchema,
    gameMode: worldFieldSourceSchema,
    hardcore: worldFieldSourceSchema,
    pvp: worldFieldSourceSchema,
    viewDistance: worldFieldSourceSchema,
    simulationDistance: worldFieldSourceSchema
  })
});
export type WorldInfo = Static<typeof worldInfoSchema>;

export const activitySchema = strictObject({
  id: Type.String({ minLength: 1, maxLength: 128 }),
  occurredAt: timestampSchema,
  kind: Type.Union([Type.Literal("info"), Type.Literal("warning"), Type.Literal("error")]),
  message: Type.String({ minLength: 1, maxLength: 512 }),
  operationId: Type.Union([Type.String({ minLength: 1, maxLength: 128 }), Type.Null()])
});
export type Activity = Static<typeof activitySchema>;

export const alertSchema = strictObject({
  code: Type.String({ minLength: 1, maxLength: 128 }),
  message: Type.String({ minLength: 1, maxLength: 512 })
});
export type Alert = Static<typeof alertSchema>;

export const overviewSchema = strictObject({
  summary: serverSummarySchema,
  metrics: metricsSchema,
  activity: Type.Array(activitySchema, { maxItems: 20 }),
  alerts: Type.Array(alertSchema, { maxItems: 20 })
});
export type Overview = Static<typeof overviewSchema>;

export const responseMetaSchema = strictObject({
  requestId: Type.String({ minLength: 1, maxLength: 128 }),
  generatedAt: timestampSchema,
  mode: modeSchema
});
export type ResponseMeta = Static<typeof responseMetaSchema>;

export const playerSchema = strictObject({
  id: Type.String({ minLength: 1, maxLength: 128 }),
  uuid: Type.Union([Type.String({ format: "uuid" }), Type.Null()]),
  name: Type.String({ pattern: "^[A-Za-z0-9_]{1,16}$" }),
  online: Type.Boolean()
});
export type Player = Static<typeof playerSchema>;
export const playersDataSchema = Type.Union([
  strictObject({ availability: Type.Literal("available"), completeness: Type.Literal("full"),
    items: Type.Array(playerSchema, { maxItems: 10000 }), sampledAt: timestampSchema, reason: Type.Null() }),
  strictObject({ availability: Type.Literal("unavailable"), completeness: Type.Literal("unknown"),
    items: Type.Array(playerSchema, { maxItems: 0 }), sampledAt: Type.Null(), reason: Type.String({ minLength: 1, maxLength: 128 }) })
]);
export const playersResponseSchema = strictObject({ data: playersDataSchema, meta: responseMetaSchema });
export type PlayersData = Static<typeof playersDataSchema>;
export type PlayersResponse = Static<typeof playersResponseSchema>;

export const healthDataSchema = strictObject({
  status: Type.Literal("ok"),
  apiVersion: Type.Literal("1"),
  features: featuresSchema
});
export type HealthData = Static<typeof healthDataSchema>;

export const healthResponseSchema = strictObject({
  data: healthDataSchema,
  meta: responseMetaSchema
});
export type HealthResponse = Static<typeof healthResponseSchema>;

export const serversResponseSchema = strictObject({
  data: strictObject({ items: Type.Array(serverSummarySchema) }),
  meta: responseMetaSchema
});
export type ServersResponse = Static<typeof serversResponseSchema>;

// Local registration only: Java is selected from a trusted existing profile.
// Neither arbitrary executable paths nor launch arguments are accepted.
export const registrationDraftSchema = strictObject({
  id: Type.String({ pattern: '^[a-z0-9](?:[a-z0-9-]{0,62})$' }),
  name: Type.String({ minLength: 1, maxLength: 128 }),
  root: Type.String({ minLength: 3, maxLength: 4096 }),
  jarFile: Type.String({ minLength: 5, maxLength: 128 }),
  javaProfileId: Type.String({ minLength: 1, maxLength: 63 })
});
export type RegistrationDraft = Static<typeof registrationDraftSchema>;
export const registrationCatalogResponseSchema = strictObject({
  data: strictObject({
    profiles: Type.Array(strictObject({ id: Type.String(), name: Type.String() }), { maxItems: 1000 }),
    pending: Type.Array(strictObject({ id: Type.String(), name: Type.String() }), { maxItems: 1000 })
  }), meta: responseMetaSchema
});
export type RegistrationCatalogResponse = Static<typeof registrationCatalogResponseSchema>;
export const registrationPreviewResponseSchema = strictObject({
  data: strictObject({ token: Type.String({ format: 'uuid' }), server: serverInfoSchema,
    eulaAccepted: Type.Boolean(), lifecycleSupported: Type.Boolean(), restartRequired: Type.Boolean() }),
  meta: responseMetaSchema
});
export type RegistrationPreviewResponse = Static<typeof registrationPreviewResponseSchema>;
export const registrationSaveRequestSchema = strictObject({ token: Type.String({ format: 'uuid' }), confirm: Type.Literal(true) });
export type RegistrationSaveRequest = Static<typeof registrationSaveRequestSchema>;
export const registrationSaveResponseSchema = strictObject({
  data: strictObject({ id: Type.String(), name: Type.String(), restartRequired: Type.Boolean(),
    loaded: Type.Optional(Type.Boolean()), loadErrorCode: Type.Optional(Type.Union([Type.String(), Type.Null()])) }), meta: responseMetaSchema
});
export type RegistrationSaveResponse = Static<typeof registrationSaveResponseSchema>;
export const registrationRemoveResponseSchema = strictObject({
  data: strictObject({ id: Type.String(), removed: Type.Literal(true), filesPreserved: Type.Literal(true),
    unloaded: Type.Boolean(), restartRequired: Type.Boolean(), unloadErrorCode: Type.Union([Type.String(), Type.Null()]) }), meta: responseMetaSchema
});
export type RegistrationRemoveResponse = Static<typeof registrationRemoveResponseSchema>;

export const serverResponseSchema = strictObject({
  data: serverSummarySchema,
  meta: responseMetaSchema
});
export type ServerResponse = Static<typeof serverResponseSchema>;

export const overviewResponseSchema = strictObject({
  data: overviewSchema,
  meta: responseMetaSchema
});
export type OverviewResponse = Static<typeof overviewResponseSchema>;

export const worldsResponseSchema = strictObject({
  data: strictObject({ items: Type.Array(worldInfoSchema, { maxItems: 1000 }) }),
  meta: responseMetaSchema
});
export type WorldsResponse = Static<typeof worldsResponseSchema>;

// V2 identity is deliberately separate from legacy name-derived world IDs.
export const worldLibraryEntrySchema = strictObject({
  worldId: Type.String({ pattern: "^worldv2-[0-9a-f]{8}-[0-9a-f]{4}-4[0-9a-f]{3}-[89ab][0-9a-f]{3}-[0-9a-f]{12}$" }),
  levelName: Type.String({ minLength: 1, maxLength: 128 }),
  state: Type.Union([Type.Literal("present"), Type.Literal("retired")]),
  origin: Type.Union([Type.Literal("legacy-observation"), Type.Literal("import"), Type.Literal("generation")]),
  createdAt: timestampSchema,
  legacySlotId: Type.Union([Type.String({ pattern: "^world-[0-9a-f]{24}$" }), Type.Null()]),
  legacyBackupAssociation: Type.Literal("unverified")
});
export type WorldLibraryEntry = Static<typeof worldLibraryEntrySchema>;
export const worldLibraryResponseSchema = strictObject({ data: strictObject({
  serverId: Type.String(),
  state: Type.Union([Type.Literal("ready"), Type.Literal("inspection-required")]),
  reason: Type.Union([Type.Literal("identity-unverified"), Type.Null()]),
  revision: Type.Union([Type.String({ pattern: "^[0-9a-f]{64}$" }), Type.Null()]),
  activeWorldId: Type.Union([worldLibraryEntrySchema.properties.worldId, Type.Null()]),
  items: Type.Array(worldLibraryEntrySchema, { maxItems: 1000 }),
  mutationsAvailable: Type.Boolean(),
  activationAvailable: Type.Optional(Type.Boolean()),
  stoppedRevisionInspectionAvailable: Type.Optional(Type.Boolean()),
  stoppedRevisionInspectionWorldId: Type.Optional(worldLibraryEntrySchema.properties.worldId)
}), meta: responseMetaSchema });
export type WorldLibraryResponse = Static<typeof worldLibraryResponseSchema>;

export const worldArchiveRequestSchema = strictObject({
  worldId: Type.String({ pattern: "^world-[a-f0-9]{24}$" }),
  confirmWorldName: Type.String({ minLength: 1, maxLength: 128 }),
  worldRevision: Type.String({ pattern: "^[a-f0-9]{64}$" }),
  intent: Type.Literal("archive-world-set"),
  allowStop: Type.Boolean()
});
export type WorldArchiveRequest = Static<typeof worldArchiveRequestSchema>;
export const worldArchiveInfoSchema = strictObject({
  id: Type.String({ pattern: "^[a-f0-9-]{36}$" }),
  operationId: Type.String({ pattern: "^[a-f0-9-]{36}$" }),
  worldId: Type.String({ pattern: "^world-[a-f0-9]{24}$" }),
  name: Type.String({ minLength: 1, maxLength: 128 }),
  createdAt: timestampSchema,
  guardBackupId: Type.String({ pattern: "^[a-f0-9-]{36}$" }),
  minecraftVersion: Type.String({ minLength: 1, maxLength: 64 }),
  fileCount: Type.Integer({ minimum: 1 }),
  sizeBytes: Type.Integer({ minimum: 0 }),
  checksumSha256: Type.String({ pattern: "^[a-f0-9]{64}$" })
});
export type WorldArchiveInfo = Static<typeof worldArchiveInfoSchema>;
export const worldArchivesResponseSchema = strictObject({
  data: strictObject({ items: Type.Array(worldArchiveInfoSchema, { maxItems: 1000 }) }),
  meta: responseMetaSchema
});
export type WorldArchivesResponse = Static<typeof worldArchivesResponseSchema>;

export const worldCreatePlanRequestSchema = strictObject({
  name: Type.String({ minLength: 1, maxLength: 64 }),
  seed: Type.String({ maxLength: 20, pattern: "^(?:|-?(?:0|[1-9][0-9]*))$" })
});
export type WorldCreatePlanRequest = Static<typeof worldCreatePlanRequestSchema>;
export const worldCreateRequestSchema = strictObject({
  ...worldCreatePlanRequestSchema.properties,
  confirmWorldName: Type.String({ minLength: 1, maxLength: 128 }),
  worldRevision: Type.String({ pattern: "^[a-f0-9]{64}$" }),
  allowStop: Type.Boolean()
});
export type WorldCreateRequest = Static<typeof worldCreateRequestSchema>;
export const worldCreatePlanResponseSchema = strictObject({
  data: strictObject({
    serverId: serverInfoSchema.properties.id,
    name: Type.String({ minLength: 1, maxLength: 64 }),
    seed: Type.Union([Type.String({ maxLength: 20 }), Type.Null()]),
    minecraftVersion: Type.String({ minLength: 1, maxLength: 64 }),
    currentWorldName: Type.String({ minLength: 1, maxLength: 128 }),
    worldRevision: Type.Union([Type.String({ pattern: "^[a-f0-9]{64}$" }), Type.Null()]),
    requiresStop: Type.Boolean(),
    generation: Type.Literal("on-explicit-start"),
    executionAvailable: Type.Boolean()
  }),
  meta: responseMetaSchema
});
export type WorldCreatePlanResponse = Static<typeof worldCreatePlanResponseSchema>;

export const backupScopeSchema = Type.Union([Type.Literal("world-set"), Type.Literal("server-snapshot")]);
export type BackupScope = Static<typeof backupScopeSchema>;
export const backupInfoSchema = strictObject({
  id: Type.String({ minLength: 1, maxLength: 128 }),
  serverId: Type.String({ pattern: "^[a-z0-9](?:[a-z0-9-]{0,62})$" }),
  scope: backupScopeSchema,
  kind: Type.Union([Type.Literal("manual"), Type.Literal("auto"), Type.Literal("snapshot")]),
  label: Type.Union([Type.String({ minLength: 1, maxLength: 128 }), Type.Null()]),
  state: Type.Literal("complete"),
  pinned: Type.Boolean(),
  createdAt: timestampSchema,
  minecraftVersion: Type.Union([Type.String({ minLength: 1, maxLength: 64 }), Type.Null()]),
  serverType: serverTypeSchema,
  includedRoots: Type.Array(Type.String({ minLength: 1, maxLength: 128 }), { minItems: 1, maxItems: 64 }),
  fileCount: Type.Integer({ minimum: 1 }),
  sizeBytes: Type.Integer({ minimum: 0 }),
  checksumSha256: Type.String({ pattern: "^[0-9a-f]{64}$" }),
  wasRunning: Type.Boolean(),
  restarted: Type.Boolean(),
  downtimeMs: Type.Union([Type.Integer({ minimum: 0 }), Type.Null()])
});
export type BackupInfo = Static<typeof backupInfoSchema>;

export const backupCreateRequestSchema = strictObject({
  scope: backupScopeSchema,
  label: Type.Optional(Type.String({ minLength: 1, maxLength: 128 })),
  allowStop: Type.Boolean()
});
export type BackupCreateRequest = Static<typeof backupCreateRequestSchema>;

const resticScheduleTargetSchema = strictObject({
  repositoryId: Type.String({ pattern: "^[a-f0-9]{64}$" }),
  directoryIdentity: Type.String({ pattern: "^[a-f0-9]{64}$" }),
  worldId: worldLibraryEntrySchema.properties.worldId,
});
const resticBackupMetricsSchema = strictObject({
  durationMs: Type.Integer({ minimum: 0 }),
  processedBytes: Type.Integer({ minimum: 0 }),
  transferredBytes: Type.Integer({ minimum: 0 }),
});
const legacyBackupMetricsSchema = strictObject({
  durationMs: Type.Integer({ minimum: 0 }),
  sizeBytes: Type.Integer({ minimum: 0 }),
  wasRunning: Type.Boolean(),
  worldId: Type.Optional(worldLibraryEntrySchema.properties.worldId),
});
export const backupScheduleSettingsSchema = strictObject({
  enabled: Type.Boolean(),
  localTime: Type.String({ pattern: "^(?:[01][0-9]|2[0-3]):[0-5][0-9]$" }),
  timezone: Type.String({ minLength: 1, maxLength: 64 }),
  allowStop: Type.Boolean(),
  intervalMinutes: Type.Optional(Type.Integer({ minimum: 1, maximum: 1440 })),
  restic: Type.Optional(resticScheduleTargetSchema),
  resticRetainCount: Type.Optional(Type.Integer({ minimum: 1, maximum: 100 })),
});
export type BackupScheduleSettings = Static<typeof backupScheduleSettingsSchema>;
export const backupScheduleUpdateSchema = strictObject({
  revision: Type.String({ pattern: "^[a-f0-9]{64}$" }),
  settings: backupScheduleSettingsSchema
});
export type BackupScheduleUpdate = Static<typeof backupScheduleUpdateSchema>;
export const backupScheduleRetentionReviewRequestSchema = strictObject({
  revision: backupScheduleUpdateSchema.properties.revision,
  confirm: Type.Literal(true),
});
export type BackupScheduleRetentionReviewRequest = Static<typeof backupScheduleRetentionReviewRequestSchema>;
export const backupScheduleRunSchema = strictObject({
  id: Type.String({ pattern: "^[a-f0-9-]{36}$" }),
  localDate: Type.String({ pattern: "^[0-9]{4}-[0-9]{2}-[0-9]{2}$" }),
  timezone: Type.String({ minLength: 1, maxLength: 64 }),
  localTime: Type.String({ pattern: "^(?:[01][0-9]|2[0-3]):[0-5][0-9]$" }),
  claimedAt: timestampSchema,
  intervalMinutes: Type.Optional(Type.Integer({ minimum: 1, maximum: 1440 })),
  missedSlots: Type.Optional(Type.Integer({ minimum: 1, maximum: Number.MAX_SAFE_INTEGER })),
  restic: Type.Optional(resticScheduleTargetSchema),
  resticMetrics: Type.Optional(resticBackupMetricsSchema),
  legacyMetrics: Type.Optional(legacyBackupMetricsSchema),
  resticRetainCount: Type.Optional(Type.Integer({ minimum: 1, maximum: 100 })),
  resticRetention: Type.Optional(strictObject({
    state: Type.Union([Type.Literal("pending"), Type.Literal("completed"), Type.Literal("blocked"), Type.Literal("unknown")]),
    removed: Type.Integer({ minimum: 0, maximum: 32 }),
    code: Type.Union([Type.String({ maxLength: 128 }), Type.Null()]),
  })),
  operationId: Type.Union([Type.String({ pattern: "^[a-f0-9-]{36}$" }), Type.Null()]),
  state: Type.Union([Type.Literal("claimed"), Type.Literal("submitted"), Type.Literal("succeeded"), Type.Literal("failed"), Type.Literal("skipped"), Type.Literal("interrupted")]),
  code: Type.Union([Type.String({ maxLength: 128 }), Type.Null()])
});
export type BackupScheduleRun = Static<typeof backupScheduleRunSchema>;
export const backupScheduleResponseSchema = strictObject({
  data: strictObject({ revision: Type.String({ pattern: "^[a-f0-9]{64}$" }), settings: backupScheduleSettingsSchema,
    nextSlot: Type.Optional(strictObject({
      localDate: backupScheduleRunSchema.properties.localDate, localTime: backupScheduleRunSchema.properties.localTime,
    })),
    resticRetentionReviewRequired: Type.Optional(Type.Literal(true)),
    runs: Type.Array(backupScheduleRunSchema, { maxItems: 30 }) }),
  meta: responseMetaSchema
});
export type BackupScheduleResponse = Static<typeof backupScheduleResponseSchema>;

export const backupRetentionSettingsSchema = strictObject({ enabled: Type.Boolean(),
  retainCount: Type.Integer({ minimum: 1, maximum: 100 }), retainDays: Type.Integer({ minimum: 1, maximum: 365 }) });
export type BackupRetentionSettings = Static<typeof backupRetentionSettingsSchema>;
export const backupRetentionUpdateSchema = strictObject({ revision: Type.String({ pattern: "^[a-f0-9]{64}$" }), settings: backupRetentionSettingsSchema });
export type BackupRetentionUpdate = Static<typeof backupRetentionUpdateSchema>;
export const backupRetentionRunRequestSchema = strictObject({ revision: Type.String({ pattern: "^[a-f0-9]{64}$" }), intent: Type.Literal("apply-backup-retention") });
export type BackupRetentionRunRequest = Static<typeof backupRetentionRunRequestSchema>;
export const backupRetentionResultSchema = strictObject({ completedAt: timestampSchema,
  state: Type.Union([Type.Literal("completed"), Type.Literal("blocked"), Type.Literal("partial")]),
  code: Type.Union([Type.String({ maxLength: 128 }), Type.Null()]),
  removed: Type.Array(Type.String({ pattern: "^[a-f0-9-]{36}$" }), { maxItems: 1000 }),
  retained: Type.Array(strictObject({ id: Type.String({ maxLength: 128 }), reason: Type.String({ maxLength: 128 }) }), { maxItems: 1000 }) });
export type BackupRetentionResult = Static<typeof backupRetentionResultSchema>;
export const backupRetentionResponseSchema = strictObject({ data: strictObject({ revision: Type.String({ pattern: "^[a-f0-9]{64}$" }),
  settings: backupRetentionSettingsSchema, lastRun: Type.Union([backupRetentionResultSchema, Type.Null()]) }), meta: responseMetaSchema });
export type BackupRetentionResponse = Static<typeof backupRetentionResponseSchema>;

export const backupsResponseSchema = strictObject({
  data: strictObject({ items: Type.Array(backupInfoSchema, { maxItems: 1000 }), nextCursor: Type.Null(),
    stageWorldAvailable: Type.Optional(Type.Literal(true)), directRestoreBlocked: Type.Optional(Type.Literal(true)) }),
  meta: responseMetaSchema
});
export type BackupsResponse = Static<typeof backupsResponseSchema>;

export const backupParamsSchema = strictObject({
  serverId: Type.String({ pattern: "^[a-z0-9](?:[a-z0-9-]{0,62})$" }),
  backupId: Type.String({ pattern: "^[0-9a-f]{8}-[0-9a-f]{4}-[1-5][0-9a-f]{3}-[89ab][0-9a-f]{3}-[0-9a-f]{12}$" })
});
export type BackupParams = Static<typeof backupParamsSchema>;
export const restoreRequestSchema = strictObject({
  restoreScope: Type.Literal("world-set"),
  confirmWorldName: Type.String({ minLength: 1, maxLength: 128 }),
  worldRevision: Type.String({ pattern: "^[0-9a-f]{64}$" }),
  allowStop: Type.Literal(true),
  startAfterRestore: Type.Boolean()
});
export type RestoreRequest = Static<typeof restoreRequestSchema>;
export const rollbackRequestSchema = strictObject({
  confirmWorldName: Type.String({ minLength: 1, maxLength: 128 }),
  worldRevision: Type.String({ pattern: "^[0-9a-f]{64}$" }),
  startAfterRollback: Type.Boolean()
});
export type RollbackRequest = Static<typeof rollbackRequestSchema>;
export const restorePlanSchema = strictObject({
  worldName: Type.String({ minLength: 1, maxLength: 128 }),
  worldRevision: Type.String({ pattern: "^[0-9a-f]{64}$" }),
  backupId: Type.String({ minLength: 1, maxLength: 128 }),
  minecraftVersion: Type.String({ minLength: 1, maxLength: 64 }),
  sizeBytes: Type.Integer({ minimum: 0 }),
  rollbackAvailable: Type.Boolean()
});
export const restorePlanResponseSchema = strictObject({ data: restorePlanSchema, meta: responseMetaSchema });
export type RestorePlanResponse = Static<typeof restorePlanResponseSchema>;
export const restoreHistoryResponseSchema = strictObject({
  data: strictObject({ items: Type.Array(strictObject({ operationId: Type.String({ minLength: 1, maxLength: 128 }), backupId: Type.String({ minLength: 1, maxLength: 128 }),
    state: Type.String({ minLength: 1, maxLength: 32 }), rollbackAvailable: Type.Boolean() }), { maxItems: 1000 }) }), meta: responseMetaSchema
});
export type RestoreHistoryResponse = Static<typeof restoreHistoryResponseSchema>;
export const backupExportResponseSchema = strictObject({
  data: strictObject({
    backupId: Type.String({ minLength: 1, maxLength: 128 }),
    state: Type.Union([Type.Literal("available"), Type.Literal("ready")]),
    sizeBytes: Type.Union([Type.Integer({ minimum: 0 }), Type.Null()]),
    checksumSha256: Type.Union([Type.String({ pattern: "^[0-9a-f]{64}$" }), Type.Null()])
  }),
  meta: responseMetaSchema
});
export type BackupExportResponse = Static<typeof backupExportResponseSchema>;

export const resticConnectSchema = strictObject({
  directory: Type.String({ minLength: 3, maxLength: 1024 }),
  password: Type.String({ minLength: 1, maxLength: 1024 }),
  initialize: Type.Boolean(),
});
export const resticWorldRequestSchema = strictObject({ worldId: Type.String({ minLength: 1, maxLength: 80 }) });
const resticRepositoryIdentitySchema = strictObject({
  repositoryId: Type.String({ pattern: "^[a-f0-9]{64}$" }),
  directoryIdentity: Type.String({ pattern: "^[a-f0-9]{64}$" }),
});
export const resticDisconnectSchema = strictObject({ ...resticRepositoryIdentitySchema.properties, confirm: Type.Literal(true) });
export type ResticDisconnectRequest = Static<typeof resticDisconnectSchema>;
export const resticBackupRequestSchema = strictObject({ ...resticWorldRequestSchema.properties,
  expectedRepository: Type.Optional(resticRepositoryIdentitySchema) });
export type ResticBackupRequest = Static<typeof resticBackupRequestSchema>;
export const resticRestoreStageSchema = strictObject({ ...resticWorldRequestSchema.properties,
  snapshotId: Type.String({ pattern: "^[a-f0-9]{64}$" }) });
export const resticRestoreRequestSchema = strictObject({ ...resticRestoreStageSchema.properties,
  mode: Type.Optional(Type.Union([Type.Literal("replace"), Type.Literal("independent")])) });
export type ResticRestoreRequest = Static<typeof resticRestoreRequestSchema>;
const resticExportIdSchema = Type.String({ pattern: "^[0-9a-f]{8}-[0-9a-f]{4}-4[0-9a-f]{3}-[89ab][0-9a-f]{3}-[0-9a-f]{12}$" });
export const resticExportResponseSchema = strictObject({
  data: strictObject({ exportId: resticExportIdSchema }),
  meta: responseMetaSchema,
});
export type ResticExportResponse = Static<typeof resticExportResponseSchema>;
export const resticExportQuarantineRequestSchema = strictObject({ confirm: Type.Literal(true) });
export const resticExportQuarantineResponseSchema = strictObject({
  data: strictObject({ state: Type.Union([Type.Literal("quarantined"), Type.Literal("already-clear")]) }),
  meta: responseMetaSchema,
});
export type ResticExportQuarantineResponse = Static<typeof resticExportQuarantineResponseSchema>;
export const resticMaintenanceRequestSchema = strictObject({
  action: Type.Union([Type.Literal("prune"), Type.Literal("verify")]),
  ...resticRepositoryIdentitySchema.properties,
  confirm: Type.Literal(true),
});
export const resticMaintenanceResponseSchema = strictObject({ data: strictObject({
  state: Type.Union([Type.Literal("idle"), Type.Literal("pruning"), Type.Literal("checking"),
    Type.Literal("completed"), Type.Literal("verified"), Type.Literal("inspection-required")]),
  code: Type.Optional(Type.String({ pattern: "^[A-Z_]{1,64}$" })),
}), meta: responseMetaSchema });
export type ResticMaintenanceRequest = Static<typeof resticMaintenanceRequestSchema>;
export type ResticMaintenanceResponse = Static<typeof resticMaintenanceResponseSchema>;
export const resticStatusResponseSchema = strictObject({ data: strictObject({
  configured: Type.Boolean(), connected: Type.Boolean(),
  repositoryId: Type.Optional(Type.String({ pattern: "^[a-f0-9]{64}$" })),
  directoryIdentity: Type.Optional(Type.String({ pattern: "^[a-f0-9]{64}$" })),
}), meta: responseMetaSchema });
export const resticSnapshotsResponseSchema = strictObject({ data: strictObject({
  items: Type.Array(strictObject({ snapshotId: Type.String({ pattern: "^[a-f0-9]{64}$" }), createdAt: Type.String(),
    origin: Type.Optional(Type.Union([Type.Literal("manual"), Type.Literal("automatic"), Type.Literal("unknown")])),
    parentId: Type.Union([Type.String(), Type.Null()]),
    processedBytes: Type.Union([Type.Integer({ minimum: 0 }), Type.Null()]),
    transferredBytes: Type.Union([Type.Integer({ minimum: 0 }), Type.Null()]),
  })),
}), meta: responseMetaSchema });
export type ResticConnectRequest = Static<typeof resticConnectSchema>;
export type ResticStatusResponse = Static<typeof resticStatusResponseSchema>;
export type ResticSnapshotsResponse = Static<typeof resticSnapshotsResponseSchema>;

export const errorDetailsSchema = strictObject({
  fieldErrors: Type.Optional(Type.Record(Type.String(), Type.Array(Type.String()))),
  reason: Type.Optional(Type.String({ minLength: 1, maxLength: 256 }))
});

export const apiErrorResponseSchema = strictObject({
  error: strictObject({
    code: Type.String({ minLength: 1, maxLength: 128 }),
    message: Type.String({ minLength: 1, maxLength: 512 }),
    details: Type.Optional(errorDetailsSchema)
  }),
  meta: responseMetaSchema
});
export type ApiErrorResponse = Static<typeof apiErrorResponseSchema>;

export const serverParamsSchema = strictObject({
  serverId: Type.String({ pattern: "^[a-z0-9](?:[a-z0-9-]{0,62})$" })
});
export type ServerParams = Static<typeof serverParamsSchema>;
export const resticExportParamsSchema = strictObject({ ...serverParamsSchema.properties, exportId: resticExportIdSchema });

export const operationKindSchema = Type.Union([
  Type.Literal("start"),
  Type.Literal("stop"),
  Type.Literal("restart"),
  Type.Literal("backup"),
  Type.Literal("backup-export"),
  Type.Literal("restore"),
  Type.Literal("rollback"),
  Type.Literal("world-create"),
  Type.Literal("world-import"),
  Type.Literal("world-library-import"),
  Type.Literal("world-activate"),
  Type.Literal("world-replace"),
  Type.Literal("world-import-recovery"),
  Type.Literal("world-archive"),
  Type.Literal("properties-write"),
  Type.Literal("addon-change"),
  Type.Literal("whitelist-change")
]);
export type OperationKind = Static<typeof operationKindSchema>;

export const operationSchema = strictObject({
  id: Type.String({ minLength: 1, maxLength: 128 }),
  serverId: Type.String({ pattern: "^[a-z0-9](?:[a-z0-9-]{0,62})$" }),
  kind: operationKindSchema,
  state: Type.Union([
    Type.Literal("queued"),
    Type.Literal("running"),
    Type.Literal("succeeded"),
    Type.Literal("failed"),
    Type.Literal("interrupted")
  ]),
  step: Type.String({ minLength: 1, maxLength: 128 }),
  progress: Type.Union([Type.Number({ minimum: 0, maximum: 100 }), Type.Null()]),
  createdAt: timestampSchema,
  updatedAt: timestampSchema,
  result: Type.Union([
    strictObject({
      resourceId: Type.Union([Type.String({ minLength: 1, maxLength: 128 }), Type.Null()]),
      rollbackAvailable: Type.Boolean(),
      resticMetrics: Type.Optional(resticBackupMetricsSchema),
      legacyMetrics: Type.Optional(legacyBackupMetricsSchema),
      automaticResticTarget: Type.Optional(resticScheduleTargetSchema),
      restartRequired: Type.Optional(Type.Boolean())
    }),
    Type.Null()
  ]),
  error: Type.Union([
    strictObject({
      code: Type.String({ minLength: 1, maxLength: 128 }),
      message: Type.String({ minLength: 1, maxLength: 512 })
    }),
    Type.Null()
  ])
});
export type Operation = Static<typeof operationSchema>;
const queueItemsSchema = strictObject({
  items: Type.Array(operationSchema, { maxItems: 5 }),
});
const worldTaskSchema = strictObject({
  id: operationSchema.properties.id,
  kind: operationKindSchema,
  state: operationSchema.properties.state,
  step: operationSchema.properties.step,
  progress: operationSchema.properties.progress,
  updatedAt: timestampSchema,
  error: operationSchema.properties.error,
  metrics: Type.Optional(resticBackupMetricsSchema),
  legacyMetrics: Type.Optional(legacyBackupMetricsSchema),
});
export type WorldTask = Static<typeof worldTaskSchema>;
export const worldOperationQueueResponseSchema = strictObject({ data: strictObject({
  ...queueItemsSchema.properties,
  active: Type.Optional(Type.Union([worldTaskSchema, Type.Null()])),
  recent: Type.Optional(Type.Array(worldTaskSchema, { maxItems: 20 })),
}), meta: responseMetaSchema });
export type WorldOperationQueueResponse = Static<typeof worldOperationQueueResponseSchema>;
export const resticQueueResponseSchema = strictObject({ data: queueItemsSchema, meta: responseMetaSchema });
export type ResticQueueResponse = Static<typeof resticQueueResponseSchema>;

export const logEntrySchema = strictObject({
  id: Type.String({ minLength: 1, maxLength: 128 }),
  cursor: Type.String({ minLength: 1, maxLength: 256 }),
  timestamp: Type.Union([timestampSchema, Type.Null()]),
  level: Type.Union([
    Type.Literal("debug"),
    Type.Literal("info"),
    Type.Literal("warn"),
    Type.Literal("error"),
    Type.Literal("unknown")
  ]),
  text: Type.String({ maxLength: 8192 }),
  source: Type.Union([Type.Literal("latest.log"), Type.Literal("stderr")])
});
export type LogEntry = Static<typeof logEntrySchema>;

export const emptyRequestSchema = strictObject({});
export type EmptyRequest = Static<typeof emptyRequestSchema>;

export const commandRequestSchema = strictObject({
  command: Type.String({ minLength: 1, maxLength: 1024 })
});
export type CommandRequest = Static<typeof commandRequestSchema>;

export const lifecycleActionResponseSchema = strictObject({
  data: strictObject({ operation: operationSchema }),
  meta: responseMetaSchema
});
export type LifecycleActionResponse = Static<typeof lifecycleActionResponseSchema>;

const safePropertyKeys = ["max-players", "difficulty", "gamemode", "pvp", "online-mode", "view-distance", "simulation-distance", "motd"] as const;
const observedWhitelistKeys = ["white-list", "enforce-whitelist"] as const;
export const configurationDiscoverySchema = strictObject({
  files: Type.Array(strictObject({ id: Type.Literal('server-properties'), source: Type.Literal('server.properties'), format: Type.Literal('properties'), editable: Type.Boolean() }), { maxItems: 1 }),
  serverType: Type.String({ maxLength: 32 }), minecraftVersion: Type.String({ maxLength: 128 }),
  fileIdentity: Type.String({ minLength: 64, maxLength: 64 }), omittedCount: Type.Integer({ minimum: 0 }),
  items: Type.Array(strictObject({
    key: Type.String({ maxLength: 128 }), label: Type.String({ maxLength: 128 }), group: Type.String({ maxLength: 64 }),
    category: Type.Union([Type.Literal('core'), Type.Literal('known'), Type.Literal('unknown')]),
    rawValue: Type.String({ maxLength: 1024 }), value: Type.Union([Type.String({ maxLength: 1024 }), Type.Number(), Type.Boolean()]),
    inferredType: Type.Union([Type.Literal('boolean'), Type.Literal('number'), Type.Literal('string')]),
    source: Type.Literal('server.properties'), fileId: Type.Literal('server-properties'),
    ruleStatus: Type.Union([Type.Literal('verified'), Type.Literal('unverified')]), editable: Type.Boolean(), sensitive: Type.Boolean(), duplicate: Type.Boolean(),
    restartRequired: Type.Union([Type.Boolean(), Type.Null()]), reason: Type.Union([Type.String({ maxLength: 64 }), Type.Null()]), description: Type.String({ maxLength: 256 })
  }), { maxItems: 512 })
});
export type ConfigurationDiscovery = Static<typeof configurationDiscoverySchema>;
export const propertiesResponseSchema = strictObject({ data: strictObject({
  discovery: Type.Optional(configurationDiscoverySchema),
  fields: strictObject(Object.fromEntries([...safePropertyKeys.map((key) => [key, Type.Union([Type.String(), Type.Number(), Type.Boolean(), Type.Null()])]),
    ...observedWhitelistKeys.map((key) => [key, Type.Optional(Type.Union([Type.Boolean(), Type.Null()]))])])),
  revision: Type.String({ pattern: "^[a-f0-9]{64}$" }),
  fieldRules: strictObject(Object.fromEntries([...safePropertyKeys.map((key) => [key, strictObject({
    editable: Type.Boolean(), restartRequired: Type.Boolean(), reason: Type.Union([Type.String(), Type.Null()])
  })]), ...observedWhitelistKeys.map((key) => [key, Type.Optional(strictObject({
    editable: Type.Literal(false), restartRequired: Type.Literal(true), reason: Type.String()
  }))])]))
}), meta: responseMetaSchema });
export const propertiesWriteRequestSchema = strictObject({
  changes: Type.Object(Object.fromEntries(safePropertyKeys.filter((key) => key !== "view-distance" && key !== "simulation-distance")
    .map((key) => [key, Type.Optional(Type.String({ maxLength: 1024 }))])), { additionalProperties: false, minProperties: 1, maxProperties: 6 }),
  confirmOfflineIdentity: Type.Boolean()
});
export type PropertiesWriteRequest = Static<typeof propertiesWriteRequestSchema>;
export const propertiesWriteResponseSchema = strictObject({ data: strictObject({
  operation: operationSchema, restartRequired: Type.Literal(true), restartFields: Type.Array(Type.String(), { minItems: 1, maxItems: 6 })
}), meta: responseMetaSchema });
export type PropertiesResponse = Static<typeof propertiesResponseSchema>;
export type PropertiesWriteResponse = Static<typeof propertiesWriteResponseSchema>;
const whitelistReadFields = {
  executionMode: Type.Optional(Type.Literal("direct-rcon")),
  writeUnavailableReason: Type.Optional(Type.String({ maxLength: 64 })),
  runtime: Type.Optional(strictObject({ available: Type.Boolean(), reason: Type.Union([Type.String({ maxLength: 64 }), Type.Null()]),
    names: Type.Array(Type.String({ pattern: "^[A-Za-z0-9_]{3,16}$" }), { maxItems: 1000 }), consistent: Type.Union([Type.Boolean(), Type.Null()]) })),
  availability: Type.Union([Type.Literal("available"), Type.Literal("unavailable")]),
  reason: Type.Union([Type.String({ maxLength: 64 }), Type.Null()]),
  configuredEnabled: Type.Union([Type.Boolean(), Type.Null()]), configuredEnforced: Type.Union([Type.Boolean(), Type.Null()]),
  effectiveEnabled: Type.Null(),
  items: Type.Array(strictObject({ name: Type.String({ pattern: "^[A-Za-z0-9_]{3,16}$" }),
    uuid: Type.String({ pattern: "^[0-9a-f]{8}-[0-9a-f]{4}-[1-5][0-9a-f]{3}-[89ab][0-9a-f]{3}-[0-9a-f]{12}$" }) }), { maxItems: 1000 }),
  source: Type.Union([Type.Literal("whitelist-json"), Type.Null()]), sampledAt: timestampSchema
};
export const whitelistResponseSchema = strictObject({ data: Type.Union([
  strictObject({ ...whitelistReadFields, membershipWritable: Type.Literal(false), writeReason: Type.Literal("MEMBER_RULE_UNAVAILABLE") }),
  strictObject({ ...whitelistReadFields, membershipWritable: Type.Literal(true), writeReason: Type.Null(),
    revision: Type.String({ pattern: "^[a-f0-9]{64}$" }) })
]), meta: responseMetaSchema });
export type WhitelistResponse = Static<typeof whitelistResponseSchema>;
export const whitelistMemberRequestSchema = strictObject({ action: Type.Union([Type.Literal("add"), Type.Literal("remove")]),
  name: Type.String({ pattern: "^[A-Za-z0-9_]{3,16}$" }), revision: Type.String({ pattern: "^[a-f0-9]{64}$" }), confirm: Type.Literal(true) });
export type WhitelistMemberRequest = Static<typeof whitelistMemberRequestSchema>;
export const whitelistMutationResponseSchema = strictObject({ data: strictObject({
  serverId: Type.String({ pattern: "^[a-z0-9][a-z0-9-]{0,62}$" }), action: Type.Union([Type.Literal("add"), Type.Literal("remove")]),
  name: Type.String({ pattern: "^[A-Za-z0-9_]{3,16}$" }),
  outcome: Type.Union([Type.Literal("succeeded"), Type.Literal("failed"), Type.Literal("unknown")]),
  code: Type.String({ maxLength: 64 }), message: Type.String({ maxLength: 256 }),
  relatedErrorObserved: Type.Union([Type.Boolean(), Type.Null()])
}), meta: responseMetaSchema });
export type WhitelistMutationResponse = Static<typeof whitelistMutationResponseSchema>;
export const whitelistCandidatesResponseSchema = strictObject({ data: strictObject({
  availability: Type.Union([Type.Literal("available"), Type.Literal("unavailable")]),
  reason: Type.Union([Type.String({ maxLength: 64 }), Type.Null()]), sampledAt: timestampSchema,
  items: Type.Array(strictObject({ name: Type.String({ pattern: "^[A-Za-z0-9_]{3,16}$" }),
    uuid: Type.String({ pattern: "^[0-9a-f]{8}-[0-9a-f]{4}-[1-5][0-9a-f]{3}-[89ab][0-9a-f]{3}-[0-9a-f]{12}$" }),
    source: Type.Literal("usercache"), identityVerified: Type.Literal(false) }), { maxItems: 1000 })
}), meta: responseMetaSchema });
export type WhitelistCandidatesResponse = Static<typeof whitelistCandidatesResponseSchema>;
export const whitelistRecoveryRequestSchema = strictObject({ operationId: Type.String({ pattern: "^[a-f0-9]{8}-[a-f0-9]{4}-4[a-f0-9]{3}-[89ab][a-f0-9]{3}-[a-f0-9]{12}$" }), confirm: Type.Literal(true) });
export type WhitelistRecoveryRequest = Static<typeof whitelistRecoveryRequestSchema>;

export const operationResponseSchema = strictObject({
  data: operationSchema,
  meta: responseMetaSchema
});
export type OperationResponse = Static<typeof operationResponseSchema>;

export const logsResponseSchema = strictObject({
  data: strictObject({
    items: Type.Array(logEntrySchema, { maxItems: 500 }),
    nextCursor: Type.String({ maxLength: 256 }),
    truncated: Type.Boolean()
  }),
  meta: responseMetaSchema
});
export type LogsResponse = Static<typeof logsResponseSchema>;

export const commandResponseSchema = strictObject({
  data: strictObject({
    status: Type.Union([Type.Literal("executed"), Type.Literal("submitted")]),
    transport: Type.Union([Type.Literal("rcon"), Type.Literal("stdin")]),
    output: Type.Union([Type.String({ maxLength: 65536 }), Type.Null()])
  }),
  meta: responseMetaSchema
});
export type CommandResponse = Static<typeof commandResponseSchema>;

export const operationParamsSchema = strictObject({
  operationId: Type.String({ minLength: 1, maxLength: 128 })
});
export type OperationParams = Static<typeof operationParamsSchema>;

export const logsQuerySchema = strictObject({
  after: Type.Optional(Type.String({ minLength: 1, maxLength: 256 })),
  limit: Type.Optional(Type.Integer({ minimum: 1, maximum: 500, default: 200 }))
});
export type LogsQuery = Static<typeof logsQuerySchema>;

export const wsQuerySchema = strictObject({
  streamId: Type.Optional(Type.String({ minLength: 1, maxLength: 128 })),
  afterSequence: Type.Optional(Type.Integer({ minimum: 0 }))
});
export type WsQuery = Static<typeof wsQuerySchema>;

export const wsHelloMessageSchema = strictObject({
  type: Type.Literal("hello"),
  streamId: Type.String({ minLength: 1, maxLength: 128 }),
  latestSequence: Type.Integer({ minimum: 0 })
});
export const wsSnapshotMessageSchema = strictObject({
  type: Type.Literal("snapshot"),
  sequence: Type.Integer({ minimum: 0 }),
  status: serverStatusSchema,
  logs: Type.Array(logEntrySchema, { maxItems: 2000 })
});
export const wsLogMessageSchema = strictObject({
  type: Type.Literal("log"),
  sequence: Type.Integer({ minimum: 1 }),
  entry: logEntrySchema
});
export const wsStatusMessageSchema = strictObject({
  type: Type.Literal("status"),
  sequence: Type.Integer({ minimum: 1 }),
  status: serverStatusSchema
});
export const wsOperationMessageSchema = strictObject({
  type: Type.Literal("operation"),
  sequence: Type.Integer({ minimum: 1 }),
  operation: operationSchema
});
export const wsGapMessageSchema = strictObject({
  type: Type.Literal("gap"),
  sequence: Type.Integer({ minimum: 0 }),
  reason: Type.String({ minLength: 1, maxLength: 256 })
});
export const wsMessageSchema = Type.Union([
  wsHelloMessageSchema,
  wsSnapshotMessageSchema,
  wsLogMessageSchema,
  wsStatusMessageSchema,
  wsOperationMessageSchema,
  wsGapMessageSchema
]);
export type WsMessage = Static<typeof wsMessageSchema>;

export const BACKUP_RESTORE_MAX_BYTES = 2 * 1024 ** 3;
export const worldImportUploadResponseSchema = strictObject({
  data: strictObject({
    id: Type.String({ pattern: "^[0-9a-f]{8}-[0-9a-f]{4}-4[0-9a-f]{3}-[89ab][0-9a-f]{3}-[0-9a-f]{12}$" }), serverId: Type.String({ minLength: 1, maxLength: 63 }),
    minecraftVersion: Type.String({ minLength: 1, maxLength: 128 }),
    fileCount: Type.Integer({ minimum: 1, maximum: 10_000 }),
    sizeBytes: Type.Integer({ minimum: 1, maximum: BACKUP_RESTORE_MAX_BYTES }),
    checksumSha256: Type.String({ pattern: "^[0-9a-f]{64}$" }),
    state: Type.Literal("validated"), executionAvailable: Type.Literal(false)
  }), meta: responseMetaSchema
});
export type WorldImportUploadResponse = Static<typeof worldImportUploadResponseSchema>;

const uploadIdSchema = Type.String({ pattern: "^[0-9a-f]{8}-[0-9a-f]{4}-4[0-9a-f]{3}-[89ab][0-9a-f]{3}-[0-9a-f]{12}$" });
export const stagedBackupSourceSchema = Type.Union([
  strictObject({ engine: Type.Literal("legacy"), backupId: uploadIdSchema }),
  strictObject({ engine: Type.Literal("restic"), worldId: resticWorldRequestSchema.properties.worldId,
    snapshotId: resticRestoreStageSchema.properties.snapshotId }),
]);
export type StagedBackupSource = Static<typeof stagedBackupSourceSchema>;
export const worldImportUploadParamsSchema = strictObject({ serverId: Type.String({ pattern: "^[a-z0-9](?:[a-z0-9-]{0,62})$" }), uploadId: uploadIdSchema });
export const worldImportUploadsResponseSchema = strictObject({ data: strictObject({
  items: Type.Array(strictObject({ id: uploadIdSchema,
    state: Type.Union([Type.Literal("validated"), Type.Literal("incomplete"), Type.Literal("identity-unverified"), Type.Literal("consumed")]),
    discardAllowed: Type.Boolean(), revision: Type.String({ pattern: "^[0-9a-f]{64}$" }), importOperationId: Type.Optional(uploadIdSchema),
    backupSource: Type.Optional(stagedBackupSourceSchema),
    lifecycle: Type.Optional(Type.Union([Type.Literal("receiving"), Type.Literal("failed"), Type.Literal("validated"), Type.Literal("discard-pending"), Type.Literal("requires-inspection")])),
    expiresAt: Type.Optional(Type.String({ pattern: "^\\d{4}-(0[1-9]|1[0-2])-(0[1-9]|[12]\\d|3[01])T([01]\\d|2[0-3]):[0-5]\\d:[0-5]\\d\\.\\d{3}Z$" }))
  }), { maxItems: 3 }), occupiedSlots: Type.Integer({ minimum: 0, maximum: 3 }), limit: Type.Literal(3)
}), meta: responseMetaSchema });
export type WorldImportUploadsResponse = Static<typeof worldImportUploadsResponseSchema>;
export const worldImportDiscardRequestSchema = strictObject({ confirmUploadId: uploadIdSchema, revision: Type.String({ pattern: "^[0-9a-f]{64}$" }) });
export type WorldImportDiscardRequest = Static<typeof worldImportDiscardRequestSchema>;
export const worldImportDiscardResponseSchema = strictObject({ data: strictObject({ id: uploadIdSchema, state: Type.Literal("discarded") }), meta: responseMetaSchema });
export type WorldImportDiscardResponse = Static<typeof worldImportDiscardResponseSchema>;
export const worldImportCleanupRequestSchema = strictObject({ intent: Type.Literal("cleanup-expired-unclaimed") });
export const worldImportCleanupResponseSchema = strictObject({ data: strictObject({
  removed: Type.Array(uploadIdSchema, { maxItems: 3 }),
  retained: Type.Array(strictObject({ id: uploadIdSchema, reason: Type.Union([
    Type.Literal("not-expired"), Type.Literal("requires-inspection"), Type.Literal("referenced"), Type.Literal("discard-pending"), Type.Literal("cleanup-failed")
  ]) }), { maxItems: 3 })
}), meta: responseMetaSchema });
export type WorldImportCleanupResponse = Static<typeof worldImportCleanupResponseSchema>;

const importRevisionSchema = Type.String({ pattern: "^[0-9a-f]{64}$" });
export const worldImportPlanRequestSchema = strictObject({ uploadId: uploadIdSchema, name: Type.String({ minLength: 1, maxLength: 64 }) });
export type WorldImportPlanRequest = Static<typeof worldImportPlanRequestSchema>;
export const worldLibraryImportRequestSchema = strictObject({ ...worldImportPlanRequestSchema.properties,
  mode: Type.Literal("independent"),
  uploadRevision: importRevisionSchema, libraryRevision: importRevisionSchema,
  currentWorldId: worldLibraryEntrySchema.properties.worldId, currentWorldRevision: importRevisionSchema
});
export type WorldLibraryImportRequest = Static<typeof worldLibraryImportRequestSchema>;
export const worldLibraryImportPlanResponseSchema = strictObject({ data: strictObject({
  ...worldLibraryImportRequestSchema.properties, executionAvailable: Type.Literal(true),
  serverMustBeStopped: Type.Literal(true), changesActiveWorld: Type.Literal(false)
}), meta: responseMetaSchema });
export type WorldLibraryImportPlanResponse = Static<typeof worldLibraryImportPlanResponseSchema>;

export const worldReplacementPlanRequestSchema = strictObject({ uploadId: uploadIdSchema });
export type WorldReplacementPlanRequest = Static<typeof worldReplacementPlanRequestSchema>;
/** Approval only; execution requires trusted application construction. */
export const worldReplacementApprovalSchema = strictObject({
  uploadId: uploadIdSchema, uploadRevision: importRevisionSchema, libraryRevision: importRevisionSchema,
  currentWorldId: worldLibraryEntrySchema.properties.worldId, currentWorldRevision: importRevisionSchema,
  currentContentRevision: importRevisionSchema, propertiesRevision: importRevisionSchema,
  confirmWorldName: Type.String({ minLength: 1, maxLength: 128 })
});
export type WorldReplacementApproval = Static<typeof worldReplacementApprovalSchema>;
export const worldReplacementPlanResponseSchema = strictObject({ data: strictObject({
  mode: Type.Literal("replace"), uploadId: uploadIdSchema, uploadRevision: importRevisionSchema,
  libraryRevision: importRevisionSchema, currentWorldId: worldLibraryEntrySchema.properties.worldId,
  currentWorldName: Type.String({ minLength: 1, maxLength: 128 }), currentWorldRevision: importRevisionSchema,
  currentContentRevision: importRevisionSchema, propertiesRevision: importRevisionSchema,
  minecraftVersion: Type.Union([Type.String(), Type.Null()]), fileCount: Type.Integer({ minimum: 1 }),
  sizeBytes: Type.Integer({ minimum: 0 }), executionAvailable: Type.Boolean(),
  serverMustBeStopped: Type.Literal(true), requiresProtectedBackup: Type.Literal(true),
  unavailableReason: Type.Union([Type.Null(), Type.Literal("REPLACEMENT_TRANSACTION_PENDING")])
}), meta: responseMetaSchema });
export type WorldReplacementPlanResponse = Static<typeof worldReplacementPlanResponseSchema>;
export const worldReplacementVerificationRequestSchema = strictObject({
  operationId: uploadIdSchema, intent: Type.Union([Type.Literal("confirm-current-state"), Type.Literal("confirm-rollback-predecessor")])
});
export type WorldReplacementVerificationRequest = Static<typeof worldReplacementVerificationRequestSchema>;
export const pendingRollbackPredecessorResponseSchema = strictObject({
  data: Type.Union([Type.Null(), strictObject({ operationId: uploadIdSchema, worldId: worldLibraryEntrySchema.properties.worldId })]),
  meta: responseMetaSchema
});
export type PendingRollbackPredecessorResponse = Static<typeof pendingRollbackPredecessorResponseSchema>;
export const pendingReplacementInspectionResponseSchema = strictObject({
  data: Type.Union([strictObject({ operationId: uploadIdSchema, completion: Type.Optional(strictObject({
    worldId: worldLibraryEntrySchema.properties.worldId, previousWorldId: worldLibraryEntrySchema.properties.worldId,
    worldName: Type.String({ minLength: 1, maxLength: 128 }),
  })) }), Type.Null()]), meta: responseMetaSchema,
});
export type PendingReplacementInspectionResponse = Static<typeof pendingReplacementInspectionResponseSchema>;
export const worldReplacementInspectionRequestSchema = strictObject({ operationId: uploadIdSchema });
export const worldReplacementRollbackRequestSchema = strictObject({
  operationId: uploadIdSchema, originalWorldId: worldLibraryEntrySchema.properties.worldId,
  worldName: Type.String({ minLength: 1, maxLength: 128 }), guardBackupId: uploadIdSchema
});
export type WorldReplacementRollbackRequest = Static<typeof worldReplacementRollbackRequestSchema>;
export const worldReplacementInspectionResponseSchema = strictObject({
  data: strictObject({ operationId: uploadIdSchema, state: Type.Union([Type.Literal("preserved-before-install"), Type.Literal("original-in-place")]),
    originalWorldId: worldLibraryEntrySchema.properties.worldId, worldName: Type.String({ minLength: 1, maxLength: 128 }),
    guardBackupId: uploadIdSchema }), meta: responseMetaSchema,
});
export type WorldReplacementInspectionResponse = Static<typeof worldReplacementInspectionResponseSchema>;

export const worldActivationPlanRequestSchema = strictObject({ worldId: worldLibraryEntrySchema.properties.worldId });
export type WorldActivationPlanRequest = Static<typeof worldActivationPlanRequestSchema>;
export const worldActivationApprovalSchema = strictObject({
  worldId: worldLibraryEntrySchema.properties.worldId, libraryRevision: importRevisionSchema,
  currentWorldId: worldLibraryEntrySchema.properties.worldId, currentWorldRevision: importRevisionSchema,
  targetWorldRevision: importRevisionSchema, currentContentRevision: importRevisionSchema,
  targetContentRevision: importRevisionSchema, propertiesRevision: importRevisionSchema,
  confirmWorldName: Type.String({ minLength: 1, maxLength: 128 })
});
export type WorldActivationApproval = Static<typeof worldActivationApprovalSchema>;
export const worldActivationPlanResponseSchema = strictObject({ data: strictObject({
  ...Type.Omit(worldActivationApprovalSchema, ["confirmWorldName"]).properties,
  serverId: serverParamsSchema.properties.serverId, levelName: Type.String({ minLength: 1, maxLength: 128 }),
  serverMustBeStopped: Type.Literal(true), loadVerified: Type.Literal(false),
  executionAvailable: Type.Boolean(), unavailableReason: Type.Union([Type.Null(), Type.Literal("ACTIVATION_TRANSACTION_PENDING")])
}), meta: responseMetaSchema });
export type WorldActivationPlanResponse = Static<typeof worldActivationPlanResponseSchema>;
export const worldImportRequestSchema = strictObject({ ...worldImportPlanRequestSchema.properties,
  uploadRevision: importRevisionSchema, worldRevision: importRevisionSchema,
  confirmWorldName: Type.String({ minLength: 1, maxLength: 128 }), allowStop: Type.Boolean() });
export type WorldImportRequest = Static<typeof worldImportRequestSchema>;
export const worldImportPlanResponseSchema = strictObject({ data: strictObject({
  ...worldImportPlanRequestSchema.properties, serverId: Type.String(), uploadRevision: importRevisionSchema,
  minecraftVersion: Type.String(), currentWorldName: Type.String(), worldRevision: importRevisionSchema,
  requiresStop: Type.Boolean(), fileCount: Type.Integer(), sizeBytes: Type.Integer(), checksumSha256: importRevisionSchema,
  executionAvailable: Type.Literal(true)
}), meta: responseMetaSchema });
export type WorldImportPlanResponse = Static<typeof worldImportPlanResponseSchema>;
export const worldImportRecoveryPlanRequestSchema = strictObject({ operationId: uploadIdSchema });
export type WorldImportRecoveryPlanRequest = Static<typeof worldImportRecoveryPlanRequestSchema>;
export const worldImportRecoveryRequestSchema = strictObject({ operationId: uploadIdSchema,
  confirmWorldName: Type.String({ minLength: 1, maxLength: 128 }), recoveryRevision: importRevisionSchema });
export type WorldImportRecoveryRequest = Static<typeof worldImportRecoveryRequestSchema>;
export const worldImportRecoveryPlanResponseSchema = strictObject({ data: strictObject({ serverId: Type.String(), operationId: uploadIdSchema,
  previousWorldName: Type.String(), importedWorldName: Type.String(), recoveryRevision: importRevisionSchema,
  executionAvailable: Type.Literal(true), preservesAllTrees: Type.Literal(true)
}), meta: responseMetaSchema });
export type WorldImportRecoveryPlanResponse = Static<typeof worldImportRecoveryPlanResponseSchema>;

export const declaredModMetadataSchema = strictObject({
  loader: Type.Union([Type.Literal("forge"), Type.Literal("neoforge")]),
  source: Type.Union([Type.Literal("META-INF/mods.toml"), Type.Literal("META-INF/neoforge.mods.toml")]),
  modLoader: Type.String({ minLength: 1, maxLength: 128 }),
  loaderVersion: Type.Union([Type.String({ maxLength: 128 }), Type.Null()]),
  mods: Type.Array(strictObject({
    id: Type.String({ pattern: "^[a-z][a-z0-9_]{1,63}$" }), name: Type.String({ minLength: 1, maxLength: 128 }),
    version: Type.Union([Type.String({ minLength: 1, maxLength: 128 }), Type.Null()]),
    versionStatus: Type.Union([Type.Literal("declared"), Type.Literal("unresolved"), Type.Literal("unspecified")]),
    dependencies: Type.Array(strictObject({
      id: Type.String({ pattern: "^[a-z][a-z0-9_]{1,63}$" }),
      versionRange: Type.Union([Type.String({ maxLength: 128 }), Type.Null()]),
      requirement: Type.Union([Type.Literal("required"), Type.Literal("optional"), Type.Literal("incompatible"), Type.Literal("discouraged"), Type.Literal("unknown")]),
      side: Type.Union([Type.Literal("CLIENT"), Type.Literal("SERVER"), Type.Literal("BOTH"), Type.Literal("unknown")])
    }), { maxItems: 64 })
  }), { minItems: 1, maxItems: 32 })
});
export type DeclaredModMetadata = Static<typeof declaredModMetadataSchema>;

export const addonsResponseSchema = strictObject({ data: strictObject({
  items: Type.Array(strictObject({ id: Type.String({ pattern: "^[a-f0-9]{64}$" }),
    kind: Type.Union([Type.Literal("mod"), Type.Literal("plugin")]), state: Type.Union([Type.Literal("enabled"), Type.Literal("disabled")]),
    filename: Type.String({ maxLength: 200 }), sizeBytes: Type.Integer({ minimum: 1, maximum: 67108864 }), sha256: Type.String({ pattern: "^[a-f0-9]{64}$" }),
    name: Type.Union([Type.String({ maxLength: 128 }), Type.Null()]), version: Type.Union([Type.String({ maxLength: 128 }), Type.Null()]),
    loader: Type.Union([Type.Literal("fabric"), Type.Literal("paper"), Type.Null()]), compatibility: Type.Literal("unknown"),
    minecraftConstraint: Type.Union([Type.Array(Type.String({ maxLength: 128 }), { maxItems: 16 }), Type.Null()]),
    metadataStatus: Type.Union([Type.Literal("parsed"), Type.Literal("invalid"), Type.Literal("missing")]),
    declaredMetadata: Type.Optional(declaredModMetadataSchema) }), { maxItems: 1000 }),
  revision: Type.String({ pattern: "^[a-f0-9]{64}$" }), writeSupported: Type.Boolean(), installSupported: Type.Optional(Type.Boolean())
}), meta: responseMetaSchema });
export type AddonsResponse = Static<typeof addonsResponseSchema>;
export const addonTrashResponseSchema = strictObject({ data: strictObject({
  items: Type.Array(strictObject({ id: Type.String({ format: "uuid" }), addonId: Type.String({ pattern: "^[a-f0-9]{64}$" }),
    kind: Type.Union([Type.Literal("mod"), Type.Literal("plugin")]), filename: Type.String({ minLength: 5, maxLength: 200 }),
    originalState: Type.Union([Type.Literal("enabled"), Type.Literal("disabled")]), sizeBytes: Type.Integer({ minimum: 1, maximum: 67108864 }),
    sha256: Type.String({ pattern: "^[a-f0-9]{64}$" }), name: Type.Union([Type.String({ maxLength: 128 }), Type.Null()]),
    version: Type.Union([Type.String({ maxLength: 128 }), Type.Null()]), loader: Type.Union([Type.Literal("fabric"), Type.Literal("paper"), Type.Null()]),
    compatibility: Type.Literal("unknown"), minecraftConstraint: Type.Union([Type.Array(Type.String({ maxLength: 128 }), { maxItems: 16 }), Type.Null()]),
    metadataStatus: Type.Union([Type.Literal("parsed"), Type.Literal("invalid"), Type.Literal("missing")]),
    declaredMetadata: Type.Optional(declaredModMetadataSchema),
    createdAt: timestampSchema, restoreAllowed: Type.Literal(true) }), { maxItems: 1000 }),
  revision: Type.String({ pattern: "^[a-f0-9]{64}$" })
}), meta: responseMetaSchema });
export type AddonTrashResponse = Static<typeof addonTrashResponseSchema>;
export const addonLifecycleRequestSchema = strictObject({ revision: Type.String({ pattern: "^[a-f0-9]{64}$" }),
  confirmUnknownCompatibility: Type.Optional(Type.Literal(true)) });
export type AddonLifecycleRequest = Static<typeof addonLifecycleRequestSchema>;
const addonUploadCommon = {
  id: Type.String({ format: "uuid" }), kind: Type.Union([Type.Literal("mod"), Type.Literal("plugin")]),
  filename: Type.String({ minLength: 5, maxLength: 200 }), sizeBytes: Type.Integer({ minimum: 1, maximum: 67108864 }),
  checksumSha256: Type.String({ pattern: "^[a-f0-9]{64}$" }), revision: Type.String({ pattern: "^[a-f0-9]{64}$" }),
  state: Type.Literal("validated"), executionAvailable: Type.Literal(false)
};
const declaredUploadSchema = (loader: "forge" | "neoforge") => strictObject({ ...addonUploadCommon, kind: Type.Literal("mod"),
  name: Type.Union([Type.String({ minLength: 1, maxLength: 128 }), Type.Null()]),
  version: Type.Union([Type.String({ minLength: 1, maxLength: 128 }), Type.Null()]),
  loader: Type.Literal(loader), minecraftConstraint: Type.Null(), compatibility: Type.Literal("unknown"),
  declaredMetadata: strictObject({ ...declaredModMetadataSchema.properties, loader: Type.Literal(loader),
    source: Type.Literal(loader === "forge" ? "META-INF/mods.toml" : "META-INF/neoforge.mods.toml") }) });
export const addonUploadResponseSchema = strictObject({ data: Type.Union([
  strictObject({ ...addonUploadCommon,
    name: Type.String({ minLength: 1, maxLength: 128 }), version: Type.String({ minLength: 1, maxLength: 128 }),
    loader: Type.Union([Type.Literal("fabric"), Type.Literal("paper")]),
    minecraftConstraint: Type.Union([Type.Array(Type.String({ maxLength: 128 }), { maxItems: 16 }), Type.Null()]) }),
  declaredUploadSchema("forge"), declaredUploadSchema("neoforge")
]), meta: responseMetaSchema });
export type AddonUploadResponse = Static<typeof addonUploadResponseSchema>;
export const addonInstallRequestSchema = strictObject({ uploadId: Type.String({ format: "uuid" }),
  uploadRevision: Type.String({ pattern: "^[a-f0-9]{64}$" }), inventoryRevision: Type.String({ pattern: "^[a-f0-9]{64}$" }),
  confirmUnknownCompatibility: Type.Optional(Type.Literal(true)) });
export type AddonInstallRequest = Static<typeof addonInstallRequestSchema>;

export const performanceResponseSchema = strictObject({ data: strictObject({
  retention: Type.Literal("manager-session"), minimumIntervalMs: Type.Literal(5000),
  samples: Type.Array(strictObject({ collectedAt: timestampSchema, metrics: metricsSchema }), { maxItems: 120 })
}), meta: responseMetaSchema });
export type PerformanceResponse = Static<typeof performanceResponseSchema>;

export const crashAnalysisResponseSchema = strictObject({ data: strictObject({
  status: Type.Union([Type.Literal("available"), Type.Literal("unavailable")]),
  reason: Type.Union([Type.Literal("local-instance-required"), Type.Null()]),
  sampledAt: Type.Union([timestampSchema, Type.Null()]), minimumIntervalMs: Type.Literal(5000),
  incomplete: Type.Boolean(),
  conclusion: Type.Union([Type.Literal("possible-causes"), Type.Literal("no-rule-match"), Type.Literal("insufficient-evidence"), Type.Literal("unavailable")]),
  sources: Type.Array(strictObject({ id: Type.String({ pattern: "^(latest-log|crash-[1-3])$" }),
    source: Type.Union([Type.Literal("latest-log"), Type.Literal("crash-report")]), truncated: Type.Boolean() }), { maxItems: 4 }),
  findings: Type.Array(strictObject({
    code: Type.Union([Type.Literal("out-of-memory"), Type.Literal("port-bind"), Type.Literal("java-version"), Type.Literal("watchdog"), Type.Literal("dependency")]),
    confidence: Type.Literal("possible"), title: Type.String({ maxLength: 128 }), guidance: Type.String({ maxLength: 512 }),
    evidence: Type.Array(strictObject({ sourceId: Type.String({ pattern: "^(latest-log|crash-[1-3])$" }),
      excerptLine: Type.Integer({ minimum: 1, maximum: 2048 }), snippet: Type.String({ maxLength: 1000 }) }), { maxItems: 2 })
  }), { maxItems: 5 }),
  limitations: Type.Array(Type.Union([Type.Literal("bounded-local-evidence"), Type.Literal("possible-not-certain"),
    Type.Literal("excerpt-line-not-file-line"), Type.Literal("no-automatic-repair")]), { maxItems: 4 })
}), meta: responseMetaSchema });
export type CrashAnalysisResponse = Static<typeof crashAnalysisResponseSchema>;

const authTokenSchema = Type.String({ pattern: "^[A-Za-z0-9_-]{43}$" });
export const authStatusResponseSchema = strictObject({ data: Type.Union([
  strictObject({ configured: Type.Literal(false), authenticationRequired: Type.Literal(false), auditReady: Type.Literal(false) }),
  strictObject({ configured: Type.Literal(true), authenticationRequired: Type.Literal(true), auditReady: Type.Boolean() })
]) });
export type AuthStatusResponse = Static<typeof authStatusResponseSchema>;
export const authCredentialsRequestSchema = strictObject({
  username: Type.String({ pattern: "^[A-Za-z0-9][A-Za-z0-9_.-]{0,63}$" }),
  // Backend additionally validates 128 Unicode code points and 512 UTF-8 bytes.
  password: Type.String({ maxLength: 256 })
});
export type AuthCredentialsRequest = Static<typeof authCredentialsRequestSchema>;
export const authSessionResponseSchema = strictObject({ data: strictObject({
  authenticated: Type.Literal(true), expiresAt: timestampSchema, csrfToken: authTokenSchema, recentReauthentication: Type.Boolean()
}), meta: responseMetaSchema });
export type AuthSessionResponse = Static<typeof authSessionResponseSchema>;
export const authLogoutResponseSchema = strictObject({ data: strictObject({ authenticated: Type.Literal(false) }), meta: responseMetaSchema });
export type AuthLogoutResponse = Static<typeof authLogoutResponseSchema>;
export const authWsTicketRequestSchema = strictObject({ serverId: Type.String({ pattern: "^[a-z0-9][a-z0-9-]{0,62}$" }) });
export type AuthWsTicketRequest = Static<typeof authWsTicketRequestSchema>;
export const authWsTicketResponseSchema = strictObject({ data: strictObject({ ticket: authTokenSchema, expiresAt: timestampSchema }), meta: responseMetaSchema });
export type AuthWsTicketResponse = Static<typeof authWsTicketResponseSchema>;

// Desired defaults are not evidence of the host's actual network configuration.
const unimplementedAccessMethod = (id: "tailscale" | "cloudflare") => strictObject({
  id: Type.Literal(id), implemented: Type.Literal(false), desiredEnabled: Type.Literal(false),
  observedState: Type.Literal("unknown"), managementMode: Type.Literal("external"),
  connectionUrl: Type.Null(), remoteVerifiedAt: Type.Null(),
  capabilities: strictObject({ preflight: Type.Literal(id === "tailscale"), enable: Type.Literal(false), disable: Type.Literal(false) })
});
export const accessMethodsResponseSchema = strictObject({ data: strictObject({
  local: strictObject({ id: Type.Literal("local"), authenticationRequired: Type.Boolean(),
    available: Type.Literal(true), managementMode: Type.Literal("manager") }),
  tailscale: unimplementedAccessMethod("tailscale"), cloudflare: unimplementedAccessMethod("cloudflare")
}), meta: responseMetaSchema });
export type AccessMethodsResponse = Static<typeof accessMethodsResponseSchema>;

// P7.2b-A observation only. Desired=false is not proof of an empty host configuration.
export const tailscaleStatusResponseSchema = strictObject({ data: strictObject({
  state: Type.Union(["disabled", "unavailable", "needs_setup", "checking", "ready", "enabling", "enabled", "degraded", "conflict", "disabling", "recovery_required"].map((state) => Type.Literal(state))),
  desiredEnabled: Type.Literal(false), observedEnabled: Type.Union([Type.Boolean(), Type.Null()]),
  observedServeMode: Type.Union(["unknown", "none", "external", "funnel"].map((mode) => Type.Literal(mode))),
  managementMode: Type.Literal("external"), dependency: Type.Union([Type.Literal("unknown"), Type.Literal("available")]),
  tailnet: Type.Union(["unknown", "not_ready", "ready"].map((state) => Type.Literal(state))),
  https: Type.Union(["unknown", "needs_setup", "available"].map((state) => Type.Literal(state))),
  target: Type.Literal("unconfigured"), lastCheckedAt: Type.Union([timestampSchema, Type.Null()]),
  lastErrorCode: Type.Union([Type.String({ pattern: "^TAILSCALE_[A-Z_]{1,60}$" }), Type.Null()]),
  connectionUrl: Type.Null(), remoteVerifiedAt: Type.Null(),
  capabilities: strictObject({ preflight: Type.Literal(true), enable: Type.Literal(false), disable: Type.Literal(false) })
}), meta: responseMetaSchema });
export type TailscaleStatusResponse = Static<typeof tailscaleStatusResponseSchema>;
export const tailscalePreflightRequestSchema = strictObject({});

export const accessProviderSchema = Type.Union([Type.Literal("tailscale"), Type.Literal("cloudflare")]);
const accessUuidSchema = Type.String({ pattern: "^[0-9a-f]{8}-[0-9a-f]{4}-4[0-9a-f]{3}-[89ab][0-9a-f]{3}-[0-9a-f]{12}$" });
const accessDigestSchema = Type.String({ pattern: "^[0-9a-f]{64}$" });

/** Public operation shape only; admission and durable recovery require service verification. */
export const accessOperationSchema = strictObject({
  schemaVersion: Type.Literal(1),
  id: accessUuidSchema,
  resource: strictObject({ kind: Type.Literal("manager-access"), provider: accessProviderSchema }),
  action: Type.Union([Type.Literal("enable"), Type.Literal("disable")]),
  state: Type.Union([
    Type.Literal("created"), Type.Literal("preflight_passed"), Type.Literal("intent_persisted"),
    Type.Literal("applying"), Type.Literal("verifying"), Type.Literal("succeeded"),
    Type.Literal("failed"), Type.Literal("conflict"), Type.Literal("recovery_required")
  ]),
  createdAt: timestampSchema,
  updatedAt: timestampSchema,
  errorCode: Type.Union([Type.Null(), Type.Literal("ACCESS_CONFLICT"),
    Type.Literal("ACCESS_UNAVAILABLE"), Type.Literal("ACCESS_PRIVATE_UNSAFE"),
    Type.Literal("ACCESS_RECOVERY_REQUIRED"), Type.Literal("ACCESS_VERIFICATION_FAILED")])
});
export type AccessOperation = Static<typeof accessOperationSchema>;

/** New envelope is opt-in. Existing server operation schema and stored bytes are unchanged. */
export const resourceOperationSchema = Type.Union([
  strictObject({ resource: strictObject({ kind: Type.Literal("server") }), operation: operationSchema }),
  strictObject({ resource: strictObject({ kind: Type.Literal("manager-access") }), operation: accessOperationSchema })
]);
export type ResourceOperation = Static<typeof resourceOperationSchema>;

/** Private bootstrap record, not an API DTO and not proof of provider state or ownership. */
export const accessDisabledRecordSchema = strictObject({
  schemaVersion: Type.Literal(1),
  provider: accessProviderSchema,
  rootIdentity: accessDigestSchema,
  revision: accessUuidSchema,
  desiredEnabled: Type.Literal(false),
  managementMode: Type.Literal("external"),
  ownedRoute: Type.Null(),
  operationId: Type.Null(),
  ownershipRevision: Type.Null()
});
export type AccessDisabledRecord = Static<typeof accessDisabledRecordSchema>;

export const accessMutationRequestSchema = strictObject({ revision: accessUuidSchema, confirm: Type.Literal(true) });
export type AccessMutationRequest = Static<typeof accessMutationRequestSchema>;
export const accessProviderParamsSchema = strictObject({ provider: accessProviderSchema });
export const accessOperationParamsSchema = strictObject({ id: accessUuidSchema });
export const accessOperationResponseSchema = strictObject({ data: accessOperationSchema, meta: responseMetaSchema });
export type AccessOperationResponse = Static<typeof accessOperationResponseSchema>;

export const tailscaleControlResponseSchema = strictObject({ data: strictObject({
  state: Type.Union([Type.Literal("unavailable"), Type.Literal("ready"), Type.Literal("enabled"),
    Type.Literal("conflict"), Type.Literal("recovery_required")]),
  revision: Type.Union([accessUuidSchema, Type.Null()]), observedEnabled: Type.Union([Type.Boolean(), Type.Null()]),
  recoveryOperationId: Type.Union([accessUuidSchema, Type.Null()]),
  enableAllowed: Type.Boolean(), disableAllowed: Type.Boolean(),
  connectionUrl: Type.Null(), remoteVerifiedAt: Type.Null(),
  lastErrorCode: Type.Union([Type.String({ pattern: "^(ACCESS|TAILSCALE)_[A-Z_]+$", maxLength: 96 }), Type.Null()])
}), meta: responseMetaSchema });
export type TailscaleControlResponse = Static<typeof tailscaleControlResponseSchema>;

export const worldGenerationTargetSchema = strictObject({
  preparationOperationId: Type.String({ pattern: "^[0-9a-f]{8}-[0-9a-f]{4}-4[0-9a-f]{3}-[89ab][0-9a-f]{3}-[0-9a-f]{12}$" }),
  preparationTransactionId: Type.String({ pattern: "^[0-9a-f]{8}-[0-9a-f]{4}-4[0-9a-f]{3}-[89ab][0-9a-f]{3}-[0-9a-f]{12}$" }),
  worldId: Type.String({ pattern: "^worldv2-[0-9a-f]{8}-[0-9a-f]{4}-4[0-9a-f]{3}-[89ab][0-9a-f]{3}-[0-9a-f]{12}$" }),
  preparedRecordDigest: Type.String({ pattern: "^[0-9a-f]{64}$" }),
  registeredExecutionDigest: Type.String({ pattern: "^[0-9a-f]{64}$" })
});
export const worldGenerationTargetResponseSchema = strictObject({
  data: worldGenerationTargetSchema, meta: responseMetaSchema
});
export type WorldGenerationTarget = Static<typeof worldGenerationTargetSchema>;
export type WorldGenerationTargetResponse = Static<typeof worldGenerationTargetResponseSchema>;
export const worldGenerationFinalizeResponseSchema = strictObject({
  data: strictObject({
    serverId: Type.String({ pattern: "^[a-z0-9][a-z0-9-]{0,62}$" }),
    operationId: worldGenerationTargetSchema.properties.preparationOperationId,
    worldId: worldGenerationTargetSchema.properties.worldId,
    inspectionOnly: Type.Literal(true),
    recoveryRequired: Type.Literal(true)
  }),
  meta: responseMetaSchema
});
export type WorldGenerationFinalizeResponse = Static<typeof worldGenerationFinalizeResponseSchema>;
export const firstManagedWorldSettlementRequestSchema = strictObject({
  stopOperationId: worldGenerationTargetSchema.properties.preparationOperationId,
  confirm: Type.Literal(true)
});
export const firstManagedWorldSettlementResponseSchema = strictObject({
  data: strictObject({
    serverId: worldGenerationFinalizeResponseSchema.properties.data.properties.serverId,
    stopOperationId: firstManagedWorldSettlementRequestSchema.properties.stopOperationId,
    worldId: worldGenerationTargetSchema.properties.worldId,
    recoveryRequired: Type.Literal(false)
  }),
  meta: responseMetaSchema
});
export type FirstManagedWorldSettlementResponse = Static<typeof firstManagedWorldSettlementResponseSchema>;
export const worldStoppedRevisionResponseSchema = strictObject({
  data: strictObject({
    ...worldGenerationFinalizeResponseSchema.properties.data.properties,
    confirmationRecorded: Type.Boolean()
  }),
  meta: responseMetaSchema
});
export type WorldStoppedRevisionResponse = Static<typeof worldStoppedRevisionResponseSchema>;
