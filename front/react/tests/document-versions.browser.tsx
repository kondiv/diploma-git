import { flushSync } from 'react-dom';
import { createRoot } from 'react-dom/client';
import { ApiError } from '../src/api/client';
import { versionsApi, type DocumentVersion } from '../src/api/documents';
import { ToastContext } from '../src/components/app/toastContext';
import { DocumentVersions } from '../src/pages/editor/DocumentVersions';

function check(value: unknown, detail: string): asserts value {
  if (!value) throw new Error(detail);
}

const draft = 'f'.repeat(64);
const first: DocumentVersion = {
  id: 'a'.repeat(40), number: 1, createdAtUtc: '2026-01-01T10:00:00Z', authorName: 'Автор',
  sha256: '0'.repeat(64), sizeBytes: 512, isCurrent: false, message: 'Введение',
};
const second = { ...first, id: 'b'.repeat(40), number: 2, sha256: draft, isCurrent: true, message: 'Цель' };
const pause = () => new Promise(resolve => setTimeout(resolve, 30));

async function run() {
  const host = document.createElement('div');
  document.body.append(host);
  const root = createRoot(host);
  let rows = [first];
  let canCreate = true;
  let submissions = 0;
  let downloaded = '';
  versionsApi.list = async () => ({ versions: rows, canCreate, currentSha256: draft });
  versionsApi.create = async (_, params) => {
    submissions++;
    check(params.expectedHead === first.id && params.expectedSha256 === draft, 'Invalid concurrency keys');
    check(params.message === second.message, 'Message not trimmed');
    rows = [second, first];
    throw new ApiError(409, 'Another writer saved first');
  };
  versionsApi.preview = async (_, id) => {
    check(id === first.id, 'Opened a different revision');
    return { blocks: [{ type: 'Paragraph', text: 'Текст первой версии' }] };
  };
  versionsApi.download = async (_, row) => { downloaded = row.id; };
  async function render(key: string, pending = false, sha = draft) {
    flushSync(() => root.render(
      <ToastContext.Provider value={{ show: () => {} }}>
        <DocumentVersions key={key} documentTitle="Работа" documentId="file" draftSha256={sha}
          draftPending={pending} readOnly={false} onClose={() => {}} />
      </ToastContext.Provider>,
    ));
    await pause();
  }
  try {
    await render('saving', true);
    check(!host.querySelector('form'), 'Creation available while editor is saving');
    await render('stale', false, first.sha256);
    check(!host.querySelector('form'), 'Creation available for a stale editor');

    await render('write');
    const field = host.querySelector('input');
    const submit = host.querySelector<HTMLButtonElement>('button[type="submit"]');
    check(field && submit?.disabled, 'Blank message can be submitted');
    Object.getOwnPropertyDescriptor(HTMLInputElement.prototype, 'value')!.set!.call(field, '  Цель  ');
    field.dispatchEvent(new Event('input', { bubbles: true }));
    await pause();
    submit.click();
    await pause();
    check(submissions === 1 && host.querySelectorAll('li').length === 2, 'Conflict not resolved with one refresh');
    check(!host.querySelector('form'), 'Duplicate snapshot offered');

    canCreate = false;
    rows = [first];
    await render('view');
    check(!host.querySelector('form'), 'Viewer can create versions');
    host.querySelector<HTMLButtonElement>('[aria-label="Открыть версию 1"]')!.click();
    await pause();
    check(host.querySelector('article')?.textContent === 'Текст первой версии', 'Previous version not displayed');
    host.querySelector<HTMLButtonElement>('[aria-label="Скачать DOCX версии 1"]')!.click();
    await pause();
    check(downloaded === first.id && submissions === 1, 'Preview or download modified the draft');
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
