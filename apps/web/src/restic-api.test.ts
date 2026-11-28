import { afterEach, expect, it, vi } from 'vitest';
import { api } from './api';

afterEach(() => vi.unstubAllGlobals());

it('sends restic credentials, backup and restore as guarded JSON objects', async () => {
  const fetchMock = vi.fn().mockImplementation(async () =>
    new Response(JSON.stringify({ error: { code: 'OPERATION_CONFLICT', message: 'fixture' } }),
      { status: 409, headers: { 'Content-Type': 'application/json' } }));
  vi.stubGlobal('fetch', fetchMock);
  const body = { directory: 'D:\\LT-backups', password: 'fixture-only', initialize: false };
  const key = crypto.randomUUID();
  const snapshotId = 'a'.repeat(64);
  const expectedRepository = { repositoryId: 'b'.repeat(64), directoryIdentity: 'c'.repeat(64) };
  await expect(api.connectRestic(body)).rejects.toMatchObject({ status: 409 });
  await expect(api.createResticBackup('test', 'world', key, expectedRepository)).rejects.toMatchObject({ status: 409 });
  await expect(api.stageResticRestore('test', 'world', snapshotId)).rejects.toMatchObject({ status: 409 });
  expect(fetchMock.mock.calls.map(([url, init]) => [url, JSON.parse(init.body), new Headers(init.headers).get('X-Manager-Intent')]))
    .toEqual([
      ['/api/v1/restic', body, 'local-ui'],
      ['/api/v1/servers/test/restic/snapshots', { worldId: 'world', expectedRepository }, 'local-ui'],
      ['/api/v1/servers/test/restic/stage-restore', { worldId: 'world', snapshotId, mode: 'replace' }, 'local-ui'],
    ]);
  expect(new Headers(fetchMock.mock.calls[1]![1].headers).get('Idempotency-Key')).toBe(key);
});
