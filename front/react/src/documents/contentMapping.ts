import type { DocumentContent, ServerBlock } from '../api/documents';
import type { DocumentBlock } from '../demo/types';
import { SERVER_BLOCK_TYPE_BY_EDITOR_TYPE, EDITOR_BLOCK_TYPE_BY_SERVER_TYPE } from './blockTypes';
import { UnsupportedBlocksError } from './UnsupportedBlocksError';

const UUID = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i;

/** Идентификатор блока редактора — серверный `blockId`: по нему комментарии находят свой фрагмент. */
export function toEditorBlocks(content: DocumentContent): DocumentBlock[] {
  return content.blocks.map((block) => ({
    id: block.blockId && UUID.test(block.blockId) ? block.blockId : crypto.randomUUID(),
    type: EDITOR_BLOCK_TYPE_BY_SERVER_TYPE[block.type],
    text: block.text,
    source: block,
  }));
}

/** Preserve links around a text edit, including the unchanged part of a linked fragment. */
function editedRuns(source: ServerBlock, text: string): ServerBlock['runs'] {
  if (!source.runs || source.text === text) return source.runs;

  let prefix = 0;
  while (prefix < source.text.length && prefix < text.length && source.text[prefix] === text[prefix]) prefix++;
  let suffix = 0;
  while (suffix < source.text.length - prefix && suffix < text.length - prefix
    && source.text[source.text.length - 1 - suffix] === text[text.length - 1 - suffix]) suffix++;
  const runs: NonNullable<ServerBlock['runs']> = [];
  let offset = 0;
  const inserted = text.slice(prefix, text.length - suffix);
  let added = false;
  for (const run of source.runs) {
    const end = offset + run.text.length;
    const before = run.text.slice(0, Math.max(0, Math.min(run.text.length, prefix - offset)));
    if (before) runs.push({ ...run, text: before });
    if (!added && end >= prefix) {
      if (inserted) runs.push({ ...run, text: inserted });
      added = true;
    }
    const after = run.text.slice(Math.max(0, source.text.length - suffix - offset));
    if (after) runs.push({ ...run, text: after });
    offset = end;
  }
  if (!added && inserted) runs.push({ text: inserted, link: null });
  return runs;
}

export function toServerContent(blocks: DocumentBlock[]): DocumentContent {
  const unsupported = blocks.filter((block) => !SERVER_BLOCK_TYPE_BY_EDITOR_TYPE[block.type]).map((block) => block.type);
  if (unsupported.length) throw new UnsupportedBlocksError(unsupported);
  return { blocks: blocks.map(toServerBlock) };
}

function toServerBlock(block: DocumentBlock): ServerBlock {
  const isList = ['numbered-list', 'unordered-list', 'lettered-list', 'bibliography-item'].includes(block.type);

  return {
    ...block.source,
    type: SERVER_BLOCK_TYPE_BY_EDITOR_TYPE[block.type],
    // Источник копируется при делении абзаца — идентификатор берём у самого блока, иначе сервер увидит дубликат.
    blockId: UUID.test(block.id) ? block.id : null,
    text: block.text,
    runs: block.source ? editedRuns(block.source, block.text) : null,
    listId: isList ? block.source?.listId : null,
    listLevel: isList ? block.source?.listLevel : null,
    listStartAt: isList ? block.source?.listStartAt : null,
  };
}

export function sliceBlockSource(block: DocumentBlock, start: number, end: number): ServerBlock {
  const source = toServerContent([block]).blocks[0];
  let offset = 0;
  const runs = source.runs?.flatMap((run) => {
    const from = Math.max(0, start - offset);
    const to = Math.min(run.text.length, end - offset);
    offset += run.text.length;
    return to > from ? [{ ...run, text: run.text.slice(from, to) }] : [];
  });
  return { ...source, text: block.text.slice(start, end), runs, bookmark: start === 0 ? source.bookmark : null };
}

export function mergeBlockSources(first: DocumentBlock, second: DocumentBlock): ServerBlock {
  const firstSource = toServerContent([first]).blocks[0];
  const secondSource = toServerContent([second]).blocks[0];
  const runs = firstSource.runs || secondSource.runs
    ? [
      ...firstSource.runs ?? [{ text: firstSource.text, link: null }],
      ...secondSource.runs ?? [{ text: secondSource.text, link: null }],
    ]
    : null;

  return { ...firstSource, text: firstSource.text + secondSource.text, runs };
}
