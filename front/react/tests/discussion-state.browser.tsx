import { useState } from 'react';
import { createRoot } from 'react-dom/client';
import { flushSync } from 'react-dom';
import { DocumentComments } from '../src/pages/editor/DocumentComments';
import { commentsApi, type DocumentComment } from '../src/api/documents';

const comment: DocumentComment = {
  id: 'comment', documentId: 'document', authorUserId: 'author', authorName: 'Author',
  commitSha: 'a'.repeat(64), blockId: 'block', rangeStart: 0, rangeEnd: 4,
  selectedTextHash: 'b'.repeat(64), selectedTextSnapshot: 'text', text: 'Comment', status: 'Open',
  isAnchorStale: false, resolvedByUserId: null, resolvedAtUtc: null, isDeleted: false,
  deletedAtUtc: null, createdAtUtc: '2026-11-12T12:00:00Z', updatedAtUtc: '2026-11-12T12:00:00Z',
};

const requests: string[] = [];
commentsApi.replies = async () => ({ items: [], hasMore: false, canReply: true });
commentsApi.reply = async (_documentId, _commentId, _text, requestId) => {
  requests.push(requestId);
  // A failed response leaves the draft and request identity available for retry.
  throw new Error('Response lost');
};

let updateStatus: (status: DocumentComment['status']) => void;
let selectComment: (id: string | null) => void;
function Harness() {
  const [status, setStatus] = useState(comment.status);
  const [activeId, setActiveId] = useState<string | null>(comment.id);
  updateStatus = setStatus;
  selectComment = setActiveId;
  return <DocumentComments documentId="document" comments={[{ ...comment, status }]}
    error={undefined} anchors={new Map()} activeId={activeId} draft={null}
    currentUserId="author" canModerate={false} onClose={() => {}} onRetry={() => {}}
    onSelect={selected => setActiveId(selected.id)} onClearSelection={() => setActiveId(null)}
    onCancelDraft={() => {}} onReplied={() => {}}
    onSubmitDraft={async () => {}} onSetResolved={async () => {}} onDelete={async () => {}} />;
}

function check(condition: unknown, message: string): asserts condition {
  if (!condition) throw new Error(message);
}

async function settle() {
  await new Promise(resolve => setTimeout(resolve, 0));
  await new Promise(resolve => setTimeout(resolve, 0));
}

async function run() {
  const host = document.createElement('div');
  document.body.append(host);
  const root = createRoot(host);
  try {
    flushSync(() => root.render(<Harness />));
    await settle();
    const field = host.querySelector<HTMLTextAreaElement>('textarea');
    check(field, 'Reply form did not load');
    const setValue = Object.getOwnPropertyDescriptor(HTMLTextAreaElement.prototype, 'value')!.set!;
    setValue.call(field, 'Unsaved reply');
    field.dispatchEvent(new Event('input', { bubbles: true }));
    await settle();
    const submit = () => field.closest('form')!.dispatchEvent(new Event('submit', { bubbles: true, cancelable: true }));
    submit();
    await settle();
    check(requests.length === 1, 'Initial reply was not submitted');

    flushSync(() => updateStatus('Resolved'));
    await settle();
    check(host.querySelector('textarea') === field, 'Closing a discussion remounted its reply form');
    check(field.value === 'Unsaved reply', 'Closing a discussion discarded its draft');

    const card = field.closest('li')!;
    const toggleResolved = () => {
      const button = [...host.querySelectorAll('button')].find(button =>
        button.textContent === 'Скрыть решённые' || button.textContent === 'Решённые (1)');
      check(button, 'Resolved toggle is missing');
      flushSync(() => button.click());
      return button;
    };
    check(toggleResolved().getAttribute('aria-expanded') === 'false' && card.hidden,
      'Hide resolved did not hide the selected discussion');
    check(host.querySelector('textarea') === field && field.value === 'Unsaved reply',
      'Hiding resolved discarded the reply form or draft');
    check(toggleResolved().getAttribute('aria-expanded') === 'true' && !card.hidden,
      'Show resolved did not reveal the discussion');
    toggleResolved();
    check(card.hidden, 'Hide resolved failed without an active discussion');
    flushSync(() => selectComment(comment.id));
    check(!card.hidden, 'Selecting a resolved discussion did not reveal it again');

    flushSync(() => updateStatus('Open'));
    await settle();
    check(host.querySelector('textarea') === field, 'Reopening a discussion remounted its reply form');
    check(field.value === 'Unsaved reply', 'Reopening a discussion discarded its draft');
    submit();
    await settle();
    check(requests.length === 2 && requests[0] === requests[1], 'Status refresh changed the retry requestId');
    document.body.dataset.result = 'passed';
  } finally {
    root.unmount();
    host.remove();
  }
}

void run().catch(error => {
  document.body.dataset.result = 'failed';
  document.body.textContent = String(error);
});
