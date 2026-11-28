import type { Operation } from '@mcsm/contracts';
import { ApiClientError } from '../api';

export function restoreStagingErrorKey(error: unknown) {
  if (!(error instanceof ApiClientError)) return undefined;
  if (error.code === 'BACKUP_TOO_LARGE') return 'restic.restoreTooLarge';
  if (error.code === 'RESTORE_STORAGE_LOW') return 'restic.restoreStorageLow';
  if (error.code === 'IMPORT_STAGING_QUOTA') return 'worldwork.backup.stagingFull';
  if (error.kind !== 'http' || error.status === undefined || error.status >= 500 || error.status === 408) {
    return 'worldwork.backup.stagingUnknown';
  }
  return undefined;
}

export function worldOperationDidNotStart(operation: Operation | undefined): boolean {
  return (operation?.state === 'interrupted' &&
    (operation.step === 'cancelled' || operation.error?.code === 'WORLD_QUEUE_RESTARTED')) ||
    operation?.state === 'failed' && (operation.step === 'waiting-rejected' ||
      (operation.kind === 'world-replace' && operation.error?.code === 'WORLD_REPLACEMENT_NOT_STARTED'));
}
