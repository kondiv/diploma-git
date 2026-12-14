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
import { toEditorBlocks } from '../../documents/serverModel';
import { formatTime } from '../../utils/format';
import type { BlockEditorController } from './editorController';
import { documentEditorApi, type EditorProjection } from '../../api/documentEditor';
import { ServerEditQueue, type CapturedCommand } from '../../documents/serverEditQueue';
import { ServerDocumentCanvas } from './ServerDocumentCanvas';
import { SERVER_BLOCK_TYPE_BY_EDITOR_TYPE } from '../../documents/blockTypes';
import { SourcePicker, type SourcePickerTarget } from './SourcePicker';
import { ObjectCaptionDialog } from './ObjectCaptionDialog';
import styles from './ServerEditorPage.module.css';
import { OBJECT_TYPES } from './objectTypes';
import type { ServerBlock } from '../../api/documents';

import { DocumentHeaderActions } from './DocumentHeaderActions';
import type { SaveStatus } from './SaveStatus';
import { DocumentToolbar } from './DocumentToolbar';
import { currentPageSetup, listControls } from './documentToolbarState';
import { BlockPropertiesPanel } from './BlockPropertiesPanel';
import {
  anchorComment,
  caretPosition,
  clearCommentHighlights,
  paintCommentHighlights,
  scrollToAnchor,
  selectionAnchor,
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
  const [pendingImage, setPendingImage] = useState<File | null>(null);
  const [pendingObject, setPendingObject] = useState<ServerBlock | null>(null);
  const [linkUrl, setLinkUrl] = useState('');
  const [assignedStyle, setAssignedStyle] = useState(details.style);
  // Версия сохранённого DOCX: новый комментарий привязывается именно к ней.
  const commitSha = useRef(details.commitSha);
  // Пустой документ показывает один абзац; его UUID сохраняется вместе с первым набранным текстом.
  const [citation, setCitation] = useState<SourcePickerTarget | null>(null);
  const [projection, setProjection] = useState<EditorProjection | null>(null);
  const [applyingStyle, setApplyingStyle] = useState(false);
  const styleChangeInFlight = useRef(false);
  const availableStyles = useApiQuery((signal) => access.groupId
    ? stylesApi.listForGroup(access.groupId, signal) : stylesApi.list(signal), [access.groupId]);

  const readOnly = forbidden || gone || applyingStyle || !projection;
  useEffect(() => {
    const media = window.matchMedia(OUTLINE_FITS_QUERY);
    const resize = () => setOutlineOpen(media.matches);
    media.addEventListener('change', resize);
    return () => media.removeEventListener('change', resize);
  }, []);
  const style = { name: assignedStyle?.name ?? 'Без стиля' };
  const activeBlock = blocks.find((block) => block.id === activeBlockId);

  const savedBlocksRef = useRef(initialBlocks);
  const updateComments = useRef<((items: DocumentComment[]) => void) | null>(null);
  const [pendingCommands, setPendingCommands] = useState(0);
  const commandQueue = useRef<ServerEditQueue | null>(null);
  const dirty = pendingCommands > 0 || title.trim() !== savedTitle;

  const adoptProjection = useCallback((result: EditorProjection) => {
    commitSha.current = result.document.commitSha;
    const received = toEditorBlocks(result.document.content);
    savedBlocksRef.current = received;
    setBlocks(received);
    setAssignedStyle(result.document.style);
    setSavedTitle(result.document.title);
    setProjection(result);
    if (result.comments) updateComments.current?.(result.comments);
    const target = result.citationTarget;
    if (target) {
      const rectangle = document.getElementById(`block-${target.blockId}`)?.getBoundingClientRect();
      setCitation({ ...target, left: rectangle?.left ?? 300, top: rectangle?.bottom ?? 200 });
    }
  }, []);

  useEffect(() => {
    const abort = new AbortController();
    let deferred: EditorProjection | null = null;
    let count = 0;
    const queue = new ServerEditQueue(commitSha.current,
      (revision, command) => documentEditorApi.edit(details.id, revision, command),
      result => {
        commitSha.current = result.document.commitSha;
        if (count > 0) deferred = result;
        else adoptProjection(result);
      },
      pending => {
        count = pending;
        setPendingCommands(pending);
        if (pending === 0 && deferred) {
          adoptProjection(deferred);
          deferred = null;
          setStatus({ kind: 'saved', at: new Date() });
        }
      },
      reason => {
        if (reason instanceof ApiError && reason.status === 403) setForbidden(true);
        if (reason instanceof ApiError && reason.status === 404) setGone(true);
        setStatus({ kind: 'error', message: errorMessage(reason) });
      });
    commandQueue.current = queue;
    documentEditorApi.get(details.id, abort.signal).then(result => queue.adopt(result)).catch(reason => {
      if (!abort.signal.aborted) setStatus({ kind: 'error', message: errorMessage(reason) });
    });
    return () => abort.abort();
  }, [details.id, adoptProjection]);

  const dispatchCommand = useCallback((command: CapturedCommand): Promise<boolean> => {
    if (readOnly) return Promise.resolve(false);
    setStatus({ kind: 'saving' });
    const selection = command.start == null && command.blockId
      ? controllerRef.current?.captureSelection?.() : null;
    const input = selection?.blockId === command.blockId ? { ...selection, ...command } : command;
    return commandQueue.current?.enqueue(input) ?? Promise.resolve(false);
  }, [readOnly]);

  const save = useCallback(async (): Promise<boolean> => {
    const queue = commandQueue.current;
    if (!queue) return false;
    if (!await queue.flush()) {
      try {
        if (!await queue.retry(await documentEditorApi.get(details.id))) return false;
      } catch (reason) {
        setStatus({ kind: 'error', message: errorMessage(reason) });
        return false;
      }
    }
    if (title.trim() === savedTitle) return true;
    return dispatchCommand({ action: 'Rename', text: title.trim() });
  }, [details.id, dispatchCommand, savedTitle, title]);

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
    void dispatchCommand({ action: 'ToggleType', blockId: activeBlock.id, type: SERVER_BLOCK_TYPE_BY_EDITOR_TYPE[type] });
  };

  const applyStyle = async (styleId: string) => {
    if (readOnly || !styleId || styleChangeInFlight.current) return;
    styleChangeInFlight.current = true;
    setApplyingStyle(true);
    try {
      if (!await save()) return;
      await documentsApi.applyStyle(details.id, styleId);
      commandQueue.current?.adopt(await documentEditorApi.get(details.id));
      setStatus({ kind: 'saved', at: new Date() });
      toast.show('Стиль применён. Текст и ссылки сохранены.');
    } catch (reason) { toast.show(errorMessage(reason), 'error'); }
    finally { styleChangeInFlight.current = false; setApplyingStyle(false); }
  };

  const setLink = (remove: boolean) => {
    if (readOnly || !activeBlock) return;
    const ok = controllerRef.current?.setLink?.(activeBlock.id, linkText, remove ? null : linkUrl);
    if (!ok) toast.show('Проверьте текст и адрес ссылки.', 'error');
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
    if (created) document.getElementById(`outline-${created}`)?.scrollIntoView({ block: 'nearest', behavior: 'smooth' });
  }, [headingIds]);

  const insertObject = (source: ServerBlock) => {
    if (readOnly) return;
    void dispatchCommand({ action: 'InsertObject', blockId: activeBlockId,
      type: source.type, caption: source.caption });
  };
  const insertImage = (file: File, caption: string | null) => {
    // FileReader только кодирует транспортное тело; размеры и оформление задаёт сервер.
    const reader = new FileReader();
    reader.onload = () => {
      const data = String(reader.result).split(',')[1];
      void dispatchCommand({ action: 'InsertImage', blockId: activeBlockId,
        imageDataBase64: data, contentType: file.type, text: file.name, caption });
    };
    reader.onerror = () => toast.show('Не удалось прочитать файл.', 'error');
    reader.readAsDataURL(file);
  };
  const updateContents = () => {
    void dispatchCommand({ action: 'UpdateContents', blockId: activeBlockId });
  };
  const updateActiveSource = (changes: Partial<ServerBlock>) => {
    if (!activeBlock) return;
    if ('bookmark' in changes) void dispatchCommand({ action: 'SetBookmark', blockId: activeBlock.id, bookmark: changes.bookmark });
    if ('pageSetup' in changes) void dispatchCommand({ action: 'SetPageSetup', blockId: activeBlock.id, pageSetup: changes.pageSetup });
    if ('listLevel' in changes) void dispatchCommand({ action: 'SetListLevel', blockId: activeBlock.id, listLevel: changes.listLevel });
    if ('listStartAt' in changes) void dispatchCommand({ action: 'RestartList', blockId: activeBlock.id, listStartAt: changes.listStartAt });
  };

  // ---------- Комментарии к фрагментам ----------
  const { user } = useCurrentUser();
  const comments = useApiQuery((signal) => commentsApi.list(details.id, signal), [details.id], { sync: ['Document', 'DocumentComment', 'Group'] });
  useEffect(() => { updateComments.current = comments.setData; }, [comments.setData]);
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
      if (!readOnly && !(await save())) {
        toast.show('Не удалось сохранить документ — комментарий не отправлен.', 'error');
        return;
      }
      await commandQueue.current?.flush();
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
      {citation && <SourcePicker target={citation} sources={projection?.sources ?? []}
        onClose={() => setCitation(null)}
        onChoose={sourceBlockId => {
          void dispatchCommand({ action: 'InsertCitation', blockId: citation.blockId,
            start: citation.offset, end: citation.offset, sourceBlockId });
          setCitation(null);
        }}
        onCreate={text => {
          void dispatchCommand({ action: 'CreateSourceCitation', blockId: citation.blockId,
            start: citation.offset, end: citation.offset, text });
          setCitation(null);
        }} />}
      {pendingImage && <ObjectCaptionDialog kind="Image" onClose={() => setPendingImage(null)}
        onInsert={caption => { insertImage(pendingImage, caption); setPendingImage(null); }} />}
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
            <span className={styles.branch} title="Отдельные ветки пока недоступны (GIT-3 #108)">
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
            documentTitle={savedTitle}
            draftSha256={projection?.document.commitSha ?? details.commitSha}
            draftPending={dirty || status.kind !== 'saved'}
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
        activeChecked={activeBlock?.source?.checked}
        activeAlignment={activeBlock?.source?.alignment}
        {...listControls(blocks, activeBlockId)}
        effectivePageSetup={currentPageSetup(blocks, activeBlockId, assignedStyle)}
        onCommand={action => {
          if (!activeBlock) return;
          if (action === 'PickSource') {
            const selection = controllerRef.current?.captureSelection?.();
            const rectangle = document.getElementById(`block-${activeBlock.id}`)?.getBoundingClientRect();
            setCitation({ blockId: activeBlock.id, offset: selection?.start ?? activeBlock.text.length,
              left: rectangle?.left ?? 300, top: rectangle?.bottom ?? 200 });
          } else {
            void dispatchCommand({ action, blockId: activeBlock.id });
          }
        }}
        onSetAlignment={alignment => {
          if (activeBlock) void dispatchCommand({ action: 'SetAlignment', blockId: activeBlock.id, alignment });
        }}
        onInsertImage={setPendingImage}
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

        <ServerDocumentCanvas projection={projection} readOnly={readOnly}
          onCommand={command => { void dispatchCommand(command); }}
          onActiveChange={setActiveBlockId} controllerRef={controllerRef} />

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
