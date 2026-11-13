import { useEffect, useRef, useState, type FormEvent, type ReactNode } from 'react';
import { COMMENT_TEXT_MAX_LENGTH, commentsApi, type DocumentComment, type CommentReply } from '../../api/documents';
import { ApiError, errorMessage } from '../../api/client';
import { subscribeThreadRefresh } from './threadRefresh';
import { useApiQuery } from '../../api/useApiQuery';
import { AppButton } from '../../components/app/AppButton';
import { Avatar } from '../../components/app/Avatar';
import { Badge } from '../../components/app/Badge';
import { CheckIcon, CommentIcon, TrashIcon } from '../../components/icons';
import { formatRelative } from '../../utils/format';
import type { TextAnchor } from './commentAnchors';
import editorStyles from './ServerEditorPage.module.css';
import styles from './DocumentComments.module.css';

export interface CommentDraft extends TextAnchor {
  text: string;
}

interface DocumentCommentsProps {
  documentId: string;
  comments: DocumentComment[] | undefined;
  error: unknown;
  anchors: Map<string, TextAnchor | null>;
  activeId: string | null;
  draft: CommentDraft | null;
  currentUserId: string;
  /** Может закрывать чужие комментарии: владелец личного документа, администратор, Manager, Reviewer. */
  canModerate: boolean;
  onClose: () => void;
  onRetry: () => void;
  onSelect: (comment: DocumentComment) => void;
  onClearSelection: () => void;
  onSubmitDraft: (text: string) => Promise<void>;
  onCancelDraft: () => void;
  onSetResolved: (comment: DocumentComment, resolved: boolean) => Promise<void>;
  onDelete: (comment: DocumentComment) => Promise<void>;
  onReplied: () => void;
}

const quote = (text: string) => (text.length > 140 ? `${text.slice(0, 140)}…` : text);

/** Правая панель комментариев: новый комментарий к выделенному фрагменту и список обсуждений. */
export function DocumentComments({
  documentId,
  comments,
  error,
  anchors,
  activeId,
  draft,
  currentUserId,
  canModerate,
  onClose,
  onRetry,
  onSelect,
  onClearSelection,
  onSubmitDraft,
  onCancelDraft,
  onSetResolved,
  onDelete,
  onReplied,
}: DocumentCommentsProps) {
  const [showResolved, setShowResolved] = useState(false);
  const visible = comments ?? [];
  const open = visible.filter((comment) => comment.status === 'Open');
  const resolved = visible.filter((comment) => comment.status === 'Resolved');
  // Порядок открытых — по положению в тексте не известен без блоков, поэтому по времени создания.
  const byDate = (a: DocumentComment, b: DocumentComment) => a.createdAtUtc.localeCompare(b.createdAtUtc);

  // Переход из текста раскрывает решённые; явное скрытие снимает их выбор.
  const hasActiveResolved = resolved.some((comment) => comment.id === activeId);
  const expanded = showResolved || hasActiveResolved;

  const renderCard = (comment: DocumentComment) => (
    <CommentCard
      key={comment.id}
      hidden={comment.status === 'Resolved' && !expanded}
      documentId={documentId}
      onReplied={onReplied}
      comment={comment}
      anchor={anchors.get(comment.id) ?? null}
      active={comment.id === activeId}
      currentUserId={currentUserId}
      canModerate={canModerate}
      onSelect={onSelect}
      onSetResolved={onSetResolved}
      onDelete={onDelete}
    />
  );

  return (
    <aside id="document-comments" className={editorStyles.commentsColumn} aria-label="Комментарии">
      <div className={editorStyles.inspectorHeader}>
        <strong>Комментарии {open.length > 0 && <Badge tone="violet">{open.length}</Badge>}</strong>
        <button type="button" aria-label="Закрыть комментарии" onClick={onClose}>
          ×
        </button>
      </div>

      {draft ? (
        <DraftForm draft={draft} onSubmit={onSubmitDraft} onCancel={onCancelDraft} />
      ) : null}

      {error ? (
        <p className={styles.error} role="alert">
          Не удалось загрузить комментарии.{' '}
          <button type="button" className={editorStyles.inlineAction} onClick={onRetry}>
            Повторить
          </button>
        </p>
      ) : !comments ? (
        <p className={styles.hint}>Загружаем комментарии…</p>
      ) : visible.length === 0 ? (
        <div className={styles.empty}>
          <CommentIcon size={22} stroke="currentColor" />
          <p>Комментариев пока нет.</p>
          <p className={styles.hint}>Выделите текст, чтобы добавить комментарий.</p>
        </div>
      ) : (
        <>
          <ul className={styles.list}>
            {/* A flat keyed array preserves card identity across status changes. */}
            {[
              ...[...open].sort(byDate).map(renderCard),
              <li key="resolved-toggle" hidden={resolved.length === 0}>
              <button
                type="button"
                className={styles.resolvedToggle}
                aria-expanded={expanded}
                onClick={() => {
                  setShowResolved(!expanded);
                  if (expanded && hasActiveResolved) onClearSelection();
                }}
              >
                {expanded ? 'Скрыть решённые' : `Решённые (${resolved.length})`}
              </button>
              </li>,
              ...[...resolved].sort(byDate).map(renderCard),
            ]}
          </ul>
        </>
      )}
    </aside>
  );
}

