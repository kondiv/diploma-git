import { test } from 'node:test';
import { currentPageSetup, listControls } from '../src/pages/editor/documentToolbarState';
import type { DocumentBlock as ToolbarBlock } from '../src/demo/types';
import assert from 'node:assert/strict';
import { createElement } from 'react';
import { renderToStaticMarkup } from 'react-dom/server';
import { DocumentComments } from '../src/pages/editor/DocumentComments';
import type { DocumentComment } from '../src/api/documents';
import { subscribeThreadRefresh } from '../src/pages/editor/threadRefresh';
import { receiveStateChange, restoreStateAfterConnect, subscribeStateChanges } from '../src/api/stateSync';

test('discussion status invalidations reach subscribers once and recover on reconnect', () => {
  const received: string[] = [];
  const unsubscribe = subscribeStateChanges(kind => received.push(kind));
  try {
    const event = { id: 'discussion-status-test', kind: 'DocumentComment' as const, changedAtUtc: '2026-11-12T12:00:00Z' };
    receiveStateChange(event);
    receiveStateChange(event);
    restoreStateAfterConnect();
    assert.deepEqual(received, ['DocumentComment', 'Reconnect']);
  } finally { unsubscribe(); }
});

test('thread refresh waits four seconds, pauses when hidden and cleans up on collapse', context => {
  context.mock.timers.enable({ apis: ['setTimeout'] });
  const previous = Object.getOwnPropertyDescriptor(globalThis, 'document');
  const visibility = Object.assign(new EventTarget(), { hidden: false });
  Object.defineProperty(globalThis, 'document', { value: visibility, configurable: true });
  context.after(() => {
    if (previous) Object.defineProperty(globalThis, 'document', previous);
    else Reflect.deleteProperty(globalThis, 'document');
  });
  let refreshes = 0;
  const first = subscribeThreadRefresh(() => refreshes++);
  context.mock.timers.tick(3999);
  assert.equal(refreshes, 0);
  context.mock.timers.tick(1);
  assert.equal(refreshes, 1);
  context.mock.timers.tick(8000);
  assert.equal(refreshes, 1); // No next request until the caller finishes the previous one.
  first();

  const next = subscribeThreadRefresh(() => refreshes++);
  visibility.hidden = true;
  visibility.dispatchEvent(new Event('visibilitychange'));
  context.mock.timers.tick(8000);
  assert.equal(refreshes, 1);
  visibility.hidden = false;
  visibility.dispatchEvent(new Event('visibilitychange'));
  assert.equal(refreshes, 2);
  next();

  visibility.hidden = true;
  const hidden = subscribeThreadRefresh(() => refreshes++);
  context.mock.timers.tick(8000);
  assert.equal(refreshes, 2);
  hidden();
  visibility.hidden = false;
  visibility.dispatchEvent(new Event('visibilitychange'));
  context.mock.timers.tick(8000);
  assert.equal(refreshes, 2);
});

test('comment UX distinguishes publishing, answering and closing a discussion', () => {
  const comment: DocumentComment = {
    id: 'comment', documentId: 'document', authorUserId: 'author', authorName: 'Автор', commitSha: 'a'.repeat(64),
    blockId: 'block', rangeStart: 0, rangeEnd: 4, selectedTextHash: 'b'.repeat(64), selectedTextSnapshot: 'тест',
    text: 'Замечание', status: 'Open', isAnchorStale: false, resolvedByUserId: null, resolvedAtUtc: null,
    isDeleted: false, deletedAtUtc: null, createdAtUtc: '2026-11-02T12:00:00Z', updatedAtUtc: '2026-11-02T12:00:00Z',
  };
  const props = {
    documentId: 'document', comments: [comment], error: undefined, anchors: new Map(), activeId: null,
    draft: null, currentUserId: 'reader', canModerate: false,
    onClose() { }, onRetry() { }, onSelect() { }, onCancelDraft() { }, onReplied() { },
    async onSubmitDraft() { }, async onSetResolved() { }, async onDelete() { },
  };
  const reader = renderToStaticMarkup(createElement(DocumentComments, props));
  const author = renderToStaticMarkup(createElement(DocumentComments, { ...props, currentUserId: 'author' }));
  const moderator = renderToStaticMarkup(createElement(DocumentComments, { ...props, canModerate: true }));
  const resolvedModerator = renderToStaticMarkup(createElement(DocumentComments, {
    ...props, canModerate: true, activeId: comment.id, comments: [{ ...comment, status: 'Resolved' }],
  }));
  const draft = renderToStaticMarkup(createElement(DocumentComments, {
    ...props, comments: [], draft: { blockId: 'block', start: 0, end: 4, text: 'тест' },
  }));
  assert.match(reader, />Ответить…</);
  assert.doesNotMatch(reader, /aria-label="Закрыть обсуждение"/);
  assert.match(author, /aria-label="Закрыть обсуждение"/);
  assert.match(author, />Скрыть своё сообщение</);
  assert.match(author, /<details[^>]*><summary[^>]*aria-label="Действия с обсуждением"/);
  assert.doesNotMatch(author, /<details[^>]* open/);
  assert.match(moderator, /aria-label="Закрыть обсуждение"/);
  assert.doesNotMatch(moderator, />Скрыть своё сообщение</);
  assert.match(resolvedModerator, />Открыть обсуждение</);
  assert.doesNotMatch(author, />Готово</);
  assert.match(draft, />Отправить</);
});
import { ServerEditQueue } from '../src/documents/serverEditQueue';
import { toEditorBlocks } from '../src/documents/contentMapping';
import { ApiError } from '../src/api/client';
import type { EditorProjection, EditCommand } from '../src/api/documentEditor';

