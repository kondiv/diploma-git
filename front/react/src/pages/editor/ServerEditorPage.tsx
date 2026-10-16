import { useCallback, useEffect, useMemo, useRef, useState, type ReactNode } from 'react';
import { Link, useBlocker, useNavigate, useParams } from 'react-router';
import { ApiError, errorMessage } from '../../api/client';
import { DOCUMENT_TITLE_MAX_LENGTH, documentsApi, type DocumentDetails } from '../../api/documents';
import { useApiQuery } from '../../api/useApiQuery';
import { useAuth } from '../../auth/authContext';
import { useCurrentUser } from '../../auth/currentUserContext';
import { AppButton } from '../../components/app/AppButton';
import { Badge } from '../../components/app/Badge';
import { ConfirmDialog } from '../../components/app/ConfirmDialog';
import { EmptyState, ErrorState, LoadingState } from '../../components/app/StateViews';
import { useToast } from '../../components/app/toastContext';
import {
  BookmarkIcon,
  BranchIcon,
  BulletListIcon,
  CommitIcon,
  ExportIcon,
  ImageIcon,
  NumberedListIcon,
  SendIcon,
  TrashIcon,
  UploadIcon,
  WandIcon,
} from '../../components/icons';
import { BLOCK_LABELS } from '../../demo/styleDefaults';
import type { BlockType, DocumentBlock } from '../../demo/types';
import { contentHiddenForGlobalAdmin, resolveDocumentAccess, type DocumentAccess } from '../../documents/access';
import { deleteDocument } from '../../documents/operations';
import { SERVER_BLOCK_TYPES, styleFromServer, toEditorBlocks, toServerContent } from '../../documents/serverModel';
import { formatTime } from '../../utils/format';
import { BlockEditor, type BlockEditorController } from './BlockEditor';
import { computeNumbers } from './numbering';
import styles from './EditorPage.module.css';

// Каждое сохранение — новый DOCX на сервере, а gateway ограничивает частоту: пауза длиннее, чем в демо.
const AUTOSAVE_DELAY_MS = 1500;
const UNSUPPORTED_HINT = 'Сервер пока сохраняет только абзацы и заголовки 1–2 уровня (DOC-4 #99).';

/** Серверный документ `/app/documents/:id`: сначала права и принадлежность, затем содержимое. */
export function ServerEditorPage() {
  const { documentId = '' } = useParams();
  const { user } = useCurrentUser();
  const { isGlobalAdmin } = useAuth();

  const access = useApiQuery(
    (signal) => resolveDocumentAccess(documentId, user.id, signal),
    [documentId, user.id],
  );

  if (access.error) return <ErrorState error={access.error} title="Документ недоступен" onRetry={access.reload} />;
  if (!access.data) return <LoadingState label="Проверяем доступ…" />;

  // #116: для глобального admin содержимое чужого документа не запрашивается вовсе.
  if (contentHiddenForGlobalAdmin(isGlobalAdmin, access.data)) {
    return (
      <EmptyState
        title="Содержимое недоступно"
        description="Глобальный администратор не просматривает содержимое чужих документов через интерфейс. Административные действия доступны в разделах групп."
        action={<AppButton to="/app">К моим файлам</AppButton>}
      />
    );
  }

  // key: смена документа или пользователя начинает загрузку и редактирование с чистого состояния.
  return <DocumentLoader key={`${user.id}:${documentId}`} documentId={documentId} access={access.data} />;
}

function DocumentLoader({ documentId, access }: { documentId: string; access: DocumentAccess }) {
  const document = useApiQuery((signal) => documentsApi.get(documentId, signal), [documentId]);

  if (document.error) {
    const notFound = document.error instanceof ApiError && document.error.status === 404;
    return notFound ? (
      <EmptyState
        title="Документ не найден"
        description="Документ удалён или у вас больше нет к нему доступа."
        action={<AppButton to="/app">К моим файлам</AppButton>}
      />
    ) : (
      <ErrorState error={document.error} title="Не удалось открыть документ" onRetry={document.reload} />
    );
  }
  if (!document.data) return <LoadingState label="Открываем документ…" />;
  return <ServerEditor details={document.data} access={access} />;
}

type SaveStatus =
  | { kind: 'saved'; at: Date | null }
  | { kind: 'saving' }
  | { kind: 'offline' }
  | { kind: 'error'; message: string };

