import { useCallback, useEffect, useMemo, useRef, useState } from 'react';
import { Link, useBlocker } from 'react-router';
import { ApiError, errorMessage } from '../../api/client';
import {
  COMMENT_SELECTION_MAX_LENGTH,
  DOCUMENT_TITLE_MAX_LENGTH,
  commentsApi,
  documentsApi,
  stylesApi,
  type DocumentComment,
  type DocumentDetails,
} from '../../api/documents';
import { useApiQuery } from '../../api/useApiQuery';
import { ResizableCommentsPanel } from './ResizableCommentsPanel';
import { useCurrentUser } from '../../auth/currentUserContext';
import { AppButton } from '../../components/app/AppButton';
import { Badge } from '../../components/app/Badge';
import { ConfirmDialog } from '../../components/app/ConfirmDialog';
import { useToast } from '../../components/app/toastContext';
import {
  BranchIcon,
  CommentIcon,
  ArrowRightIcon,
  ListIcon,
} from '../../components/icons';
import type { BlockType, DocumentBlock } from '../../demo/types';
import type { DocumentAccess } from '../../documents/access';
import { styleFromServer, toEditorBlocks, toServerContent } from '../../documents/serverModel';
import { formatTime } from '../../utils/format';
import { BlockEditor, type BlockEditorController } from './BlockEditor';
import { ObjectCaptionDialog } from './ObjectCaptionDialog';
import { PagedDocument } from './PagedDocument';
import { computeNumbers } from './numbering';
import styles from './ServerEditorPage.module.css';
import { OBJECT_TYPES } from './DocumentObject';
import type { ServerBlock } from '../../api/documents';

import { isSupportedLink, replaceBlockLink } from './linkEditing';
import { readImageBlock } from './imageImport';
import { DocumentHeaderActions } from './DocumentHeaderActions';
import type { SaveStatus } from './SaveStatus';
import { DocumentToolbar } from './DocumentToolbar';
import { BlockPropertiesPanel } from './BlockPropertiesPanel';
import {
  anchorComment,
  caretPosition,
  clearCommentHighlights,
  paintCommentHighlights,
  scrollToAnchor,
  selectionAnchor,
  supportsTextHighlights,
  type TextAnchor,
} from './commentAnchors';
import { DocumentComments, type CommentDraft } from './DocumentComments';
import commentStyles from './DocumentComments.module.css';

// Сохранение рабочего DOCX ограничено паузой, чтобы не исчерпывать лимит gateway.
const AUTOSAVE_DELAY_MS = 1500;
// Боковое меню, структура работы и лист A4 вместе занимают примерно столько.
const OUTLINE_FITS_QUERY = '(min-width: 1321px)';

