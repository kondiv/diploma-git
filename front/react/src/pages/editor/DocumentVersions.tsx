import { useState } from 'react';
import { ApiError, errorMessage } from '../../api/client';
import { versionsApi, type DocumentVersion, type ServerBlock } from '../../api/documents';
import { useApiQuery } from '../../api/useApiQuery';
import { AppButton } from '../../components/app/AppButton';
import { Badge } from '../../components/app/Badge';
import dialog from '../../components/app/ConfirmDialog.module.css';
import { useToast } from '../../components/app/toastContext';
import { CommitIcon, ExportIcon } from '../../components/icons';
import { Modal } from '../../components/ui/Modal';
import { formatDate, formatTime } from '../../utils/format';
import styles from './DocumentVersions.module.css';

interface Props {
  documentId: string;
  documentTitle: string;
  draftSha256: string;
  draftPending: boolean;
  readOnly: boolean;
  onClose: () => void;
}

const TITLE_ID = 'document-versions-title';

function VersionInfo({ version }: { version: DocumentVersion }) {
  return (
    <div className={styles.info}>
      <div className={styles.heading}>
        <strong>Версия {version.number}</strong>
        {version.isCurrent && <Badge tone="success">Совпадает с черновиком</Badge>}
      </div>
      <p className={styles.message}>{version.message}</p>
      <p className={styles.meta}>
        {version.authorName} · {formatDate(version.createdAtUtc)}, {formatTime(version.createdAtUtc)} ·{' '}
        {version.sizeBytes.toLocaleString('ru-RU')} байт · <code title={version.id}>{version.id.slice(0, 8)}</code>
      </p>
    </div>
  );
}

/** Только текстовые данные старого DOCX: не монтируем второй редактор и не посылаем команды изменения. */
function PreviewBlock({ block }: { block: ServerBlock }) {
  if (block.table) {
    return (
      <>
        {block.caption && <p>{block.caption}</p>}
        <table><tbody>{block.table.rows.map((row, i) => (
          <tr key={i}>{row.map((cell, j) => <td key={j}>{cell}</td>)}</tr>
        ))}</tbody></table>
      </>
    );
  }
  if (block.type === 'Image') return <p>{block.caption || block.image?.altText || '[Рисунок]'}</p>;
  if (block.type === 'PageBreak') return <hr />;
  if (block.type.includes('Heading')) return <h3>{block.text}</h3>;
  return <p>{block.text}</p>;
}

function VersionPreview({ documentId, versionId }: { documentId: string; versionId: string }) {
  const preview = useApiQuery((signal) => versionsApi.preview(documentId, versionId, signal), [documentId, versionId]);
  if (preview.error) return <p className={dialog.error} role="alert">{errorMessage(preview.error)}</p>;
  if (!preview.data) return <p role="status">Загружаем текст…</p>;
  return (
    <>
      <p className={styles.meta}>Текст версии для чтения. Чтобы увидеть исходное оформление, скачайте DOCX.</p>
      <article className={styles.preview} aria-label="Текст сохранённой версии">
        {preview.data.blocks.length === 0 && <p>В документе нет текстовых блоков.</p>}
        {preview.data.blocks.map((block, index) => <PreviewBlock key={index} block={block} />)}
      </article>
    </>
  );
}