function ServerEditor({ details, access }: { details: DocumentDetails; access: DocumentAccess }) {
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

  const readOnly = forbidden || gone;
  const style = useMemo(() => styleFromServer(details.style), [details.style]);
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
    if (snapshot.blocks === savedBlocksRef.current && (!trimmedTitle || trimmedTitle === savedTitle)) return true;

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
    if (readOnly || blocks === savedBlocks) return;
    const timer = window.setTimeout(() => void save(), AUTOSAVE_DELAY_MS);
    return () => window.clearTimeout(timer);
  }, [blocks, savedBlocks, readOnly, save]);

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
    if (!activeBlock) {
      toast.show('Поставьте курсор в абзац, который нужно оформить.', 'info');
      return;
    }
    setBlocks((list) => list.map((block) => (block.id === activeBlock.id ? { ...block, type } : block)));
  };

  const headings = blocks.filter((block) => block.type === 'heading-1' || block.type === 'heading-2');

  const toolButton = (type: BlockType, label: string, icon?: ReactNode) => {
    const supported = SERVER_BLOCK_TYPES.has(type);
    return (
      <button
        key={type}
        type="button"
        className={activeBlock?.type === type ? styles.toolActive : styles.tool}
        onMouseDown={(event) => event.preventDefault()}
        onClick={() => setActiveType(type)}
        aria-pressed={activeBlock?.type === type}
        disabled={readOnly || !supported}
        title={supported ? undefined : UNSUPPORTED_HINT}
      >
        {icon}
        {label}
      </button>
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
      <div className={styles.fileBar}>
        <div className={styles.fileInfo}>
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
              main
            </span>
            <span>
              стиль:{' '}
              {details.style ? <Link to={`/app/styles/${details.style.id}`}>{style.name}</Link> : style.name}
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

      <div className={styles.toolbar} role="toolbar" aria-label="Оформление абзаца">
        <div className={styles.toolGroup}>
          {toolButton('heading-1', BLOCK_LABELS['heading-1'])}
          {toolButton('heading-2', BLOCK_LABELS['heading-2'])}
          {toolButton('heading-3', BLOCK_LABELS['heading-3'])}
          {toolButton('body', BLOCK_LABELS.body)}
        </div>
        <div className={styles.toolGroup}>
          {toolButton(
            'numbered-list',
            BLOCK_LABELS['numbered-list'],
            <NumberedListIcon size={17} stroke="currentColor" />,
          )}
          {toolButton(
            'unordered-list',
            BLOCK_LABELS['unordered-list'],
            <BulletListIcon size={17} stroke="currentColor" />,
          )}
        </div>
        <div className={styles.toolGroup}>
          {toolButton(
            'bibliography-item',
            BLOCK_LABELS['bibliography-item'],
            <BookmarkIcon size={16} stroke="currentColor" />,
          )}
          <button type="button" className={styles.tool} disabled title={UNSUPPORTED_HINT}>
            <ImageIcon size={17} stroke="currentColor" />
            Изображение
          </button>
        </div>
      </div>

      <div className={styles.workspace}>
        <aside className={styles.outline} aria-label="Содержание">
          <span className={styles.sideTitle}>Содержание</span>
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

        <div className={styles.paper}>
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
        </div>

        <aside className={styles.side}>
          <div className={styles.actions}>
            <span className={styles.sideTitle}>Обсуждения</span>
            <p className={styles.actionsHint}>
              Комментарии к фрагментам появятся вместе с серверными обсуждениями (GROUP-7 #61, GROUP-8 #58).
            </p>
          </div>

          <div className={styles.actions}>
            <span className={styles.sideTitle}>Действия</span>
            <AppButton
              size="sm"
              disabled
              icon={<SendIcon size={15} stroke="currentColor" />}
              title="Запросы на проверку появятся с GROUP-10 #93"
            >
              Запросить проверку
            </AppButton>
            <AppButton
              size="sm"
              disabled
              icon={<WandIcon size={15} stroke="currentColor" />}
              title="Серверный движок оформления — DOC-6 #100"
            >
              Автоформатирование
            </AppButton>
            <AppButton
              size="sm"
              disabled
              icon={<UploadIcon size={15} stroke="currentColor" />}
              title="Импорт DOCX с отчётом — DOC-8 #62"
            >
              Импорт DOCX
            </AppButton>
            <AppButton
              size="sm"
              disabled
              icon={<ExportIcon size={15} stroke="currentColor" />}
              title="Серверный предпросмотр и PDF — DOC-9 #102"
            >
              Экспорт PDF
            </AppButton>
            <p className={styles.actionsHint}>
              Вид страницы в редакторе приблизительный: итоговое оформление задаёт серверный DOCX. Документ
              редактирует один человек одновременно — при параллельных правках сохранится последняя версия.
            </p>
            {!readOnly && (
              <AppButton
                size="sm"
                variant="danger"
                icon={<TrashIcon size={15} stroke="currentColor" />}
                onClick={() => setConfirmDelete(true)}
              >
                Удалить документ
              </AppButton>
            )}
          </div>
        </aside>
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