export function ServerDocumentEditor({ details, access }: { details: DocumentDetails; access: DocumentAccess }) {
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
  const [downloading, setDownloading] = useState(false);
  // Структура работы лежит на холсте слева от листа; по умолчанию открыта, если рядом с ней лист помещается целиком.
  const [outlineOpen, setOutlineOpen] = useState(() => window.matchMedia(OUTLINE_FITS_QUERY).matches);
  const [linkText, setLinkText] = useState('');
  const [pendingObject, setPendingObject] = useState<ServerBlock | null>(null);
  const [linkUrl, setLinkUrl] = useState('');
  const [assignedStyle, setAssignedStyle] = useState(details.style);
  // Версия сохранённого DOCX: новый комментарий привязывается именно к ней.
  const commitSha = useRef(details.commitSha);
  // Пустой документ показывает один абзац; его UUID сохраняется вместе с первым набранным текстом.
  const placeholderId = useMemo(() => crypto.randomUUID(), []);
  const [applyingStyle, setApplyingStyle] = useState(false);
  const styleChangeInFlight = useRef(false);
  const availableStyles = useApiQuery((signal) => access.groupId
    ? stylesApi.listForGroup(access.groupId, signal) : stylesApi.list(signal), [access.groupId]);

  const readOnly = forbidden || gone || applyingStyle;
  useEffect(() => {
    const media = window.matchMedia(OUTLINE_FITS_QUERY);
    const resize = () => setOutlineOpen(media.matches);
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
        const result = await documentsApi.update(details.id, {
          title: trimmedTitle && trimmedTitle !== savedTitle ? trimmedTitle : undefined,
          content: toServerContent(snapshot.blocks),
        });
        commitSha.current = result.commitSha;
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
  const blocker = useBlocker(
    ({ currentLocation, nextLocation }) =>
      dirty && !readOnly && currentLocation.pathname !== nextLocation.pathname,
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
      commitSha.current = result.commitSha;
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
    if (!remove && !isSupportedLink(linkUrl)) {
      toast.show('Используйте https://, http://, mailto: или #закладку.', 'error');
      return;
    }

    const updated = replaceBlockLink(activeBlock, start, target.length, remove ? null : linkUrl);
    setBlocks(previous => previous.map(block => block.id === activeBlock.id ? updated : block));
  };

  // Структура работы: структурные заголовки (ВВЕДЕНИЕ, ЗАКЛЮЧЕНИЕ) — на первом уровне вместе с главами.
  const headings = blocks.filter((block) => block.type.startsWith('heading-') || block.type === 'structural-heading');
  const headingIds = headings.map((heading) => heading.id).join(' ');
  const knownHeadings = useRef<Set<string> | null>(null);
  // Новый заголовок сразу виден в структуре: список прокручивается к нему.
  useEffect(() => {
    const ids = headingIds ? headingIds.split(' ') : [];
    const known = knownHeadings.current;
    knownHeadings.current = new Set(ids);
    const created = known && ids.find((id) => !known.has(id));
    if (!created) return;
    document.getElementById(`outline-${created}`)?.scrollIntoView({ block: 'nearest' });
    // Глава или структурный заголовок начинаются с нового листа: после пересчёта страниц
    // заголовок может оказаться ниже экрана — прокручиваем документ к нему.
    const timer = window.setTimeout(() => {
      const element = document.getElementById(`block-${created}`);
      const viewport = element?.closest('[aria-label="Страницы документа"]')?.parentElement?.getBoundingClientRect();
      const rect = element?.getBoundingClientRect();
      if (element && viewport && rect && (rect.top < viewport.top + 24 || rect.bottom > viewport.bottom - 24)) {
        element.scrollIntoView({ block: 'center', behavior: 'smooth' });
      }
    }, 160);
    return () => window.clearTimeout(timer);
  }, [headingIds]);

  // Клик под текстом: курсор в конец последнего абзаца; после таблицы или рисунка — новый абзац.
  const focusDocumentEnd = () => {
    if (readOnly) return;
    const last = blocks[blocks.length - 1];
    if (!last) {
      controllerRef.current?.focusBlock(placeholderId);
    } else if (!OBJECT_TYPES.has(last.type)) {
      controllerRef.current?.focusBlock(last.id);
    } else {
      const paragraph: DocumentBlock = { id: crypto.randomUUID(), type: 'body', text: '' };
      setBlocks((previous) => [...previous, paragraph]);
      controllerRef.current?.focusBlock(paragraph.id);
    }
  };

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
      setPendingObject(await readImageBlock(file));
    } catch { toast.show('Не удалось прочитать изображение.', 'error'); }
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
    setBlocks((previous) => previous.map((block) => block.id === activeBlock.id
      ? { ...block, source: { ...source, ...changes } }
      : block));
  };

  // ---------- Комментарии к фрагментам ----------
  const { user } = useCurrentUser();
  const comments = useApiQuery((signal) => commentsApi.list(details.id, signal), [details.id], { sync: ['Document', 'DocumentComment', 'Group'] });
  const [commentsOpen, setCommentsOpen] = useState(false);
  // Колонка комментариев занимает место справа; на экране уже 1700 px структура на это время скрывается.
  const outlineHiddenForComments = useRef(false);
  const toggleComments = (open: boolean) => {
    setCommentsOpen(open);
    if (open && outlineOpen && window.innerWidth < 1700) {
      outlineHiddenForComments.current = true;
      setOutlineOpen(false);
    } else if (!open && outlineHiddenForComments.current) {
      outlineHiddenForComments.current = false;
      setOutlineOpen(true);
    }
  };
  const [activeCommentId, setActiveCommentId] = useState<string | null>(null);
  const [draft, setDraft] = useState<CommentDraft | null>(null);
  const [selection, setSelection] = useState<(CommentDraft & { x: number; y: number; tooLong: boolean }) | null>(null);
  const [pendingCommentDelete, setPendingCommentDelete] = useState<DocumentComment | null>(null);
  const workspace = useRef<HTMLDivElement>(null);
  const canModerate = (access.own && !access.groupId) || ['admin', 'Manager', 'Reviewer'].includes(access.groupRole ?? '');
  const commentList = comments.data;
  const anchors = useMemo(
    () => new Map((commentList ?? []).map((comment) => [comment.id, anchorComment(comment, blocks)] as const)),
    [commentList, blocks],
  );
  const openComments = (commentList ?? []).filter((comment) => comment.status === 'Open');
  // Активный фрагмент: черновик нового комментария или выбранный комментарий.
  const activeAnchor: TextAnchor | null = draft ?? (activeCommentId ? anchors.get(activeCommentId) ?? null : null);
  const textHighlights = supportsTextHighlights();

  // Подсвечиваются только сами фрагменты; после перерисовки и пагинации диапазоны строятся заново.
  useEffect(() => {
    const visible = openComments.map((comment) => anchors.get(comment.id)).filter((anchor): anchor is TextAnchor => Boolean(anchor));
    let inner = 0;
    const outer = requestAnimationFrame(() => {
      inner = requestAnimationFrame(() => paintCommentHighlights(visible, activeAnchor));
    });
    return () => { cancelAnimationFrame(outer); cancelAnimationFrame(inner); };
  });
  useEffect(() => clearCommentHighlights, []);

  // Плавающая кнопка «Комментировать» над выделенным фрагментом.
  useEffect(() => {
    const update = () => {
      const anchor = selectionAnchor(workspace.current);
      const range = anchor ? window.getSelection()?.getRangeAt(0) : null;
      if (!anchor || !range) { setSelection(null); return; }
      const rect = range.getBoundingClientRect();
      setSelection({ ...anchor, x: rect.left + rect.width / 2, y: rect.top, tooLong: anchor.end - anchor.start > COMMENT_SELECTION_MAX_LENGTH });
    };
    document.addEventListener('selectionchange', update);
    document.addEventListener('scroll', update, true);
    return () => {
      document.removeEventListener('selectionchange', update);
      document.removeEventListener('scroll', update, true);
    };
  }, []);

  const startComment = () => {
    if (!selection || selection.tooLong) return;
    setDraft({ blockId: selection.blockId, start: selection.start, end: selection.end, text: selection.text });
    setActiveCommentId(null);
    if (!commentsOpen) toggleComments(true);
    setSelection(null);
    window.getSelection()?.removeAllRanges();
  };

  const selectComment = (comment: DocumentComment) => {
    setDraft(null);
    setActiveCommentId(comment.id);
    const anchor = anchors.get(comment.id);
    if (anchor) scrollToAnchor(anchor);
    else document.getElementById(`block-${comment.blockId}`)?.scrollIntoView({ block: 'center', behavior: 'smooth' });
  };

  const submitDraft = async (text: string) => {
    if (!draft) return;
    try {
      // Комментарий привязывается к сохранённой версии: несохранённые правки сначала уходят на сервер.
      if (!readOnly && latest.current.blocks !== savedBlocksRef.current && !(await save())) {
        toast.show('Не удалось сохранить документ — комментарий не отправлен.', 'error');
        return;
      }
      while (inFlight.current) await inFlight.current;
      const block = savedBlocksRef.current.find((item) => item.id === draft.blockId);
      let { start, end } = draft;
      if (block && block.text.slice(start, end) !== draft.text) {
        const first = block.text.indexOf(draft.text);
        if (first < 0 || block.text.indexOf(draft.text, first + 1) >= 0) {
          toast.show('Фрагмент изменился, пока вы писали комментарий. Выделите его заново.', 'error');
          return;
        }
        start = first;
        end = first + draft.text.length;
      }
      const created = await commentsApi.create(details.id, {
        commitSha: commitSha.current, blockId: draft.blockId, rangeStart: start, rangeEnd: end, text,
      });
      comments.setData((list) => [...(list ?? []), created]);
      setDraft(null);
      setActiveCommentId(created.id);
    } catch (reason) {
      toast.show(errorMessage(reason), 'error');
    }
  };

  const replaceComment = (updated: DocumentComment) =>
    comments.setData((list) => (list ?? []).map((comment) => (comment.id === updated.id ? updated : comment)));

  const setCommentResolved = async (comment: DocumentComment, resolved: boolean) => {
    try {
      replaceComment(await (resolved ? commentsApi.resolve : commentsApi.reopen)(details.id, comment.id));
      if (resolved && activeCommentId === comment.id) setActiveCommentId(null);
    } catch (reason) {
      toast.show(errorMessage(reason), 'error');
    }
  };

  // Клик по подсвеченному тексту выбирает его комментарий, если панель комментариев открыта.
  const activateCommentAtCaret = () => {
    if (!commentsOpen) return;
    const caret = caretPosition(workspace.current);
    if (!caret) return;
    const hit = openComments.find((comment) => {
      const anchor = anchors.get(comment.id);
      return anchor && anchor.blockId === caret.blockId && caret.offset >= anchor.start && caret.offset <= anchor.end;
    });
    if (hit) { setDraft(null); setActiveCommentId(hit.id); }
  };

  // Редактор стиля открывается со ссылкой назад на этот документ (StyleEditorPage читает returnTo).
  const styleHref = assignedStyle ? `/app/styles/${assignedStyle.id}${access.groupId ? `?group=${access.groupId}` : ''}` : null;
  const styleLinkState = { returnTo: `/app/documents/${details.id}` };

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
          {/* Статус версии стоит справа от названия; поле растёт по длине названия. */}
          <div className={styles.titleRow}>
          <span className={styles.titleSizer} data-value={title}>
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
          </span>
          <Badge tone="neutral">В работе</Badge>
          </div>
          <span className={styles.meta}>
            <span className={styles.branch} title="Ветки появятся вместе с API версий документа (GIT-3 #108)">
              <BranchIcon size={15} />
            Основной вариант
            </span>
            <span>
              стиль:{' '}
              {styleHref ? <Link to={styleHref} state={styleLinkState}>{style.name}</Link> : style.name}
            </span>
            {access.groupName && <Badge tone="blue">{access.groupName}</Badge>}
            {readOnly && <Badge tone="neutral">Только чтение</Badge>}
            {statusText && (
              <span className={styles.saved} aria-live="polite" title={statusText}>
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
          <AppButton size="sm" variant="ghost" icon={<CommentIcon size={15} stroke="currentColor" />}
            aria-expanded={commentsOpen} aria-controls="document-comments"
            onClick={() => toggleComments(!commentsOpen)}>
            Комментарии{openComments.length > 0 && <Badge tone="violet">{openComments.length}</Badge>}
          </AppButton>
          <DocumentHeaderActions
            documentId={details.id}
            canShare={access.own && !access.groupId}
            isGroupDocument={Boolean(access.groupId)}
            readOnly={readOnly}
            downloading={downloading}
            onDownloadDocx={() => void download()}
          />
        </div>
      </div>

      <DocumentToolbar
        readOnly={readOnly}
        activeType={activeBlock?.type}
        assignedStyle={assignedStyle}
        styleHref={styleHref}
        styleLinkState={styleLinkState}
        availableStyles={availableStyles.data}
        hasStylesError={availableStyles.error != null}
        blockProperties={!readOnly && activeBlock && !OBJECT_TYPES.has(activeBlock.type) ? (
          <BlockPropertiesPanel
            block={activeBlock}
            linkText={linkText}
            linkUrl={linkUrl}
            onLinkTextChange={setLinkText}
            onLinkUrlChange={setLinkUrl}
            onSetLink={setLink}
            onUpdateSource={updateActiveSource}
          />
        ) : null}
        onReloadStyles={availableStyles.reload}
        onApplyStyle={(id) => void applyStyle(id)}
        onSetType={setActiveType}
        onToggleBold={() => controllerRef.current?.toggleBold?.()}
        onInsertImage={(file) => void insertImage(file)}
        onCreateTable={() => setPendingObject({
          type: 'Table', text: '', table: { rows: [['', ''], ['', '']], headerRow: true },
        })}
        onInsertObject={insertObject}
        onUpdateContents={updateContents}
        pageSetup={!readOnly && activeBlock ? (activeBlock.source?.pageSetup ?? null) : undefined}
        onSetPageSetup={(pageSetup) => updateActiveSource({ pageSetup })}
      />

      <div ref={workspace}
        className={[styles.workspace, outlineOpen ? styles.workspaceOutline : null, commentsOpen ? styles.workspaceComments : null].filter(Boolean).join(' ')}
        onMouseUp={activateCommentAtCaret} onKeyUp={activateCommentAtCaret}>
        {!outlineOpen && (
          <button type="button" className={styles.outlineToggle} aria-label="Показать структуру работы" title="Показать структуру работы"
            aria-expanded={false} aria-controls="document-outline" onClick={() => setOutlineOpen(true)}>
            <ListIcon size={17} stroke="currentColor" />
          </button>
        )}
        <aside id="document-outline" className={outlineOpen ? styles.outlinePanel : styles.outlinePanelClosed} aria-label="Структура работы">
          <button type="button" className={styles.outlineBack} aria-label="Скрыть структуру работы" title="Скрыть структуру работы"
            aria-expanded={outlineOpen} aria-controls="document-outline" onClick={() => setOutlineOpen(false)}>
            <ArrowRightIcon size={17} stroke="currentColor" />
          </button>
          <strong className={styles.outlineTitle}>Структура работы</strong>
          <nav className={styles.outline}>
          {headings.length === 0 ? (
            <p className={styles.outlineEmpty}>Добавьте заголовки — они появятся здесь.</p>
          ) : (
            <ul className={styles.outlineList}>
              {headings.map((heading) => (
                <li key={heading.id}>
                  <button
                    type="button"
                    id={`outline-${heading.id}`}
                    className={heading.id === activeBlockId ? styles.outlineItemActive : styles.outlineItem}
                    data-level={heading.type === 'structural-heading' ? '1' : heading.type.slice(-1)}
                    onClick={() => controllerRef.current?.focusBlock(heading.id, undefined, 'center')}
                  >
                    <span className={styles.outlineText}>{heading.text || 'Без названия'}</span>
                  </button>
                </li>
              ))}
            </ul>
          )}
        </nav>
        </aside>

        <PagedDocument definition={assignedStyle?.definition} onClickBelowContent={focusDocumentEnd}>
          {blocks.length === 0 && readOnly ? (
            <p className={styles.outlineEmpty}>Документ пуст.</p>
          ) : (
            <BlockEditor
              blocks={blocks.length ? blocks : [{ id: placeholderId, type: 'body', text: '' }]}
              onChange={setBlocks}
              style={style}
              numbers={numbers}
              activeBlockId={activeBlockId}
              onActiveChange={setActiveBlockId}
              // Без CSS Custom Highlight API (старые браузеры) подсвечивается хотя бы абзац с комментарием.
              commentedIds={textHighlights ? EMPTY_SET : new Set(openComments.map((comment) => comment.blockId))}
              highlightedId={textHighlights ? null : activeAnchor?.blockId ?? null}
              controllerRef={controllerRef}
              readOnly={readOnly}
            />
          )}
        </PagedDocument>

        {commentsOpen && (
          <ResizableCommentsPanel>
          <DocumentComments
            documentId={details.id}
            onReplied={comments.reload}
            comments={comments.data}
            error={comments.error}
            anchors={anchors}
            activeId={activeCommentId}
            draft={draft}
            currentUserId={user.id}
            canModerate={canModerate}
            onClose={() => { toggleComments(false); setDraft(null); setActiveCommentId(null); }}
            onRetry={comments.reload}
            onSelect={selectComment}
            onClearSelection={() => setActiveCommentId(null)}
            onSubmitDraft={submitDraft}
            onCancelDraft={() => setDraft(null)}
            onSetResolved={setCommentResolved}
            onDelete={async (comment) => setPendingCommentDelete(comment)}
          />
          </ResizableCommentsPanel>
        )}
      </div>

      {selection && !draft && (
        <button
          type="button"
          className={commentStyles.selectionButton}
          style={{ left: selection.x, top: selection.y }}
          disabled={selection.tooLong}
          title={selection.tooLong ? `Комментировать можно фрагмент до ${COMMENT_SELECTION_MAX_LENGTH} символов` : undefined}
          // Кнопка не должна снимать выделение до того, как мы его прочитаем.
          onMouseDown={(event) => event.preventDefault()}
          onClick={startComment}
        >
          <CommentIcon size={14} stroke="currentColor" />
          {selection.tooLong ? 'Слишком длинный фрагмент' : 'Комментировать'}
        </button>
      )}

      {pendingCommentDelete && (
        <ConfirmDialog
          title="Скрыть своё сообщение?"
          description="Текст сообщения будет скрыт. Обсуждение, ответы и его статус сохранятся."
          confirmLabel="Скрыть сообщение"
          tone="danger"
          onClose={() => setPendingCommentDelete(null)}
          onConfirm={async () => {
            await commentsApi.remove(details.id, pendingCommentDelete.id);
            replaceComment({ ...pendingCommentDelete, isDeleted: true, text: '', deletedAtUtc: new Date().toISOString() });
            setPendingCommentDelete(null);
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