const projection = (revision: string, offset = 0): EditorProjection => ({
  document: { id: 'document', title: 'Тест', commitSha: revision, styleId: null, style: null,
    content: { blocks: [{ blockId: 'block', type: 'Paragraph', text: 'Серверный текст' }] } },
  html: '<div>Серверное представление</div>', focusBlockId: 'block', focusOffset: offset,
  focusRow: null, focusColumn: null, sources: [], citationTarget: null,
});

test('100 rapid keystrokes use bounded requests and the server caret', async () => {
  const calls: { revision: string; command: EditCommand }[] = [];
  let position = 0;
  const queue = new ServerEditQueue('a', async (revision, command) => {
    calls.push({ revision, command });
    position += command.commands?.length ?? 1;
    return projection(String(calls.length), position);
  }, () => {}, () => {}, assert.fail);
  const completions = Array.from({ length: 100 }, () => queue.enqueue({
    action: 'ReplaceText', blockId: 'block', start: 0, end: 0, text: 'А', capturedRevision: 'a',
  }));
  assert.equal(await queue.flush(), true);
  assert.ok((await Promise.all(completions)).every(Boolean));
  assert.deepEqual(calls.map(call => call.revision), ['a', '1', '2']);
  assert.deepEqual(calls.map(call => call.command.commands?.length), [30, 64, 6]);
  assert.equal(calls[0].command.commands![1].continueFromPrevious, true);
  assert.equal(calls[1].command.commands![0].start, 30);
});

test('a validation refusal does not disable subsequent input', async () => {
  let calls = 0;
  const queue = new ServerEditQueue('a', async () => {
    if (++calls === 1) throw new ApiError(400, 'Нет родительского пункта');
    return projection('b');
  }, () => {}, () => {}, () => {});
  assert.equal(await queue.enqueue({ action: 'Indent', blockId: 'block' }), false);
  assert.equal(await queue.enqueue({ action: 'ReplaceText', blockId: 'block', text: 'А' }), true);
});

test('network failure retains dependent commands and retry checks server revision', async () => {
  let fail = true;
  const commands: string[] = [];
  const queue = new ServerEditQueue('a', async (_, command) => {
    if (fail) throw new TypeError('offline');
    commands.push(...(command.commands ?? [command]).map(operation => operation.text!));
    return projection(String(commands.length), commands.length);
  }, () => {}, () => {}, () => {});
  await Promise.all([
    queue.enqueue({ action: 'ReplaceText', text: 'А', capturedRevision: 'a' }),
    queue.enqueue({ action: 'ReplaceText', text: 'Б', capturedRevision: 'a' }),
  ]);
  assert.equal(await queue.flush(), false);
  fail = false;
  assert.equal(await queue.retry(projection('changed')), false);
  assert.deepEqual(commands, []);
  assert.equal(await queue.retry(projection('a')), true);
  assert.deepEqual(commands, ['А', 'Б']);
});

test('view mapping forwards text, identifiers, lists and objects unchanged', () => {
  const content = projection('a').document.content;
  const view = toEditorBlocks(content);
  assert.equal(view[0].id, 'block');
  assert.equal(view[0].text, 'Серверный текст');
  assert.equal(view[0].source, content.blocks[0]);
  assert.throws(() => toEditorBlocks({ blocks: [{ type: 'Paragraph', text: '' }] }));
});