export function DocumentVersions({ documentId, documentTitle, draftSha256, draftPending, readOnly, onClose }: Props) {
  const toast = useToast();
  const history = useApiQuery((signal) => versionsApi.list(documentId, signal), [documentId, draftSha256]);
  const [message, setMessage] = useState('');
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState('');
  const [downloading, setDownloading] = useState<string | null>(null);
  const [selectedId, setSelectedId] = useState<string | null>(null);
  const { data, isLoading } = history;
  const selected = data?.versions.find((item) => item.id === selectedId);
  const head = data?.versions[0];
  const changed = data && data.currentSha256.toLowerCase() !== draftSha256.toLowerCase();
  const canCreate = data?.canCreate && !readOnly && !draftPending && !changed && !head?.isCurrent;
  const canSubmit = canCreate && message.trim() && !saving && !isLoading && !history.error;

  async function create() {
    if (!data || !canSubmit) return;
    setSaving(true);
    setError('');
    try {
      const version = await versionsApi.create(documentId, {
        message: message.trim(), expectedSha256: data.currentSha256, expectedHead: head?.id ?? null,
      });
      // Записали уже сохранённые байты, черновик не менялся.
      history.setData({ ...data, versions: [version, ...data.versions] });
      setMessage('');
      toast.show(`Версия ${version.number} сохранена`, 'success');
    } catch (reason) {
      const conflict = reason instanceof ApiError && reason.status === 409;
      setError(conflict ? 'Черновик или история изменились. Проверьте обновлённый список версий.' : errorMessage(reason));
      if (reason instanceof ApiError && [403, 404, 409].includes(reason.status)) history.reload();
    } finally {
      setSaving(false);
    }
  }

  async function download(version: DocumentVersion) {
    setDownloading(version.id);
    try {
      await versionsApi.download(documentId, version);
    } catch (reason) {
      toast.show(errorMessage(reason), 'error');
      if (reason instanceof ApiError && [403, 404].includes(reason.status)) history.reload();
    } finally {
      setDownloading(null);
    }
  }

  function downloadButton(version: DocumentVersion) {
    return (
      <AppButton size="sm" loading={downloading === version.id} disabled={!!downloading || saving}
        aria-label={`Скачать DOCX версии ${version.number}`} icon={<ExportIcon size={15} stroke="currentColor" />}
        onClick={() => void download(version)}>
        Скачать DOCX
      </AppButton>
    );
  }

  return (
    <Modal labelledBy={TITLE_ID} onClose={saving ? undefined : onClose}>
      <div className={dialog.body} key={selected?.id ?? 'list'}>
        <header className={styles.info}>
          <h2 className={dialog.title} id={TITLE_ID}>История версий</h2>
          <p className={styles.meta}>{documentTitle}</p>
        </header>
        {selected ? (
          <>
            <VersionInfo version={selected} />
            <VersionPreview documentId={documentId} versionId={selected.id} />
          </>
        ) : (
          <>
            {history.error != null && <p className={dialog.error} role="alert">{errorMessage(history.error)}</p>}
            {error && <p className={dialog.error} role="alert">{error}</p>}
            {isLoading && <p className={styles.meta} role="status">Загружаем версии…</p>}
            {data && (
              <>
                {data.canCreate && !readOnly && (
                  <div className={styles.draft}>
                    {draftPending ? (
                      <p role="status">Перед созданием версии дождитесь сохранения правок в редакторе.</p>
                    ) : changed ? (
                      <p role="alert">Черновик на сервере изменился. Откройте документ заново, чтобы увидеть правки.</p>
                    ) : head?.isCurrent ? (
                      <p>После сохранения последней версии черновик не менялся.</p>
                    ) : (
                      <form onSubmit={(event) => { event.preventDefault(); void create(); }}>
                        <label htmlFor="version-message">Что изменилось в документе?</label>
                        <div className={styles.actions}>
                          <input id="version-message" value={message} maxLength={200} required disabled={saving}
                            placeholder="Например, уточнены цель и задачи работы"
                            onChange={(event) => setMessage(event.target.value)} />
                          <AppButton variant="primary" type="submit" disabled={!canSubmit} loading={saving}
                            icon={<CommitIcon size={16} stroke="currentColor" />}>
                            Сохранить версию
                          </AppButton>
                        </div>
                      </form>
                    )}
                  </div>
                )}
                {!data.versions.length && <p className={dialog.description}>Сохранённых версий пока нет.</p>}
                <ol className={styles.versions}>
                  {data.versions.map((version) => (
                    <li key={version.id} className={styles.row}>
                      <VersionInfo version={version} />
                      <div className={styles.actions}>
                        <AppButton size="sm" variant="ghost" disabled={saving}
                          aria-label={`Открыть версию ${version.number}`} onClick={() => setSelectedId(version.id)}>
                          Открыть
                        </AppButton>
                        {downloadButton(version)}
                      </div>
                    </li>
                  ))}
                </ol>
              </>
            )}
          </>
        )}
      </div>
      <footer className={dialog.footer}>
        {selected ? (
          <>
            <AppButton size="sm" variant="ghost" onClick={() => setSelectedId(null)}>К списку</AppButton>
            {downloadButton(selected)}
          </>
        ) : (
          <AppButton size="sm" variant="ghost" disabled={isLoading || saving}
            onClick={() => { setError(''); history.reload(); }}>
            Обновить список
          </AppButton>
        )}
        <AppButton size="sm" disabled={saving} onClick={onClose}>Закрыть</AppButton>
      </footer>
    </Modal>
  );
}
