import { useEffect, useRef, useState, type FormEvent } from 'react';
import { COMMENT_TEXT_MAX_LENGTH, type DocumentComment } from '../../api/documents';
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
  onSubmitDraft: (text: string) => Promise<void>;
  onCancelDraft: () => void;
  onSetResolved: (comment: DocumentComment, resolved: boolean) => Promise<void>;
  onDelete: (comment: DocumentComment) => Promise<void>;
}

const quote = (text: string) => (text.length > 140 ? `${text.slice(0, 140)}…` : text);

/** Правая панель комментариев: новый комментарий к выделенному фрагменту и список обсуждений. */
export function DocumentComments({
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
  onSubmitDraft,
  onCancelDraft,
  onSetResolved,
  onDelete,
}: DocumentCommentsProps) {
  const [showResolved, setShowResolved] = useState(false);
  const visible = (comments ?? []).filter((comment) => !comment.isDeleted);
  const open = visible.filter((comment) => comment.status === 'Open');
  const resolved = visible.filter((comment) => comment.status === 'Resolved');
  // Порядок открытых — по положению в тексте не известен без блоков, поэтому по времени создания.
  const byDate = (a: DocumentComment, b: DocumentComment) => a.createdAtUtc.localeCompare(b.createdAtUtc);

  // Выбранный решённый комментарий всегда виден, даже если группа свёрнута.
  const expanded = showResolved || resolved.some((comment) => comment.id === activeId);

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
      ) : (
        <p className={styles.hint}>
          Выделите фрагмент текста и нажмите «Комментировать» — до 300 символов в одном абзаце.
        </p>
      )}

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
        </div>
      ) : (
        <>
          <ul className={styles.list}>
            {[...open].sort(byDate).map((comment) => (
              <CommentCard
                key={comment.id}
                comment={comment}
                anchor={anchors.get(comment.id) ?? null}
                active={comment.id === activeId}
                currentUserId={currentUserId}
                canModerate={canModerate}
                onSelect={onSelect}
                onSetResolved={onSetResolved}
                onDelete={onDelete}
              />
            ))}
          </ul>
          {resolved.length > 0 && (
            <>
              <button
                type="button"
                className={styles.resolvedToggle}
                aria-expanded={expanded}
                onClick={() => setShowResolved(!expanded)}
              >
                {expanded ? 'Скрыть решённые' : `Решённые (${resolved.length})`}
              </button>
              {expanded && (
                <ul className={styles.list}>
                  {[...resolved].sort(byDate).map((comment) => (
                    <CommentCard
                      key={comment.id}
                      comment={comment}
                      anchor={anchors.get(comment.id) ?? null}
                      active={comment.id === activeId}
                      currentUserId={currentUserId}
                      canModerate={canModerate}
                      onSelect={onSelect}
                      onSetResolved={onSetResolved}
                      onDelete={onDelete}
                    />
                  ))}
                </ul>
              )}
            </>
          )}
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
          if (event.key === 'Escape') onCancel();
        }}
      />
      <div className={styles.draftActions}>
        <AppButton size="sm" variant="ghost" onClick={onCancel} disabled={sending}>
          Отмена
        </AppButton>
        <AppButton size="sm" variant="primary" type="submit" loading={sending} disabled={!text.trim()}>
          Комментировать
        </AppButton>
      </div>
    </form>
  );
}

function CommentCard({
  comment,
  anchor,
  active,
  currentUserId,
  canModerate,
  onSelect,
  onSetResolved,
  onDelete,
}: {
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

  return (
    <li
      className={[styles.card, active ? styles.cardActive : null, resolved ? styles.cardResolved : null]
        .filter(Boolean)
        .join(' ')}
    >
      <button
        type="button"
        className={styles.cardBody}
        aria-pressed={active}
        onClick={() => onSelect(comment)}
        title={anchor ? 'Показать фрагмент в тексте' : 'Фрагмент изменился — точное место не найдено'}
      >
        <span className={styles.author}>
          <Avatar name={comment.authorName} size={26} />
          <span className={styles.authorName}>{comment.authorName}</span>
          <span className={styles.time}>{formatRelative(comment.createdAtUtc)}</span>
        </span>
        <span className={anchor ? styles.cardQuote : `${styles.cardQuote} ${styles.cardQuoteStale}`}>
          {quote(comment.selectedTextSnapshot)}
        </span>
        <span className={styles.text}>{comment.text}</span>
        {(resolved || !anchor) && (
          <span className={styles.badges}>
            {resolved && <Badge tone="success">Решён</Badge>}
            {!anchor && <Badge tone="warning">Фрагмент изменён</Badge>}
          </span>
        )}
      </button>
      {(isAuthor || canModerate) && (
        <div className={styles.cardActions}>
          <AppButton
            size="sm"
            variant="ghost"
            disabled={busy}
            icon={resolved ? undefined : <CheckIcon size={14} stroke="currentColor" />}
            onClick={() => void run(() => onSetResolved(comment, !resolved))()}
          >
            {resolved ? 'Открыть снова' : 'Готово'}
          </AppButton>
          {isAuthor && (
            <AppButton
              size="sm"
              variant="ghost"
              disabled={busy}
              aria-label="Удалить комментарий"
              title="Удалить комментарий"
              icon={<TrashIcon size={14} stroke="currentColor" />}
              onClick={() => void run(() => onDelete(comment))()}
            >
              Удалить
            </AppButton>
          )}
        </div>
      )}
    </li>
  );
}
