// Загружает документ, управляет состоянием редактора и сохраняет изменения через API.
import { useCallback, useEffect, useMemo, useRef, useState } from 'react';
import { Link, useBlocker, useNavigate } from 'react-router';
import { ApiError, errorMessage } from '../../api/client';
import {
  DOCUMENT_TITLE_MAX_LENGTH,
  documentsApi,
  stylesApi,
  type DocumentDetails,
} from '../../api/documents';
import { useApiQuery } from '../../api/useApiQuery';
import { AppButton } from '../../components/app/AppButton';
import { Badge } from '../../components/app/Badge';
import { ConfirmDialog } from '../../components/app/ConfirmDialog';
import { useToast } from '../../components/app/toastContext';
import { BranchIcon, CommitIcon, ExportIcon } from '../../components/icons';
import type { BlockType, DocumentBlock } from '../../demo/types';
import type { DocumentAccess } from '../../documents/access';
import { deleteDocument } from '../../documents/operations';
import { changeBlockType } from '../../documents/changeBlockType';
import { styleFromServer, toEditorBlocks, toServerContent } from '../../documents/serverModel';
import { formatTime } from '../../utils/format';
import { BlockEditor, type BlockEditorController } from './BlockEditor';
import { ObjectCaptionDialog } from './ObjectCaptionDialog';
import { PagedDocument } from './PagedDocument';
import { computeNumbers } from './numbering';
import styles from './ServerEditorPage.module.css';
import { WorkspaceOutline } from './WorkspaceOutline';
import { OBJECT_TYPES } from './DocumentObject';
import type { ServerBlock } from '../../api/documents';

import { isSupportedLink, replaceBlockLink } from './linkEditing';
import { readImageBlock } from './imageImport';
import { DocumentInspector } from './DocumentInspector';
import type { SaveStatus } from './SaveStatus';
import { DocumentToolbar } from './DocumentToolbar';
import { BlockPropertiesToolbar } from './BlockPropertiesToolbar';

// Сохранение рабочего DOCX ограничено паузой, чтобы не исчерпывать лимит gateway.
const AUTOSAVE_DELAY_MS = 1500;

