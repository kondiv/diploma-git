import { useState } from 'react';
import { Avatar } from '../../components/app/Avatar';
import { Badge } from '../../components/app/Badge';
import { CommentIcon, SendIcon } from '../../components/icons';
import type { DocumentBlock, DocumentComment } from '../../demo/types';
import { formatRelative } from '../../utils/format';
import styles from './CommentsPanel.module.css';

interface CommentsPanelProps {
  comments: DocumentComment[];
  blocks: DocumentBlock[];
  selectedId: string | null;
  onSelect: (comment: DocumentComment) => void;
  onReply: (commentId: string, text: string) => void;
}

/**
 * Обсуждения локального черновика. По принятой матрице комментируют пользователи с правом `Comment`
 * и выше; закрыть и открыть обсуждение могут автор комментария, Reviewer, Manager, текущий администратор
 * группы и владелец личного документа. Серверные обсуждения — GROUP-7 #61.
 */
export function CommentsPanel({ comments, blocks, selectedId, onSelect, onReply }: CommentsPanelProps) {
  const open = comments.filter((comment) => !comment.resolved);
  const sorted = [...open, ...comments.filter((comment) => comment.resolved)];

  return (
    <section className={styles.panel} aria-label="Комментарии">
      <header className={styles.header}>
        <span className={styles.title}>Комментарии</span>
        <Badge tone={open.length ? 'violet' : 'neutral'}>{open.length} открыто</Badge>
      </header>

      {sorted.length === 0 ? (
        <div className={styles.empty}>
          <CommentIcon size={22} />
          <p>Комментариев нет. Комментировать может любой участник с правом комментирования документа.</p>
        </div>
      ) : (
        <ul className={styles.list}>
          {sorted.map((comment) => (
            <CommentCard
              key={comment.id}
              comment={comment}
              quote={blocks.find((block) => block.id === comment.blockId)?.text}
              selected={comment.id === selectedId}
              onSelect={() => onSelect(comment)}
              onReply={(text) => onReply(comment.id, text)}
            />
          ))}
        </ul>
      )}
    </section>
  );
}

interface CommentCardProps {
  comment: DocumentComment;
  quote: string | undefined;
  selected: boolean;
  onSelect: () => void;
  onReply: (text: string) => void;
}

function CommentCard({ comment, quote, selected, onSelect, onReply }: CommentCardProps) {
  const [reply, setReply] = useState('');

  const send = () => {
    const text = reply.trim();
    if (!text) return;
    onReply(text);
    setReply('');
  };

  return (
    <li className={selected ? styles.cardSelected : comment.resolved ? styles.cardResolved : styles.card}>
      <button type="button" className={styles.cardMain} onClick={onSelect}>
        <span className={styles.cardHeader}>
          <Avatar name={comment.authorName} size={30} />
          <span className={styles.author}>
            <span className={styles.authorName}>{comment.authorName}</span>
            <span className={styles.time}>{formatRelative(comment.createdAt)}</span>
          </span>
          <Badge tone={comment.resolved ? 'success' : 'danger'}>
            {comment.resolved ? 'Закрыт' : 'Не закрыт'}
          </Badge>
        </span>
        {quote !== undefined && <span className={styles.quote}>«{quote || 'пустой абзац'}»</span>}
        <span className={styles.text}>{comment.text}</span>
      </button>

      {comment.replies.length > 0 && (
        <ul className={styles.replies}>
          {comment.replies.map((item) => (
            <li key={item.id} className={styles.reply}>
              <span className={styles.replyAuthor}>
                {item.authorName} · {formatRelative(item.createdAt)}
              </span>
              <span className={styles.replyText}>{item.text}</span>
            </li>
          ))}
        </ul>
      )}

      {!comment.resolved && (
        <div className={styles.replyForm}>
          <input
            className={styles.replyInput}
            value={reply}
            onChange={(event) => setReply(event.target.value)}
            onKeyDown={(event) => {
              if (event.key === 'Enter') {
                event.preventDefault();
                send();
              }
            }}
            placeholder="Ответить…"
            aria-label="Ответ на комментарий"
          />
          <button
            type="button"
            className={styles.sendButton}
            onClick={send}
            disabled={!reply.trim()}
            aria-label="Отправить"
          >
            <SendIcon size={16} stroke="currentColor" />
          </button>
        </div>
      )}
    </li>
  );
}
