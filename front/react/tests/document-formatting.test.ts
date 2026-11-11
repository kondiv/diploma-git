import { test } from 'node:test';
import assert from 'node:assert/strict';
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
