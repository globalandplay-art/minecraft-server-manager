import { apiErrorResponseSchema, backupScheduleResponseSchema, backupScheduleUpdateSchema, backupScheduleRetentionReviewRequestSchema, serverParamsSchema,
  type BackupScheduleUpdate, type BackupScheduleRetentionReviewRequest, type ServerParams, type Mode } from "@mcsm/contracts";
import { Value } from "@sinclair/typebox/value";
import type { FastifyInstance } from "fastify";
import type { Clock } from "../clock.js";
import type { HttpAuthentication } from "../auth/http-auth.js";
import { installWriteRequestGuard, responseMeta } from "../infra/http.js";
import { DomainError } from "../services/domain-errors.js";
import type { BackupScheduleService } from "../services/backup-schedule-service.js";

export function registerBackupScheduleRoutes(app: FastifyInstance, service: BackupScheduleService, clock: Clock, mode: Mode,
  authentication?: Pick<HttpAuthentication, "assertMutation">): void {
  const errors = { 400: apiErrorResponseSchema, 401: apiErrorResponseSchema, 403: apiErrorResponseSchema, 404: apiErrorResponseSchema,
    409: apiErrorResponseSchema, 415: apiErrorResponseSchema, 500: apiErrorResponseSchema, 501: apiErrorResponseSchema, 503: apiErrorResponseSchema };
  const url = "/api/v1/servers/:serverId/backup-schedule";
  const guard = installWriteRequestGuard(clock, mode);
  app.get<{ Params: ServerParams }>(url, { schema: { params: serverParamsSchema, response: { 200: backupScheduleResponseSchema, ...errors } } }, async (request, reply) => {
    reply.header("Cache-Control", "no-store");
    return { data: await service.get(request.params.serverId), meta: responseMeta(request.id, clock, mode) };
  });
  app.post<{ Params: ServerParams; Body: BackupScheduleUpdate }>(url, {
    preValidation: async (request) => { if (!Value.Check(backupScheduleUpdateSchema, request.body)) throw new DomainError(400, "VALIDATION_ERROR", "计划请求格式无效", "invalid-schedule-request"); },
    preHandler: guard,
    schema: { params: serverParamsSchema, body: backupScheduleUpdateSchema, response: { 200: backupScheduleResponseSchema, ...errors } }
  }, async (request, reply) => {
    reply.header("Cache-Control", "no-store");
    return { data: await service.update(request.params.serverId, request.body), meta: responseMeta(request.id, clock, mode) };
  });
  app.post<{ Params: ServerParams; Body: BackupScheduleRetentionReviewRequest }>(`${url}/retention-review`, {
    preValidation: async request => {
      if (!Value.Check(backupScheduleRetentionReviewRequestSchema, request.body)) {
        throw new DomainError(400, "VALIDATION_ERROR", "A schedule revision and explicit confirmation are required.");
      }
    },
    preHandler: guard,
    schema: { params: serverParamsSchema, body: backupScheduleRetentionReviewRequestSchema, response: { 200: backupScheduleResponseSchema, ...errors } },
  }, async (request, reply) => {
    const data = await service.reviewRetention(request.params.serverId, request.body, () => authentication?.assertMutation(request));
    return reply.header("Cache-Control", "no-store").send({ data, meta: responseMeta(request.id, clock, mode) });
  });
}
