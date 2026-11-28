import path from "node:path";
import type { ResticMaintenanceResponse } from "@mcsm/contracts";
import { backupDirectoryIdentity } from "./backup-identity.js";
import { DomainError } from "./domain-errors.js";
import { readPrivatePropertiesFile } from "./properties-private-file.js";
import type { ResticRepositoryBinding } from "./restic-repository-binding.js";
import { missingFile, writeRestoreJson } from "./restore-files.js";

export type MaintenanceState = ResticMaintenanceResponse["data"]["state"];
export type MaintenanceStatus = ResticMaintenanceResponse["data"];
type StoredState = Extract<MaintenanceState, "inspection-required" | "completed" | "verified">;
const unavailable = () => new DomainError(409, "BACKUP_MAINTENANCE_STATE_UNSAFE", "The restic maintenance record requires inspection.");

export class ResticMaintenanceStore {
  private constructor(private readonly file: string, private readonly rootIdentity: string, private readonly binding: ResticRepositoryBinding) {}

  static async open(managerRoot: string, binding: ResticRepositoryBinding) {
    return new ResticMaintenanceStore(path.join(managerRoot, `restic-maintenance-${binding.repositoryId}.json`),
      await backupDirectoryIdentity(managerRoot), binding);
  }

  private async assertRoot(): Promise<void> {
    if (await backupDirectoryIdentity(path.dirname(this.file)) !== this.rootIdentity) throw unavailable();
  }

  async read(): Promise<MaintenanceStatus> {
    await this.assertRoot();
    try {
      const { bytes } = await readPrivatePropertiesFile(this.file, 4096);
      const value = JSON.parse(bytes.toString("utf8"));
      if (value.schemaVersion !== 1 || value.repositoryId !== this.binding.repositoryId ||
          value.directoryIdentity !== this.binding.directoryIdentity ||
          !["inspection-required", "completed", "verified"].includes(value.state) ||
          (value.code !== undefined && (value.state !== "inspection-required" || typeof value.code !== "string" ||
            !/^[A-Z_]{1,64}$/u.test(value.code)))) throw unavailable();
      return { state: value.state as StoredState, ...(value.code ? { code: value.code as string } : {}) };
    } catch (error) {
      if (missingFile(error)) return { state: "idle" };
      throw unavailable();
    }
  }

  async save(state: StoredState, code?: string): Promise<void> {
    await this.assertRoot();
    await writeRestoreJson(this.file, { schemaVersion: 1, repositoryId: this.binding.repositoryId,
      directoryIdentity: this.binding.directoryIdentity, state, ...(code ? { code } : {}) });
  }
}