test('selection in another block is forwarded unchanged while earlier input is pending', async () => {
  let sent: EditCommand | null = null;
  const queue = new ServerEditQueue('a', async (_, command) => {
    sent = command;
    return projection('b', 10);
  }, () => {}, () => {}, assert.fail);
  const first = queue.enqueue({ action: 'ReplaceText', blockId: 'first', start: 0, end: 0, text: 'А', capturedRevision: 'a' });
  const second = queue.enqueue({ action: 'ReplaceText', blockId: 'second', start: 5, end: 5, text: 'Б', capturedRevision: 'a' });
  await queue.flush();
  await Promise.all([first, second]);
  assert.equal(sent!.commands![1].blockId, 'second');
  assert.equal(sent!.commands![1].start, 5);
  assert.notEqual(sent!.commands![1].continueFromPrevious, true);
});

test('known images are advertised and retained for rendering across lightweight responses', async () => {
  const outputs: EditorProjection[] = [];
  let known: string[] | undefined;
  const queue = new ServerEditQueue('a', async (_, command) => {
    known = command.knownAssets;
    return projection('b');
  }, result => outputs.push(result), () => {}, assert.fail);
  queue.adopt({ ...projection('a'), assets: { image: { contentType: 'image/png', dataBase64: 'test' } } });
  await queue.enqueue({ action: 'ReplaceText', blockId: 'block', start: 0, end: 0, text: 'А' });
  assert.deepEqual(known, ['image']);
  assert.equal(outputs[1].assets!.image.dataBase64, 'test');
});

test('server markup patches are merged for rendering without changing untouched fragments', async () => {
  const outputs: EditorProjection[] = [];
  let known: string | null | undefined;
  const queue = new ServerEditQueue('a', async (_, command) => {
    known = command.knownViewId;
    return { ...projection('b'), viewId: 'view-b', fragmentOrder: ['page', 'text', 'image'],
      fragments: { text: '<div id="text">Изменено сервером</div>' } };
  }, result => outputs.push(result), () => {}, assert.fail);
  queue.adopt({ ...projection('a'), viewId: 'view-a', fragmentOrder: ['page', 'text', 'image'], fragments: {
    page: '<div>Страница</div>', text: '<div id="text">Текст</div>', image: '<section>Фото</section>',
  } });
  await queue.enqueue({ action: 'ReplaceText', blockId: 'block', text: 'А' });
  assert.equal(known, 'view-a');
  assert.equal(outputs[1].fragments!.image, '<section>Фото</section>');
  assert.equal(outputs[1].fragments!.text, '<div id="text">Изменено сервером</div>');
});

test('local echo preserves actual offsets and explicit save flushes fewer than thirty characters', async () => {
  const calls: EditCommand[] = [];
  const queue = new ServerEditQueue('a', async (_, command) => {
    calls.push(command);
    return projection('b', 2);
  }, () => {}, () => {}, assert.fail);
  queue.enqueue({ action: 'ReplaceText', blockId: 'block', start: 0, end: 0, text: 'А', localEcho: true, capturedRevision: 'a' });
  queue.enqueue({ action: 'ReplaceText', blockId: 'block', start: 1, end: 1, text: 'Б', localEcho: true, capturedRevision: 'a' });
  assert.equal(calls.length, 0);
  await queue.flush();
  assert.equal(calls.length, 1);
  assert.deepEqual(calls[0].commands!.map(command => command.start), [0, 1]);
  assert.ok(calls[0].commands!.every(command => !command.continueFromPrevious));
});

test('thirtieth character triggers a save without waiting for the idle timer', async () => {
  let calls = 0;
  const queue = new ServerEditQueue('a', async () => {
    calls++;
    return projection('b', 30);
  }, () => {}, () => {}, assert.fail);
  for (let offset = 0; offset < 29; offset++) {
    queue.enqueue({ action: 'ReplaceText', blockId: 'block', start: offset, end: offset, text: 'А', localEcho: true });
  }
  assert.equal(calls, 0);
  queue.enqueue({ action: 'ReplaceText', blockId: 'block', start: 29, end: 29, text: 'Б', localEcho: true });
  assert.equal(calls, 1);
  assert.equal(await queue.flush(), true);
});

import { replaceInline, formatInline, inlineText, deletionRange, supportedLink } from '../src/documents/localInlineEditing';

test('local inline replacement preserves neighbouring links and imported run metadata', () => {
  const original = [{ text: 'До ', link: null, sourceRunId: 0 }, { text: 'ссылка', link: 'https://example.org', bold: true, sourceRunId: 1 }];
  const changed = replaceInline(original, 5, 7, 'XX');
  assert.equal(inlineText(changed), 'До ссXXка');
  assert.equal(changed.find(run => run.text === 'XX')!.sourceRunId, 1);
  assert.equal(changed.find(run => run.text === 'XX')!.bold, true);
  assert.equal(inlineText(original), 'До ссылка');
});

