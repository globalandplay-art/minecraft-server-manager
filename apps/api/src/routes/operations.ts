import {
  apiErrorResponseSchema,
  commandRequestSchema,
  commandResponseSchema,
  emptyRequestSchema,
  lifecycleActionResponseSchema,
  logsQuerySchema,
  logsResponseSchema,
  operationParamsSchema,
  operationResponseSchema,
  serverParamsSchema,
  worldOperationQueueResponseSchema,
  type CommandRequest,
  type CommandResponse,
  type EmptyRequest,
  type LifecycleActionResponse,
  type LogsQuery,
  type LogsResponse,
  type Mode,
  type OperationParams,
  type OperationResponse,
  type ServerParams
} from "@mcsm/contracts";
import type { FastifyInstance } from "fastify";

import type { Clock } from "../clock.js";
import { installWriteRequestGuard, responseMeta } from "../infra/http.js";
import { DomainError } from "../services/domain-errors.js";
import type { ServerService } from "../services/server-service.js";
import type { HttpAuthentication } from "../auth/http-auth.js";
import type { OperationService } from "../services/operation-service.js";

const errorResponses = {
  400: apiErrorResponseSchema,
  403: apiErrorResponseSchema,
  404: apiErrorResponseSchema,
  409: apiErrorResponseSchema,
  413: apiErrorResponseSchema,
  415: apiErrorResponseSchema,
  428: apiErrorResponseSchema,
  429: apiErrorResponseSchema,
  500: apiErrorResponseSchema,
  501: apiErrorResponseSchema,
  503: apiErrorResponseSchema,
  504: apiErrorResponseSchema
};

function requireIdempotencyKey(value: string | string[] | undefined): string {
  if (
    typeof value !== "string" ||
    !/^[0-9a-f]{8}-[0-9a-f]{4}-4[0-9a-f]{3}-[89ab][0-9a-f]{3}-[0-9a-f]{12}$/iu.test(value)
  ) {
    throw new DomainError(
      428,
      "PRECONDITION_REQUIRED",
      "生命周期操作需要随机 UUID Idempotency-Key",
      "idempotency-key-required"
    );
  }
  return value.toLowerCase();
}

export function registerOperationRoutes(
  app: FastifyInstance,
  service: ServerService,
  clock: Clock,
  mode: Mode,
  authentication: Pick<HttpAuthentication, "assertMutation"> | undefined,
  worldQueue?: Pick<OperationService, "worldTasks" | "cancelWaitingOperation">
): void {
  const writeGuard = installWriteRequestGuard(clock, mode);
  if (mode === "local" && worldQueue) {
    const queuePath = "/api/v1/servers/:serverId/world-operations/queue";
    app.get<{ Params: ServerParams }>(queuePath, {
      schema: { params: serverParamsSchema, response: { 200: worldOperationQueueResponseSchema, ...errorResponses } },
    }, async (request, reply) => {
      service.getLocalAdapter(request.params.serverId);
      return reply.header("Cache-Control", "no-store").send({
        data: worldQueue.worldTasks(request.params.serverId), meta: responseMeta(request.id, clock, mode),
      });
    });
    app.post<{ Params: ServerParams & OperationParams }>(`${queuePath}/:operationId/cancel`, {
      preHandler: writeGuard, schema: { params: { type: "object", required: ["serverId", "operationId"], additionalProperties: false,
        properties: { ...serverParamsSchema.properties, ...operationParamsSchema.properties } },
      body: emptyRequestSchema, response: { 200: operationResponseSchema } },
    }, async (request, reply) => {
      const operation = await worldQueue.cancelWaitingOperation(request.params.serverId, request.params.operationId, () => {
        authentication?.assertMutation(request); return undefined;
      });
      return reply.header("Cache-Control", "no-store").send({ data: operation, meta: responseMeta(request.id, clock, mode) });
    });
  }

  for (const kind of ["start", "stop", "restart"] as const) {
    app.post<{
      Params: ServerParams;
      Body: EmptyRequest;
      Reply: LifecycleActionResponse;
    }>(
      `/api/v1/servers/:serverId/actions/${kind}`,
      {
        preHandler: writeGuard,
        schema: {
          params: serverParamsSchema,
          body: emptyRequestSchema,
          response: { 202: lifecycleActionResponseSchema, ...errorResponses }
        }
      },
      async (request, reply) => {
        const operation = await service.requestLifecycle(
          request.params.serverId,
          kind,
          requireIdempotencyKey(request.headers["idempotency-key"]),
          authentication ? () => { authentication.assertMutation(request); return undefined; } : undefined
        );
        return reply.code(202).send({
          data: { operation },
          meta: responseMeta(request.id, clock, mode)
        });
      }
    );
  }

  app.get<{ Params: OperationParams; Reply: OperationResponse }>(
    "/api/v1/operations/:operationId",
    {
      schema: {
        params: operationParamsSchema,
        response: { 200: operationResponseSchema, ...errorResponses }
      }
    },
    async (request) => ({
      data: service.getOperation(request.params.operationId),
      meta: responseMeta(request.id, clock, mode)
    })
  );

  app.get<{ Params: ServerParams; Querystring: LogsQuery; Reply: LogsResponse }>(
    "/api/v1/servers/:serverId/logs",
    {
      schema: {
        params: serverParamsSchema,
        querystring: logsQuerySchema,
        response: { 200: logsResponseSchema, ...errorResponses }
      }
    },
    async (request) => ({
      data: await service.getLogs(
        request.params.serverId,
        request.query.after,
        request.query.limit ?? 200
      ),
      meta: responseMeta(request.id, clock, mode)
    })
  );

  app.post<{
    Params: ServerParams;
    Body: CommandRequest;
    Reply: CommandResponse;
  }>(
    "/api/v1/servers/:serverId/commands",
    {
      preHandler: writeGuard,
      schema: {
        params: serverParamsSchema,
        body: commandRequestSchema,
        response: { 200: commandResponseSchema, ...errorResponses }
      }
    },
    async (request) => ({
      data: await service.sendCommand(request.params.serverId, request.body.command),
      meta: responseMeta(request.id, clock, mode)
    })
  );
}
