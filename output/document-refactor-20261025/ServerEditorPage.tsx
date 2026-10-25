import { useCallback, useEffect, useMemo, useRef, useState, type ReactNode } from 'react';
import { Link, useBlocker, useNavigate, useParams } from 'react-router';
import { ApiError, errorMessage } from '../../api/client';
import { DOCUMENT_TITLE_MAX_LENGTH, documentsApi, stylesApi, type DocumentDetails } from '../../api/documents';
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
import { ObjectCaptionDialog } from './ObjectCaptionDialog';
import { PagedDocument } from './PagedDocument';
import { computeNumbers } from './numbering';
import styles from './ServerEditorPage.module.css';
import { WorkspaceOutline } from './WorkspaceOutline';
import { OBJECT_TYPES } from './DocumentObject';
import type { ServerBlock } from '../../api/documents';

// Каждое сохранение — новый DOCX на сервере, а gateway ограничивает частоту: пауза длиннее, чем в демо.
const AUTOSAVE_DELAY_MS = 1500;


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
  const [inspectorOpen, setInspectorOpen] = useState(() => window.matchMedia('(min-width: 1051px)').matches);
  const [linkText, setLinkText] = useState('');
  const [pendingObject, setPendingObject] = useState<ServerBlock | null>(null);
  const [linkUrl, setLinkUrl] = useState('');
  const [assignedStyle, setAssignedStyle] = useState(details.style);
  const [applyingStyle, setApplyingStyle] = useState(false);
  const styleChangeInFlight = useRef(false);
  const availableStyles = useApiQuery((signal) => access.groupId
    ? stylesApi.listForGroup(access.groupId, signal) : stylesApi.list(signal), [access.groupId]);

  const readOnly = forbidden || gone || applyingStyle;
  useEffect(() => {
    const media = window.matchMedia('(min-width: 1051px)');
    const resize = () => setInspectorOpen(media.matches);
    media.addEventListener('change', resize);
    return () => media.removeEventListener('change', resize);
  }, []);
  const style = useMemo(() => styleFromServer(assignedStyle), [assignedStyle]);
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
    setBlocks((list) => list.map((block) => (block.id === activeBlock.id ? { ...block, type } : block)));
  };

  const applyStyle = async (styleId: string) => {
    if (readOnly || !styleId || styleChangeInFlight.current) return;
    styleChangeInFlight.current = true;
    setApplyingStyle(true);
    try {
      if (!await save()) return;
      const result = await documentsApi.applyStyle(details.id, styleId);
      const updated = toEditorBlocks(result.content);
      setAssignedStyle(result.style);
      setBlocks(updated);
      setSavedBlocks(updated);
      savedBlocksRef.current = updated;
      latest.current = { blocks: updated, title: latest.current.title };
      setStatus({ kind: 'saved', at: new Date() });
      toast.show('Стиль применён. Текст и ссылки сохранены.');
    } catch (reason) { toast.show(errorMessage(reason), 'error'); }
    finally { styleChangeInFlight.current = false; setApplyingStyle(false); }
  };

  const setLink = (remove: boolean) => {
    if (readOnly || !activeBlock) return;
    const target = linkText || activeBlock.text;
    const start = activeBlock.text.indexOf(target);
    if (start < 0 || !target) { toast.show('Укажите текст, который встречается в выбранном абзаце.', 'error'); return; }
    let safe = false;
    try { safe = ['http:', 'https:', 'mailto:'].includes(new URL(linkUrl).protocol); } catch { safe = /^#[A-Za-z_][A-Za-z0-9_]{0,39}$/.test(linkUrl); }
    if (!remove && !safe) { toast.show('Используйте https://, http://, mailto: или #закладку.', 'error'); return; }
    const source = toServerContent([activeBlock]).blocks[0];
    const input = source.runs ?? [{ text: source.text, link: null }];
    const output: NonNullable<typeof source.runs> = [];
    let offset = 0;
    const end = start + target.length;
    for (const run of input) {
      for (const [a, b, link] of [
        [0, Math.max(0, start - offset), run.link],
        [Math.max(0, start - offset), Math.min(run.text.length, end - offset), remove ? null : linkUrl],
        [Math.max(0, end - offset), run.text.length, run.link],
      ] as const) {
        const text = run.text.slice(Math.min(run.text.length, a), Math.min(run.text.length, b));
        if (b > a && text) output.push({ ...run, text, link });
      }
      offset += run.text.length;
    }
    setBlocks((previous) => previous.map((block) => block.id === activeBlock.id ? { ...block, source: { ...source, runs: output } } : block));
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
      toast.show('Выберите PNG или JPEG размером не более 2 МБ.', 'error'); return;
    }
    try {
      const data = await new Promise<string>((resolve, reject) => {
        const reader = new FileReader(); reader.onload = () => resolve(String(reader.result)); reader.onerror = reject; reader.readAsDataURL(file);
      });
      const dimensions = await new Promise<HTMLImageElement>((resolve, reject) => {
        const image = new Image(); image.onload = () => resolve(image); image.onerror = reject; image.src = data;
      });
      const width = Math.min(120, 120 * dimensions.naturalWidth / dimensions.naturalHeight);
      setPendingObject({ type: 'Image', text: '', image: { dataBase64: data.split(',')[1], contentType: file.type,
        altText: file.name, widthMm: Math.max(1, width), heightMm: Math.max(1, width * dimensions.naturalHeight / dimensions.naturalWidth) } });
    } catch { toast.show('Не удалось прочитать изображение.', 'error'); }
  };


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
        title={supported ? undefined : 'Этот вид блока пока не поддерживается.'}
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
      {pendingObject && <ObjectCaptionDialog kind={pendingObject.type as 'Table' | 'Image'} onClose={() => setPendingObject(null)}
        onInsert={(caption) => { insertObject({ ...pendingObject, caption }); setPendingObject(null); }} />}
      <div className={styles.fileBar}>
        <div className={styles.fileInfo}>
          <span className={styles.eyebrow}>ПРОСТРАНСТВО ДЛЯ ИССЛЕДОВАНИЯ <Badge tone="neutral">{readOnly ? 'Просмотр' : 'В работе'}</Badge></span>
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
              {assignedStyle ? <Link to={`/app/styles/${assignedStyle.id}${access.groupId ? `?group=${access.groupId}` : ''}`}>{style.name}</Link> : style.name}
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
          <AppButton size="sm" variant="ghost" aria-expanded={inspectorOpen} onClick={() => setInspectorOpen(!inspectorOpen)}>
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

      <div className={styles.toolbar} role="toolbar" aria-label="Оформление абзаца">
        <button type="button" className={styles.tool} disabled={readOnly} title="Жирный (Ctrl+B)"
          aria-label="Жирный" onMouseDown={(event) => event.preventDefault()}
          onClick={() => controllerRef.current?.toggleBold?.()}><strong>Ж</strong></button>
        <label>Стиль документа <select aria-label="Стиль документа" disabled={readOnly || !availableStyles.data}
          value={assignedStyle?.id ?? ''} onChange={(event) => void applyStyle(event.target.value)}>
          <option value="" disabled>Базовый ГОСТ</option>
          {assignedStyle && !availableStyles.data?.some((item) => item.id === assignedStyle.id)
            && <option value={assignedStyle.id}>{assignedStyle.name}</option>}
          {availableStyles.data?.map((item) => <option key={item.id} value={item.id}>{item.name}</option>)}
        </select></label>
        {!readOnly && assignedStyle && <AppButton size="sm" onClick={() => void applyStyle(assignedStyle.id)}>Применить настройки стиля</AppButton>}
          {availableStyles.error != null && <button type="button" onClick={availableStyles.reload}>Повторить загрузку стилей</button>}
        <select aria-label="Вид блока" disabled={readOnly} value={activeBlock?.type ?? 'body'} onChange={(event) => setActiveType(event.target.value as BlockType)}>
          {Object.entries(BLOCK_LABELS).filter(([type]) => !OBJECT_TYPES.has(type) && !['figure-caption', 'table-caption'].includes(type) && (!type.startsWith('heading-') || Number(type.slice(-1)) <= 4 || assignedStyle?.definition.blockStyles.styles.some((item) => item.kind === `Heading${type.slice(-1)}`))).map(([type, label]) => <option key={type} value={type}>{label}</option>)}
        </select>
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
          <label className={styles.tool}><ImageIcon size={17} stroke="currentColor" /> Изображение
            <input type="file" accept="image/png,image/jpeg" disabled={readOnly} style={{ maxWidth: 180 }} onChange={(event) => {
              const file = event.target.files?.[0]; if (file) void insertImage(file); event.target.value = '';
            }} />
          </label>
          <button type="button" disabled={readOnly} onClick={() => setPendingObject({ type: 'Table', text: '', table: { rows: [['', ''], ['', '']], headerRow: true } })}>Таблица</button>
          <button type="button" disabled={readOnly} onClick={() => insertObject({ type: 'Footnote', text: 'Текст сноски' })}>Сноска</button>
          <button type="button" disabled={readOnly} onClick={() => {
            if (blocks.some((item) => item.type === 'table-of-contents')) { setBlocks((previous) => [...previous]); toast.show('Оглавление обновлено.'); }
            else insertObject({ type: 'TableOfContents', text: '' });
          }}>Добавить / обновить оглавление</button>
          <button type="button" disabled={readOnly} onClick={() => insertObject({ type: 'PageBreak', text: '' })}>Разрыв страницы</button>
          {assignedStyle && <Link to={`/app/styles/${assignedStyle.id}`}>Колонтитулы и номера страниц</Link>}
        </div>
      </div>

      {!readOnly && activeBlock && !OBJECT_TYPES.has(activeBlock.type) && <div className={styles.toolbar} aria-label="Ссылки и параметры списка">
        <label>Текст ссылки <input value={linkText} placeholder="Весь абзац, если пусто" onChange={(event) => setLinkText(event.target.value)} /></label>
        <label>Адрес <input value={linkUrl} placeholder="https://example.org" onChange={(event) => setLinkUrl(event.target.value)} /></label>
        <AppButton size="sm" onClick={() => setLink(false)}>Добавить ссылку</AppButton>
        <AppButton size="sm" onClick={() => setLink(true)}>Убрать ссылку</AppButton>
        <label>Закладка <input value={activeBlock.source?.bookmark ?? ''} placeholder="chapter_1" onChange={(event) => {
          const source = toServerContent([activeBlock]).blocks[0];
          setBlocks((previous) => previous.map((block) => block.id === activeBlock.id ? { ...block, source: { ...source, bookmark: event.target.value || null } } : block));
        }} /></label>
        {['numbered-list', 'unordered-list', 'lettered-list', 'bibliography-item'].includes(activeBlock.type) && <>
          <label>Уровень <input type="number" min={1} max={9} value={activeBlock.source?.listLevel ?? 1} onChange={(event) => {
            const source = toServerContent([activeBlock]).blocks[0];
            const level = Math.max(1, Math.min(9, Number(event.target.value)));
            setBlocks((previous) => previous.map((block) => block.id === activeBlock.id ? { ...block, source: { ...source, listLevel: level } } : block));
          }} /></label>
          <AppButton size="sm" onClick={() => {
            const source = toServerContent([activeBlock]).blocks[0];
            setBlocks((previous) => previous.map((block) => block.id === activeBlock.id ? { ...block, source: { ...source, listStartAt: 1 } } : block));
          }}>Начать список заново</AppButton>
        </>}
      </div>}

      <div className={`${styles.workspace} ${inspectorOpen ? '' : styles.workspaceWide}`}>
        <WorkspaceOutline><aside className={styles.outline} aria-label="Структура работы">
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
        </aside></WorkspaceOutline>

        <PagedDocument definition={assignedStyle?.definition}>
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

        <aside className={`${styles.side} ${inspectorOpen ? styles.sideOpen : styles.sideClosed}`}>
          <div className={styles.inspectorHeader}><strong>Панель документа</strong><button type="button" aria-label="Закрыть панель документа" onClick={() => setInspectorOpen(false)}>×</button></div>
          <div className={styles.actions}>
            <span className={styles.sideTitle}>Обсуждения</span>
            <p className={styles.actionsHint}>
              Здесь появятся комментарии к выделенным фрагментам. Серверное обсуждение пока недоступно.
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