function DraftForm({
  draft,
  onSubmit,
  onCancel,
}: {
  draft: CommentDraft;
  onSubmit: (text: string) => Promise<void>;
  onCancel: () => void;
}) {
  const [text, setText] = useState('');
  const [sending, setSending] = useState(false);
  const field = useRef<HTMLTextAreaElement>(null);
  useEffect(() => field.current?.focus({ preventScroll: true }), [draft]);

  const submit = async (event: FormEvent) => {
    event.preventDefault();
    if (!text.trim() || sending) return;
    setSending(true);
    // После успешной отправки форма исчезает вместе с черновиком; при ошибке текст остаётся для повтора.
    try {
      await onSubmit(text.trim());
    } finally {
      setSending(false);
    }
  };

  return (
    <form className={styles.draft} onSubmit={(event) => void submit(event)}>
      <blockquote className={styles.quote}>{quote(draft.text)}</blockquote>
      <textarea
        ref={field}
        className={styles.textarea}
        value={text}
        maxLength={COMMENT_TEXT_MAX_LENGTH}
        rows={3}
        placeholder="Комментарий к выделенному фрагменту"
        aria-label="Текст комментария"
        onChange={(event) => setText(event.target.value)}
        onKeyDown={(event) => {
          if (event.key === 'Enter' && (event.ctrlKey || event.metaKey)) void submit(event);
          if (event.key === 'Escape' && !sending) onCancel();
        }}
      />
      <div className={styles.draftActions}>
        <AppButton size="sm" variant="ghost" onClick={onCancel} disabled={sending}>
          Отмена
        </AppButton>
        <AppButton size="sm" variant="primary" type="submit" loading={sending} disabled={!text.trim()}>
          Отправить
        </AppButton>
      </div>
    </form>
  );
}