test('local formatting changes only selected characters and prevents script links', () => {
  const runs = [{ text: 'До текст после', link: null, sourceRunId: 2 }];
  const bold = formatInline(runs, 3, 8, { bold: true });
  assert.equal(bold[0].bold, undefined);
  assert.equal(bold[1].text, 'текст');
  assert.equal(bold[1].bold, true);
  assert.equal(bold[2].bold, undefined);
  assert.equal(bold[1].sourceRunId, 2);
  assert.equal(supportedLink('javascript:alert(1)'), false);
  assert.equal(supportedLink('https://example.org'), true);
  assert.deepEqual(deletionRange('А👩‍💻Б', 6, 6, true), [1, 6]);
});

test('large inline snapshots still wait for thirty actual edits, not paragraph length', async () => {
  let calls = 0;
  const queue = new ServerEditQueue('a', async () => { calls++; return projection('b'); }, () => {}, () => {}, assert.fail);
  queue.enqueue({ action: 'SetInlineContent', blockId: 'block', text: 'А'.repeat(5000), runs: [], changedCharacters: 1, localEcho: true });
  assert.equal(calls, 0);
  await queue.flush();
  assert.equal(calls, 1);
});

test('consecutive inline snapshots are sent once with the latest paragraph content', async () => {
  const calls: EditCommand[] = [];
  const queue = new ServerEditQueue('a', async (_, command) => { calls.push(command); return projection('b'); }, () => {}, () => {}, assert.fail);
  for (let length = 1; length <= 20; length++) {
    queue.enqueue({ action: 'SetInlineContent', blockId: 'block', text: 'А'.repeat(length),
      runs: [{ text: 'А'.repeat(length), link: null }], localEcho: true, changedCharacters: 1 });
  }
  await queue.flush();
  assert.equal(calls.length, 1);
  assert.equal(calls[0].action, 'SetInlineContent');
  assert.equal(calls[0].text, 'А'.repeat(20));
});

import { previewOffsets } from '../src/pages/editor/localDocumentFlow';

test('growing local paragraph immediately shifts later blocks without moving earlier blocks', () => {
  const boxes = [{ top: 100, height: 32 }, { top: 132, height: 32 }, { top: 200, height: 60 }];
  assert.deepEqual(previewOffsets(boxes, new Map([[0, 161]])), [100, 261, 329]);
  assert.deepEqual(previewOffsets(boxes, new Map([[0, 161], [1, 64]])), [100, 261, 361]);
  assert.deepEqual(previewOffsets(boxes, new Map()), [100, 132, 200]);
});



test('list controls respect server parent requirements and include bibliography', () => {
  const item = (id: string, level: number, type: ToolbarBlock['type'] = 'numbered-list'): ToolbarBlock =>
    ({ id, type, text: '', source: { type: 'NumberedList', text: '', listLevel: level } });
  assert.deepEqual(listControls([item('a', 1)], 'a'), { canIndent: false, canOutdent: false });
  assert.deepEqual(listControls([item('a', 1), item('b', 1)], 'b'), { canIndent: true, canOutdent: false });
  assert.deepEqual(listControls([item('a', 1), item('b', 2)], 'b'), { canIndent: false, canOutdent: true });
  assert.deepEqual(listControls([item('a', 9), item('b', 9)], 'b'), { canIndent: false, canOutdent: true });
  assert.equal(listControls([item('a', 1, 'bibliography-item'), item('b', 1, 'bibliography-item')], 'b').canIndent, true);
  assert.equal(listControls([item('a', 1, 'body'), item('b', 1)], 'b').canIndent, false);
  assert.deepEqual(listControls([], null), { canIndent: false, canOutdent: false });
});

test('page controls inherit the nearest section without using a later section', () => {
  const blocks: ToolbarBlock[] = [
    { id: 'a', type: 'body', text: '', source: { type: 'Paragraph', text: '', pageSetup: { size: 'A3', orientation: 'Landscape' } } },
    { id: 'b', type: 'body', text: '' },
    { id: 'c', type: 'body', text: '', source: { type: 'Paragraph', text: '', pageSetup: { size: 'A4', orientation: 'Portrait' } } },
  ];
  assert.deepEqual(currentPageSetup(blocks, 'b', null), { size: 'A3', orientation: 'Landscape' });
  assert.deepEqual(currentPageSetup(blocks, 'c', null), { size: 'A4', orientation: 'Portrait' });
  assert.deepEqual(currentPageSetup([], null, null), { size: 'A4', orientation: 'Portrait' });
});
