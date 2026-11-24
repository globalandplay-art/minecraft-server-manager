import { Type, type Static } from "@sinclair/typebox";
import { Value } from "@sinclair/typebox/value";

const sha = Type.String({ pattern: "^[0-9a-f]{64}$" });
const uuid = Type.String({ pattern: "^[0-9a-f]{8}-[0-9a-f]{4}-4[0-9a-f]{3}-[89ab][0-9a-f]{3}-[0-9a-f]{12}$" });
const reference = Type.Object({ checksum: sha, objectIdentity: sha }, { additionalProperties: false });
const receipt = Type.Object({ operationId: uuid, digest: sha }, { additionalProperties: false });
const schema = Type.Object({ schemaVersion: Type.Literal(1), phase: Type.Literal("generation-management-admitted"), objectIdentity: sha,
  serverId: Type.String({ pattern: "^[a-z0-9][a-z0-9-]{0,62}$" }),
  worldId: Type.String({ pattern: "^worldv2-[0-9a-f]{8}-[0-9a-f]{4}-4[0-9a-f]{3}-[89ab][0-9a-f]{3}-[0-9a-f]{12}$" }),
  catalogId: uuid, rootIdentity: sha, registeredExecutionDigest: sha, guardBackupId: uuid,
  preparationOperationId: uuid, executionOperationId: uuid, startOperationId: uuid, stopOperationId: uuid,
  settlement: reference, catalog: reference, publication: reference, completion: reference, genesis: reference, activeSlot: reference,
  rawRecords: Type.Tuple([receipt, receipt, receipt, receipt])
}, { additionalProperties: false });

/** Write-once final acceptance decision. A valid shape or file alone is NOT
 * authority: issuer/current-head/history/physical proofs remain mandatory.
 * Older schema8 completion records retain their narrower publication meaning. */
export type WorldGenerationAdmission = Static<typeof schema>;
export type WorldGenerationAdmissionInput = Omit<WorldGenerationAdmission, "objectIdentity">;
export function validWorldGenerationAdmissionInput(value: unknown): value is WorldGenerationAdmissionInput {
  return typeof value === "object" && value !== null && !Array.isArray(value) && !("objectIdentity" in value) &&
    validWorldGenerationAdmission({ ...value, objectIdentity: "0".repeat(64) });
}
export function validWorldGenerationAdmission(value: unknown): value is WorldGenerationAdmission {
  if (!Value.Check(schema, value)) return false;
  const ids = [value.preparationOperationId, value.executionOperationId, value.startOperationId, value.stopOperationId];
  return new Set(ids).size === 4 && value.rawRecords.every((record, index) => record.operationId === ids[index]);
}
