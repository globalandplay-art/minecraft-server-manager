import { useCallback, useEffect, useRef, useState } from 'react';
import type { WorldImportUploadResponse, WorldImportUploadsResponse } from '@mcsm/contracts';
import { api, errorMessage } from '../api';
import { formatBytes } from '../format';
import { number } from '../i18n';
import { WorldImportAction } from './WorldImportAction';
import { WorldIndependentImport } from './WorldIndependentImport';
import { WorldReplacement } from './WorldReplacement';
import { useTranslation } from 'react-i18next';
import { createWorldFolderArchive, WorldFolderError } from '../worldFolderArchive';

type UploadNotice = { key: string } | { error: unknown; discard?: true };

export function WorldImportUpload({ serverId, recoveryRequired = false, preferredUploadId = null, visible = true }: {
  serverId: string; recoveryRequired?: boolean; preferredUploadId?: string | null; visible?: boolean;
}) {
  return <WorldImportUploadInstance key={serverId} serverId={serverId} recoveryRequired={recoveryRequired} preferredUploadId={preferredUploadId} visible={visible} />;
}
function WorldImportUploadInstance({ serverId, recoveryRequired, preferredUploadId, visible }: {
  serverId: string; recoveryRequired: boolean; preferredUploadId: string | null; visible: boolean;
}) {
  const { t, i18n } = useTranslation();
  const [file, setFile] = useState<File | null>(null);
  const [busy, setBusy] = useState(false);
  const [packing, setPacking] = useState(false);
  const folderController = useRef<AbortController | null>(null);
  useEffect(() => () => folderController.current?.abort(), []);
  const [message, setMessage] = useState<UploadNotice | null>(null);
  const [result, setResult] = useState<WorldImportUploadResponse['data'] | null>(null);
  const [uploads, setUploads] = useState<WorldImportUploadsResponse['data'] | null>(null);
  const [listError, setListError] = useState<{ error: unknown } | null>(null);
  const [refresh, setRefresh] = useState(0);
  const [discarding, setDiscarding] = useState<string | null>(null);
  const [selectedImport, setSelectedImport] = useState<string | null>(preferredUploadId);
  const refreshUploads = useCallback(() => setRefresh((value) => value + 1), []);
  useEffect(() => {
    if (preferredUploadId) { setSelectedImport(preferredUploadId); refreshUploads(); }
  }, [preferredUploadId, refreshUploads]);
  const usableImport = uploads?.items.some((item) => item.id === selectedImport && item.state === 'validated') ? selectedImport : null;
  const controller = useRef<AbortController | null>(null);
  useEffect(() => () => controller.current?.abort(), []);
  useEffect(() => {
    if (!visible) return;
    const abort = new AbortController(); setListError(null);
    void api.worldImportUploads(serverId, abort.signal).then((response) => { if (!abort.signal.aborted) setUploads(response.data); })
      .catch((error: unknown) => { if (!abort.signal.aborted) { setUploads(null); setListError({ error }); } });
    return () => abort.abort();
  }, [serverId, refresh, visible]);
  const select = (selected?: File) => {
    setResult(null); setMessage(null);
    if (!selected || !/\.zip$/iu.test(selected.name) || selected.size < 1 || selected.size > 128 * 1024 ** 2) {
      setFile(null); setMessage({ key: 'worldwork.upload.invalid' }); return;
    }
    setFile(selected);
  };
  return <section className="resource-card page-stack">
    <h2>{t('worldwork.upload.title')}</h2>
    <p className="muted">{t('worldwork.upload.help')}</p>
    <p className="muted">{t('worldwork.upload.quotaHelp')}</p>
    <div onDragOver={(event) => event.preventDefault()} onDrop={(event) => {
      event.preventDefault(); if (!busy && !packing) select(event.dataTransfer.files.length === 1 ? event.dataTransfer.files[0] : undefined);
    }}>
      <label className="field-label">{t('worldwork.upload.select')}
        <input type="file" accept=".zip,application/zip" disabled={busy || packing} onChange={(event) => select(event.target.files?.[0])} />
      </label>
      <label className="field-label">{t('worldv2.folder.select')}
        <input type="file" multiple ref={input => { input?.setAttribute('webkitdirectory', ''); }} disabled={busy || packing}
          onChange={event => {
            const files = Array.from(event.target.files ?? []); if (!files.length) return;
            folderController.current?.abort(); const abort = new AbortController(); folderController.current = abort;
            setPacking(true); setFile(null); setResult(null); setMessage(null);
            void createWorldFolderArchive(files, abort.signal).then(archive => { if (!abort.signal.aborted) select(archive); })
              .catch((error: unknown) => { if (!abort.signal.aborted) setMessage({ key: `worldv2.folder.${error instanceof WorldFolderError ? error.code : 'invalid'}` }); })
              .finally(() => { if (!abort.signal.aborted) setPacking(false); });
          }} />
      </label>
      <p className="muted">{t(packing ? 'worldv2.folder.packing' : 'worldv2.folder.help')}</p>
    </div>
    {file ? <p>{file.name} · {formatBytes(file.size)}</p> : null}
    <button className="button button--secondary" disabled={busy || packing || Boolean(discarding) || !file || Boolean(result) || uploads?.occupiedSlots === 3} onClick={() => {
      if (!file || busy) return;
      const abort = new AbortController(); controller.current = abort;
      setBusy(true); setMessage(null); setResult(null);
      void api.uploadWorldZip(serverId, file, abort.signal).then((response) => {
        if (!abort.signal.aborted) setResult(response.data);
      }).catch((error: unknown) => { if (!abort.signal.aborted) setMessage({ error }); })
        .finally(() => { if (!abort.signal.aborted) { setBusy(false); setRefresh((value) => value + 1); } });
    }}>{t(busy ? 'worldwork.upload.busy' : 'worldwork.upload.submit')}</button>
    {message ? <p role="alert" className="inline-warning">{'key' in message ? t(message.key) :
      <>{errorMessage(message.error)} {message.discard ? t('worldwork.upload.discardUnknown') : null}</>}</p> : null}
    {result ? <div role="status"><p>{t('worldwork.upload.staged')}</p>
      <p>{t('worldwork.upload.version', { version: result.minecraftVersion })} · {t('worldwork.backup.files', { count: result.fileCount, formatted: number(result.fileCount) })} · {formatBytes(result.sizeBytes)}</p>
      <p className="muted">{t('worldwork.upload.next')}</p>
    </div> : null}
    <div className="page-stack">
      <h3>{t('worldwork.upload.list')}</h3>
      <button className="button button--secondary" disabled={busy || Boolean(discarding)} onClick={() => setRefresh((value) => value + 1)}>{t('worldwork.upload.refresh')}</button>
      {listError ? <p role="alert" className="inline-warning">{errorMessage(listError.error)}</p> : null}
      {uploads ? <><p className="muted">{t('worldwork.upload.quota', { occupied: number(uploads.occupiedSlots), limit: number(uploads.limit) })}</p>
        {!uploads.items.length ? <p>{t('worldwork.upload.empty')}</p> : uploads.items.map((item) => <div className="page-stack" key={item.id}>
          <p style={{ overflowWrap: 'anywhere' }}>{item.id}</p>
          {item.backupSource ? <p className="muted" style={{ overflowWrap: 'anywhere' }}>
            {t(`worldwork.upload.source.${item.backupSource.engine}`)}{' · '}
            <code>{item.backupSource.engine === 'restic' ? item.backupSource.snapshotId : item.backupSource.backupId}</code>
          </p> : null}
          <p>{t(item.state === 'validated' || item.state === 'incomplete' || item.state === 'consumed' ?
            `worldwork.upload.state.${item.state}` : 'worldwork.upload.state.unsafe')}</p>
          {item.lifecycle === 'failed' && <p>{t('worldwork.upload.lifecycle.failed')}</p>}
          {item.lifecycle === 'discard-pending' && <p>{t('worldwork.upload.lifecycle.discard-pending')}</p>}
          {item.lifecycle === 'requires-inspection' && <p>{t('worldwork.upload.lifecycle.requires-inspection')}</p>}
          {item.expiresAt && item.state !== 'consumed' && <p>{t('worldwork.upload.expires', { date: new Date(item.expiresAt).toLocaleString(i18n.language) })}</p>}
          {item.importOperationId ? <p style={{ overflowWrap: 'anywhere' }}>{t('worldwork.upload.operation', { id: item.importOperationId })}</p> : null}
          {item.state === 'validated' ? <button className="button button--secondary" disabled={busy || Boolean(discarding)} onClick={() => setSelectedImport(item.id)}>{t('worldwork.upload.choose')}</button> : null}
          <button className="button button--secondary" disabled={busy || Boolean(discarding) || !item.discardAllowed} onClick={() => {
            if (!window.confirm(t('worldwork.upload.confirmDiscard', { id: item.id }))) return;
            setDiscarding(item.id); setMessage(null);
            void api.discardWorldImportUpload(serverId, item.id, { confirmUploadId: item.id, revision: item.revision })
              .then(() => { if (result?.id === item.id) setResult(null); if (selectedImport === item.id) setSelectedImport(null); })
              .catch((error: unknown) => setMessage({ error, discard: true }))
              .finally(() => { setDiscarding(null); setRefresh((value) => value + 1); });
          }}>{t(discarding === item.id ? 'worldwork.upload.discarding' : 'worldwork.upload.discard')}</button>
        </div>)}</> : null}
    </div>
    {usableImport && usableImport === preferredUploadId ? <p role="status">{t('worldwork.backup.legacyStaged')}</p> : null}
    <WorldIndependentImport key={`independent-${serverId}`} serverId={serverId} uploadId={usableImport} onLifecycle={refreshUploads} />
    <WorldReplacement serverId={serverId} uploadId={usableImport} recoveryRequired={recoveryRequired} onLifecycle={refreshUploads} />
    <details><summary>{t('worldv2.legacy')}</summary>
      <WorldImportAction key={serverId} serverId={serverId} uploadId={usableImport} onLifecycle={refreshUploads} />
    </details>
  </section>;
}
