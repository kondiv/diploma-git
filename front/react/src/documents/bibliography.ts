import type { DocumentBlock } from '../demo/types';
import { sliceBlockSource, toServerContent } from './serverModel';

export const sourceBookmark = (block: DocumentBlock) => block.source?.bookmark ?? `source_${block.id.replaceAll('-', '')}`;

export function bibliographySources(blocks: DocumentBlock[]) {
  return blocks.filter(block => block.type === 'bibliography-item').map((block, index) => ({
    id: block.id, bookmark: sourceBookmark(block), number: index + 1, text: block.text,
  }));
}

/** Stable bookmarks identify sources; displayed numbers follow bibliography order. */
export function synchronizeBibliography(blocks: DocumentBlock[]): DocumentBlock[] {
  const sources = bibliographySources(blocks);
  const numbers = new Map(sources.map(source => [`#${source.bookmark}`, source.number]));
  return blocks.map(block => {
    let source = block.source;
    if (block.type === 'bibliography-item') {
      source = { ...toServerContent([block]).blocks[0], bookmark: sourceBookmark(block),
        listId: 'bibliography', listLevel: 1, listStartAt: sources[0]?.id === block.id ? 1 : null };
    }
    if (source?.runs) {
      const runs = source.runs.flatMap(run => {
        const number = run.link && numbers.get(run.link);
        const citation = /^\[\d+\]/.exec(run.text);
        if (number && citation) return [{ ...run, text: `[${number}]` },
          ...(run.text.length > citation[0].length ? [{ ...run, text: run.text.slice(citation[0].length), link: null }] : [])];
        if (run.link?.startsWith('#source_') && !number) return [{ ...run, link: null }];
        return [run];
      });
      const text = runs.map(run => run.text).join('');
      // Do not overwrite a user's text edit with the previous snapshot's runs.
      if (source.text === block.text) return { ...block, text, source: { ...source, text, runs } };
    }
    return source === block.source ? block : { ...block, source };
  });
}

export function addBibliographySource(blocks: DocumentBlock[], text: string): { blocks: DocumentBlock[]; sourceId: string } {
  const next = [...blocks];
  const source: DocumentBlock = { id: crypto.randomUUID(), type: 'bibliography-item', text: text.trim() };
  const title = next.findIndex(block => /^(список использованных источников|список источников|список литературы)$/i.test(block.text.trim())
    && (block.type === 'structural-heading' || block.type.startsWith('heading-')));
  if (title < 0) {
    next.push({ id: crypto.randomUUID(), type: 'structural-heading', text: 'СПИСОК ИСПОЛЬЗОВАННЫХ ИСТОЧНИКОВ' }, source);
  } else {
    let end = title + 1;
    while (end < next.length && next[end].type !== 'structural-heading' && !next[end].type.startsWith('heading-')) end++;
    // Reuse the template's empty paragraph instead of leaving a blank line above the list.
    if (next[title + 1]?.type === 'body' && !next[title + 1].text.trim()) next.splice(title + 1, 1);
    end = Math.min(end, next.length);
    const lastSource = next.findLastIndex((block, index) => index > title && index < end && block.type === 'bibliography-item');
    next.splice(lastSource >= 0 ? lastSource + 1 : title + 1, 0, source);
  }
  return { blocks: synchronizeBibliography(next), sourceId: source.id };
}

/** Replace the typed opening bracket only, retaining text and inline formatting on both sides. */
export function insertSourceCitation(blocks: DocumentBlock[], blockId: string, bracketOffset: number, sourceId: string) {
  const normalized = synchronizeBibliography(blocks);
  const target = bibliographySources(normalized).find(source => source.id === sourceId);
  if (!target) return normalized;
  return normalized.map(block => {
    if (block.id !== blockId || block.text[bracketOffset] !== '[') return block;
    const before = sliceBlockSource(block, 0, bracketOffset);
    const after = sliceBlockSource(block, bracketOffset + 1, block.text.length);
    const prefix = before.runs ?? (before.text ? [{ text: before.text, link: null }] : []);
    const suffix = after.runs ?? (after.text ? [{ text: after.text, link: null }] : []);
    const citation = `[${target.number}]`;
    const runs = [...prefix, { text: citation, link: `#${target.bookmark}`, bold: prefix.at(-1)?.bold ?? null }, ...suffix];
    const text = runs.map(run => run.text).join('');
    return { ...block, text, source: { ...toServerContent([block]).blocks[0], text, runs } };
  });
}