function CommentCard({
  hidden,
  documentId,
  onReplied,
  comment,
  anchor,
  active,
  currentUserId,
  canModerate,
  onSelect,
  onSetResolved,
  onDelete,
}: {
  hidden: boolean;
  documentId: string;
  onReplied: () => void;
  comment: DocumentComment;
  anchor: TextAnchor | null;
  active: boolean;
  currentUserId: string;
  canModerate: boolean;
  onSelect: (comment: DocumentComment) => void;
  onSetResolved: (comment: DocumentComment, resolved: boolean) => Promise<void>;
  onDelete: (comment: DocumentComment) => Promise<void>;
}) {
  const [busy, setBusy] = useState(false);
  const [threadOpen, setThreadOpen] = useState<boolean | null>(null);
  const expanded = !hidden && (threadOpen ?? active);
  const isAuthor = comment.authorUserId === currentUserId;
  const resolved = comment.status === 'Resolved';
  const run = (action: () => Promise<void>) => async () => {
    setBusy(true);
    try {
      await action();
    } finally {
      setBusy(false);
    }
  };
  const openReply = () => {
    setThreadOpen(true);
    onSelect(comment);
    requestAnimationFrame(() => document.getElementById(`reply-${comment.id}`)?.focus());
  };

  return (
    <li
      hidden={hidden}
      className={[styles.card, active ? styles.cardActive : null, resolved ? styles.cardResolved : null]
        .filter(Boolean)
        .join(' ')}
    >
      <div className={styles.cardHeader}>
        <Avatar name={comment.authorName} size={30} />
        <div className={styles.authorMeta}>
          <span className={styles.authorName}>{comment.authorName}</span>
          <time className={styles.time} dateTime={comment.createdAtUtc}>{formatRelative(comment.createdAtUtc)}</time>
        </div>
        <div className={styles.headerActions}>
          {!resolved && (isAuthor || canModerate) && <button type="button" className={styles.iconButton}
            disabled={busy} aria-label="Закрыть обсуждение" title="Закрыть обсуждение"
            onClick={() => void run(() => onSetResolved(comment, true))()}>
            <CheckIcon size={18} stroke="currentColor" />
          </button>}
          {((resolved && (isAuthor || canModerate)) || (isAuthor && !comment.isDeleted) || expanded) && <CommentMenu>
            {resolved && (isAuthor || canModerate) && <button type="button" disabled={busy}
              onClick={() => void run(() => onSetResolved(comment, false))()}>Открыть обсуждение</button>}
            {expanded && <button type="button" onClick={() => setThreadOpen(false)}>Свернуть обсуждение</button>}
            {isAuthor && !comment.isDeleted && <button type="button" disabled={busy}
              onClick={() => void run(() => onDelete(comment))()}>
              <TrashIcon size={15} stroke="currentColor" />Скрыть своё сообщение
            </button>}
          </CommentMenu>}
        </div>
      </div>
      <button
        type="button"
        className={styles.cardBody}
        aria-pressed={active}
        onClick={() => { setThreadOpen(true); onSelect(comment); }}
        title={anchor ? 'Показать фрагмент в тексте' : 'Фрагмент изменился — точное место не найдено'}
      >
        <span className={anchor ? styles.cardQuote : `${styles.cardQuote} ${styles.cardQuoteStale}`}>
          {quote(comment.selectedTextSnapshot)}
        </span>
        <span className={styles.text}>{comment.isDeleted ? 'Сообщение скрыто автором' : comment.text}</span>
        {(resolved || !anchor) && (
          <span className={styles.status}>
            {resolved ? 'Обсуждение закрыто' : 'Фрагмент изменён'}
          </span>
        )}
      </button>
      {!expanded && !resolved && <div className={styles.replyPrompt}>
        <button type="button" className={styles.replyTrigger} disabled={busy}
          aria-expanded={expanded} aria-controls={`comment-thread-${comment.id}`}
          onClick={openReply}>Ответить…</button>
      </div>}
      {(threadOpen !== null || active) && <div hidden={!expanded}>
        <ReplyThread documentId={documentId} comment={comment} onReplied={onReplied} expanded={expanded} />
      </div>}
    </li>
  );
}

function CommentMenu({ children }: { children: ReactNode }) {
  const menu = useRef<HTMLDetailsElement>(null);
  const [open, setOpen] = useState(false);
  useEffect(() => {
    if (!open) return;
    const dismiss = (event: PointerEvent) => {
      if (!menu.current?.contains(event.target as Node)) menu.current?.removeAttribute('open');
    };
    document.addEventListener('pointerdown', dismiss);
    return () => document.removeEventListener('pointerdown', dismiss);
  }, [open]);
  return <details ref={menu} className={styles.menu} onToggle={event => setOpen(event.currentTarget.open)}
    onBlur={event => { if (!event.currentTarget.contains(event.relatedTarget)) event.currentTarget.open = false; }}
    onKeyDown={event => {
      if (event.key === 'Escape') { event.preventDefault(); event.currentTarget.open = false; event.currentTarget.querySelector('summary')?.focus(); }
    }}>
    <summary className={styles.iconButton} aria-label="Действия с обсуждением" title="Действия с обсуждением">⋮</summary>
    <div className={styles.menuItems} onClick={event => {
      if ((event.target as Element).closest('button') && menu.current) menu.current.open = false;
    }}>{children}</div>
  </details>;
}