export function ServerDocumentEditor({
  details,
  access,
}: {
  details: DocumentDetails;
  access: DocumentAccess;
}) {
  const navigate = useNavigate();
  const toast = useToast();
  const controllerRef = useRef<BlockEditorController | null>(null);

  const initialBlocks = useMemo(() => toEditorBlocks(details.content), [details.content]);
  const [blocks, setBlocks] = useState<DocumentBlock[]>(initialBlocks);
  const [title, setTitle] = useState(details.title);
  const [savedTitle, setSavedTitle] = useState(details.title);
  const [activeBlockId, setActiveBlockId] = useState<string | null>(null);
  const [status, setStatus] = useState<SaveStatus>({ kind: 'saved', at: null });
  const [forbidden, setForbidden] = useState(access.canEdit === false);
  const [gone, setGone] = useState(false);
  const [confirmDelete, setConfirmDelete] = useState(false);
  const [downloading, setDownloading] = useState(false);
  const [inspectorOpen, setInspectorOpen] = useState(() => window.matchMedia('(min-width: 1051px)').matches);
  const [linkText, setLinkText] = useState('');
  const [pendingObject, setPendingObject] = useState<ServerBlock | null>(null);
  const [linkUrl, setLinkUrl] = useState('');
  const [assignedStyle, setAssignedStyle] = useState(details.style);
  const [applyingStyle, setApplyingStyle] = useState(false);
  const styleChangeInFlight = useRef(false);
  const availableStyles = useApiQuery(
    (signal) => (access.groupId ? stylesApi.listForGroup(access.groupId, signal) : stylesApi.list(signal)),
    [access.groupId],
  );

  const readOnly = forbidden || gone || applyingStyle;
  useEffect(() => {
    const media = window.matchMedia('(min-width: 1051px)');
    const resize = () => setInspectorOpen(media.matches);
    media.addEventListener('change', resize);
    return () => media.removeEventListener('change', resize);
  }, []);
  const imported = details.content.importedStyle != null;
  const style = useMemo(() => {
    if (!details.content.importedStyle) {
      return styleFromServer(assignedStyle);
    }

    return styleFromServer({
      id: assignedStyle?.id ?? 'imported',
      name: assignedStyle?.name ?? 'Исходное оформление DOCX',
      definition: details.content.importedStyle,
      createdByUserId: assignedStyle?.createdByUserId ?? null,
      groupId: null,
      isSystem: false,
    });
  }, [assignedStyle, details.content.importedStyle]);
  const numbers = useMemo(() => computeNumbers(blocks, style), [blocks, style]);
  const activeBlock = blocks.find((block) => block.id === activeBlockId);

  // Что подтверждено сервером: «сохранено» показываем только после успешного ответа.
  const [savedBlocks, setSavedBlocks] = useState(initialBlocks);
  const savedBlocksRef = useRef(initialBlocks);
  const latest = useRef({ blocks, title });
  const inFlight = useRef<Promise<void> | null>(null);
  const dirty = blocks !== savedBlocks || title.trim() !== savedTitle;

  useEffect(() => {
    latest.current = { blocks, title };
  }, [blocks, title]);

  const save = useCallback(async (): Promise<boolean> => {
    if (readOnly) return false;
    // Сохранения выполняются строго по очереди: параллельные PUT могли бы записать старую версию последней.
    while (inFlight.current) await inFlight.current;
    const snapshot = latest.current;
    const trimmedTitle = snapshot.title.trim().slice(0, DOCUMENT_TITLE_MAX_LENGTH);
    if (snapshot.blocks === savedBlocksRef.current && (!trimmedTitle || trimmedTitle === savedTitle))
      return true;

    let ok = false;
    const run = (async () => {
      setStatus({ kind: 'saving' });
      try {
        await documentsApi.update(details.id, {
          title: trimmedTitle && trimmedTitle !== savedTitle ? trimmedTitle : undefined,
          content: toServerContent(snapshot.blocks),
        });
        savedBlocksRef.current = snapshot.blocks;
        setSavedBlocks(snapshot.blocks);
        if (trimmedTitle) setSavedTitle(trimmedTitle);
        setStatus({ kind: 'saved', at: new Date() });
        ok = true;
      } catch (reason) {
        if (reason instanceof ApiError && reason.status === 403) {
          setForbidden(true);
          setStatus({ kind: 'error', message: 'Нет прав на изменение: правки не сохранены.' });
        } else if (reason instanceof ApiError && reason.status === 404) {
          setGone(true);
          setStatus({ kind: 'error', message: 'Документ удалён или доступ отозван: правки не сохранены.' });
        } else if (reason instanceof TypeError) {
          setStatus({ kind: 'offline' });
        } else {
          setStatus({ kind: 'error', message: errorMessage(reason) });
        }
      }
    })();
    inFlight.current = run;
    await run;
    inFlight.current = null;
    return ok;
  }, [details.id, readOnly, savedTitle]);

  // Автосохранение черновика после паузы в наборе. Это не коммит и в историю версий не попадает.
  useEffect(() => {
    if (readOnly || !dirty) return;
    const timer = window.setTimeout(() => void save(), AUTOSAVE_DELAY_MS);
    return () => window.clearTimeout(timer);
  }, [blocks, title, dirty, readOnly, save]);

  // Сеть вернулась — повторяем сохранение, не дожидаясь нового ввода.
  useEffect(() => {
    if (status.kind !== 'offline') return;
    const retry = () => void save();
    window.addEventListener('online', retry);
    return () => window.removeEventListener('online', retry);
  }, [status.kind, save]);

  // Несохранённые правки не теряются молча: ни при закрытии вкладки, ни при переходе внутри приложения.
  useEffect(() => {
    if (!dirty || readOnly) return;
    const warn = (event: BeforeUnloadEvent) => event.preventDefault();
    window.addEventListener('beforeunload', warn);
    return () => window.removeEventListener('beforeunload', warn);
  }, [dirty, readOnly]);
  // После удаления документа уходим со страницы без вопроса о несохранённых правках.
  const leaving = useRef(false);
  const blocker = useBlocker(
    ({ currentLocation, nextLocation }) =>
      dirty && !readOnly && !leaving.current && currentLocation.pathname !== nextLocation.pathname,
  );

  const download = async () => {
    setDownloading(true);
    try {
      // Скачивается версия сервера, поэтому сначала сохраняем последние правки.
      if (dirty && !readOnly && !(await save())) {
        toast.show('Сначала нужно сохранить изменения — повторите позже.', 'error');
        return;
      }
      await documentsApi.download(details.id, savedTitle);
    } catch (reason) {
      toast.show(errorMessage(reason), 'error');
    } finally {
      setDownloading(false);
    }
  };

  const setActiveType = (type: BlockType) => {
    if (readOnly) return;
    if (activeBlock && OBJECT_TYPES.has(activeBlock.type)) return;
    if (!activeBlock) {
      toast.show('Поставьте курсор в абзац, который нужно оформить.', 'info');
      return;
    }
    setBlocks((list) => list.map((block) => (block.id === activeBlock.id ? changeBlockType(block, type) : block)));
  };

  const applyStyle = async (styleId: string) => {
    if (readOnly || !styleId || styleChangeInFlight.current) return;
    styleChangeInFlight.current = true;
    setApplyingStyle(true);
    try {
      if (!(await save())) return;
      const result = await documentsApi.applyStyle(details.id, styleId);
      const updated = toEditorBlocks(result.content);
      setAssignedStyle(result.style);
      setBlocks(updated);
      setSavedBlocks(updated);
      savedBlocksRef.current = updated;
      latest.current = { blocks: updated, title: latest.current.title };
      setStatus({ kind: 'saved', at: new Date() });
      toast.show('Стиль применён. Текст и ссылки сохранены.');
    } catch (reason) {
      toast.show(errorMessage(reason), 'error');
    } finally {
      styleChangeInFlight.current = false;
      setApplyingStyle(false);
    }
  };

  const setLink = (remove: boolean) => {
    if (readOnly || !activeBlock) return;
    const target = linkText || activeBlock.text;
    const start = activeBlock.text.indexOf(target);
    if (start < 0 || !target) {
      toast.show('Укажите текст, который встречается в выбранном абзаце.', 'error');
      return;
    }
    if (!remove && !isSupportedLink(linkUrl)) {
      toast.show('Используйте https://, http://, mailto: или #закладку.', 'error');
      return;
    }

    const updated = replaceBlockLink(activeBlock, start, target.length, remove ? null : linkUrl);
    setBlocks((previous) => previous.map((block) => (block.id === activeBlock.id ? updated : block)));
  };

  const headings = blocks.filter((block) => block.type.startsWith('heading-'));

  const insertObject = (source: ServerBlock) => {
    if (readOnly) return;
    const [object] = toEditorBlocks({ blocks: [source] });
    const after = { id: crypto.randomUUID(), type: 'body' as const, text: '' };
    setBlocks((previous) => {
      const at = previous.findIndex((item) => item.id === activeBlockId);
      const index = at < 0 ? previous.length : at + 1;
      return [...previous.slice(0, index), object, after, ...previous.slice(index)];
    });
    setActiveBlockId(object.id);
  };
  const insertImage = async (file: File) => {
    if (!['image/png', 'image/jpeg'].includes(file.type) || file.size > 2097152) {
      toast.show('Выберите PNG или JPEG размером не более 2 МБ.', 'error');
      return;
    }
    try {
      setPendingObject(await readImageBlock(file));
    } catch {
      toast.show('Не удалось прочитать изображение.', 'error');
    }
  };

  const updateContents = () => {
    if (blocks.some((block) => block.type === 'table-of-contents')) {
      setBlocks((previous) => [...previous]);
      toast.show('Оглавление обновлено.');
      return;
    }

    insertObject({ type: 'TableOfContents', text: '' });
  };

  const updateActiveSource = (changes: Partial<ServerBlock>) => {
    if (!activeBlock) return;
    const source = toServerContent([activeBlock]).blocks[0];
    setBlocks((previous) =>
      previous.map((block) =>
        block.id === activeBlock.id ? { ...block, source: { ...source, ...changes } } : block,
      ),
    );
  };

  const statusText = (() => {
    // В режиме чтения состояние показывает значок «Только чтение»; ошибку сохранения — отдельная строка.
    if (readOnly) return null;
    switch (status.kind) {
      case 'saved':
        if (dirty) return 'Есть несохранённые изменения';
        return status.at ? `Сохранено ${formatTime(status.at)}` : 'Сохранено на сервере';
      case 'saving':
        return 'Сохраняем…';
      case 'offline':
        return 'Нет связи — сохраним, когда сеть вернётся';
      case 'error':
        return null;
    }
  })();

  return (
    <div className={styles.page}>
      {pendingObject && (
        <ObjectCaptionDialog
          kind={pendingObject.type as 'Table' | 'Image'}
          onClose={() => setPendingObject(null)}
          onInsert={(caption) => {
            insertObject({ ...pendingObject, caption });
            setPendingObject(null);
          }}
        />
      )}
      <div className={styles.fileBar}>
        <div className={styles.fileInfo}>
          <span className={styles.eyebrow}>
            ПРОСТРАНСТВО ДЛЯ ИССЛЕДОВАНИЯ <Badge tone="neutral">{readOnly ? 'Просмотр' : 'В работе'}</Badge>
          </span>
          <input
            className={styles.title}
            value={title}
            maxLength={DOCUMENT_TITLE_MAX_LENGTH}
            readOnly={readOnly}
            onChange={(event) => setTitle(event.target.value)}
            onBlur={() => {
              if (!title.trim()) setTitle(savedTitle);
              else if (title.trim() !== savedTitle) void save();
            }}
            onKeyDown={(event) => {
              if (event.key === 'Enter') event.currentTarget.blur();
            }}
            aria-label="Название документа"
          />
          <span className={styles.meta}>
            <span className={styles.branch} title="Ветки появятся вместе с API версий документа (GIT-3 #108)">
              <BranchIcon size={15} />
              Основной вариант
            </span>
            <span>
              стиль:{' '}
              {assignedStyle ? (
                <Link
                  to={`/app/styles/${assignedStyle.id}${access.groupId ? `?group=${access.groupId}` : ''}`}
                >
                  {style.name}
                </Link>
              ) : (
                style.name
              )}
            </span>
            {access.groupName && <Badge tone="blue">{access.groupName}</Badge>}
            {readOnly && <Badge tone="neutral">Только чтение</Badge>}
            {statusText && (
              <span className={styles.saved} aria-live="polite">
                {statusText}
              </span>
            )}
            {status.kind === 'error' && (
              <span className={styles.saveError} role="alert">
                {status.message}{' '}
                {!readOnly && (
                  <button type="button" className={styles.inlineAction} onClick={() => void save()}>
                    Повторить
                  </button>
                )}
              </span>
            )}
          </span>
        </div>
        <div className={styles.fileActions}>
          <AppButton
            size="sm"
            variant="ghost"
            aria-expanded={inspectorOpen}
            onClick={() => setInspectorOpen(!inspectorOpen)}
          >
            Обсуждение и действия
          </AppButton>
          <AppButton
            size="sm"
            icon={<ExportIcon size={15} stroke="currentColor" />}
            loading={downloading}
            onClick={() => void download()}
            title="Скачать сохранённую на сервере версию в DOCX"
          >
            DOCX
          </AppButton>
          <AppButton
            size="sm"
            disabled
            icon={<BranchIcon size={15} stroke="currentColor" />}
            title="Ветки появятся вместе с API версий документа (GIT-3 #108)"
          >
            Новая ветка
          </AppButton>
          <AppButton
            size="sm"
            variant="primary"
            disabled
            icon={<CommitIcon size={15} stroke="currentColor" />}
            title="Коммиты появятся вместе с API истории документа (GIT-2 #107)"
          >
            Коммит
          </AppButton>
        </div>
      </div>

      {imported && (
        <p role="note">
          {assignedStyle
            ? `Стиль файла сохранён как «${assignedStyle.name}». Его можно использовать для новых документов. `
            : ''}
          Исходное оформление этого файла сохраняется при правках текста.
        </p>
      )}
      {!!details.content.importWarnings?.length && (
        <details>
          <summary>Особенности отображения DOCX ({details.content.importWarnings.length})</summary>
          {details.content.importWarnings.map((warning) => (
            <p key={warning} role="note">
              {warning}
            </p>
          ))}
          <p>
            Сложные элементы остаются в исходном файле. Для него смена профиля и добавление объектов
            ограничены, чтобы не потерять их оформление.
          </p>
        </details>
      )}
      <DocumentToolbar
        imported={imported}
        readOnly={readOnly || Boolean(activeBlock?.source?.isReadOnly)}
        activeType={activeBlock?.type}
        assignedStyle={assignedStyle}
        availableStyles={availableStyles.data}
        hasStylesError={availableStyles.error != null}
        onReloadStyles={availableStyles.reload}
        onApplyStyle={(id) => void applyStyle(id)}
        onSetType={setActiveType}
        onToggleBold={() => controllerRef.current?.toggleBold?.()}
        onInsertImage={(file) => void insertImage(file)}
        onCreateTable={() =>
          setPendingObject({
            type: 'Table',
            text: '',
            table: {
              rows: [
                ['', ''],
                ['', ''],
              ],
              headerRow: true,
            },
          })
        }
        onInsertObject={insertObject}
        onUpdateContents={updateContents}
      />

      {!readOnly && activeBlock && !OBJECT_TYPES.has(activeBlock.type) && (
        <BlockPropertiesToolbar
          block={activeBlock}
          linkText={linkText}
          linkUrl={linkUrl}
          onLinkTextChange={setLinkText}
          onLinkUrlChange={setLinkUrl}
          onSetLink={setLink}
          onUpdateSource={updateActiveSource}
        />
      )}

      <div className={`${styles.workspace} ${inspectorOpen ? '' : styles.workspaceWide}`}>
        <WorkspaceOutline>
          <aside className={styles.outline} aria-label="Структура работы">
            <span className={styles.sideTitle}>Структура работы</span>
            {headings.length === 0 ? (
              <p className={styles.outlineEmpty}>Добавьте заголовки — они появятся здесь.</p>
            ) : (
              <ul className={styles.outlineList}>
                {headings.map((heading) => (
                  <li key={heading.id}>
                    <button
                      type="button"
                      className={heading.id === activeBlockId ? styles.outlineItemActive : styles.outlineItem}
                      data-level={heading.type.slice(-1)}
                      onClick={() => controllerRef.current?.focusBlock(heading.id)}
                    >
                      <span className={styles.outlineText}>{heading.text || 'Без названия'}</span>
                    </button>
                  </li>
                ))}
              </ul>
            )}
          </aside>
        </WorkspaceOutline>

        <PagedDocument
          documentId={details.id}
          blocks={blocks}
          readOnly={readOnly}
          definition={details.content.importedStyle ?? assignedStyle?.definition}
        >
          {blocks.length === 0 && readOnly ? (
            <p className={styles.outlineEmpty}>Документ пуст.</p>
          ) : (
            <BlockEditor
              blocks={blocks.length ? blocks : [{ id: 'first', type: 'body', text: '' }]}
              onChange={setBlocks}
              style={style}
              numbers={numbers}
              activeBlockId={activeBlockId}
              onActiveChange={setActiveBlockId}
              commentedIds={EMPTY_SET}
              highlightedId={null}
              controllerRef={controllerRef}
              readOnly={readOnly}
            />
          )}
        </PagedDocument>

        <DocumentInspector
          allowImport={access.groupId === null}
          inspectorOpen={inspectorOpen}
          readOnly={readOnly}
          onClose={() => setInspectorOpen(false)}
          onDelete={() => setConfirmDelete(true)}
        />
      </div>

      {confirmDelete && (
        <ConfirmDialog
          title="Удалить документ?"
          description="Документ и его файл будут удалены с сервера. Отменить удаление нельзя."
          confirmLabel="Удалить навсегда"
          tone="danger"
          confirmationText={savedTitle}
          onClose={() => setConfirmDelete(false)}
          onConfirm={async () => {
            await deleteDocument({ id: details.id, groupId: access.groupId });
            leaving.current = true;
            setConfirmDelete(false);
            toast.show('Документ удалён.');
            navigate('/app', { replace: true });
          }}
        />
      )}

      {blocker.state === 'blocked' && (
        <ConfirmDialog
          title="Уйти без сохранения?"
          description="Последние правки ещё не сохранены на сервере и будут потеряны."
          confirmLabel="Уйти"
          tone="danger"
          onClose={() => blocker.reset()}
          onConfirm={async () => blocker.proceed()}
        />
      )}
    </div>
  );
}

const EMPTY_SET = new Set<string>();