function ReplyThread({ documentId, comment, onReplied, expanded }: {
  documentId: string; comment: DocumentComment; onReplied: () => void; expanded: boolean;
}) {
  const [page, setPage] = useState(1);
  const query = useApiQuery(signal => commentsApi.replies(documentId, comment.id, page, signal), [documentId, comment.id, page],
    { sync: ['DocumentComment', 'Group'] });
  const unavailable = query.error instanceof ApiError && [401, 403, 404].includes(query.error.status);
  useEffect(() => {
    if (!expanded || query.isLoading || unavailable) return;
    return subscribeThreadRefresh(query.reload);
  }, [expanded, query.isLoading, unavailable, query.reload]);
  const [text, setText] = useState('');
  const [sending, setSending] = useState(false);
  const [composing, setComposing] = useState(false);
  const [error, setError] = useState<string>();
  const [sent, setSent] = useState<CommentReply>();
  const request = useRef<{ text: string; id: string } | undefined>(undefined);
  const field = useRef<HTMLTextAreaElement>(null);
  useEffect(() => { if (query.data?.canReply) field.current?.focus({ preventScroll: true }); }, [query.data?.canReply]);
  const submit = async (event: FormEvent) => {
    event.preventDefault();
    const normalized = text.trim();
    if (!normalized || sending || !query.data?.canReply) return;
    setSending(true); setError(undefined);
    if (request.current?.text !== normalized) request.current = { text: normalized, id: crypto.randomUUID() };
    try {
      const response = await commentsApi.reply(documentId, comment.id, normalized, request.current!.id);
      setSent(response); setText(''); request.current = undefined;
      query.reload(); onReplied();
    } catch (reason) { setError(errorMessage(reason)); }
    finally { setSending(false); }
  };
  return <section id={`comment-thread-${comment.id}`} className={styles.thread} aria-label="Обсуждение комментария">
    {query.isLoading && !query.data && <p role="status" className={styles.hint}>Загружаем ответы…</p>}
    {Boolean(query.error) && <p className={styles.error} role="alert">{errorMessage(query.error)} <AppButton size="sm" onClick={query.reload}>Повторить</AppButton></p>}
    <ol className={styles.list}>{query.data?.items.map(reply => <li className={styles.reply} key={reply.id}>
      <span className={styles.author}><Avatar name={reply.authorName} size={26} /><span className={styles.authorMeta}><strong className={styles.authorName}>{reply.authorName}</strong><time className={styles.time} dateTime={reply.createdAtUtc}>{formatRelative(reply.createdAtUtc)}</time></span></span>
      <p className={styles.text}>{reply.isDeleted ? 'Сообщение скрыто' : reply.text}</p>
    </li>)}</ol>
    {sent && !query.data?.items.some(reply => reply.id === sent.id) && <p role="status" className={styles.text}>{sent.isDeleted ? 'Ответ был опубликован и скрыт' : `Ответ опубликован: ${sent.text}`}</p>}
    {(page > 1 || query.data?.hasMore) && <div className={styles.cardActions}>
      {page > 1 && <AppButton size="sm" disabled={query.isLoading} onClick={() => setPage(value => value - 1)}>Предыдущие ответы</AppButton>}
      {query.data?.hasMore && <AppButton size="sm" disabled={query.isLoading} onClick={() => setPage(value => value + 1)}>Следующие ответы</AppButton>}
    </div>}
    {query.data?.canReply && <form className={styles.replyForm} onSubmit={event => void submit(event)}>
      <textarea id={`reply-${comment.id}`} ref={field} className={styles.textarea} rows={2} maxLength={COMMENT_TEXT_MAX_LENGTH}
        aria-label="Ответ на комментарий" onFocus={() => setComposing(true)}
        placeholder="Ответить…" value={text} disabled={sending} onChange={event => setText(event.target.value)}
        onKeyDown={event => { if (event.key === 'Enter' && (event.ctrlKey || event.metaKey)) void submit(event); }} />
      {comment.status === 'Resolved' && <p className={styles.hint}>Новый ответ снова откроет обсуждение.</p>}
      {error && <p role="alert" className={styles.error}>{error}</p>}
      {(composing || text.trim()) && <div className={styles.draftActions}>
        <AppButton size="sm" variant="ghost" disabled={sending} onClick={() => { setText(''); setComposing(false); field.current?.blur(); }}>Отмена</AppButton>
        <AppButton size="sm" variant="primary" type="submit" loading={sending} disabled={!text.trim()}>Отправить ответ</AppButton>
      </div>}
    </form>}
    {query.data && !query.data.canReply && <p className={styles.hint}>Вам доступен только просмотр обсуждения.</p>}
  </section>;
}
