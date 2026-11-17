import type { DocumentPageSetup, DocumentStyle } from '../../api/documents';
import type { DocumentBlock } from '../../demo/types';

export const LIST_TYPES = new Set<DocumentBlock['type']>([
  'numbered-list', 'unordered-list', 'lettered-list', 'bibliography-item',
]);

/** Mirror server eligibility so unavailable list operations are explained before sending. */
export function listControls(blocks: DocumentBlock[], activeId: string | null) {
  const index = blocks.findIndex(block => block.id === activeId);
  const block = blocks[index];
  const level = block?.source?.listLevel ?? 1;
  const previous = blocks[index - 1];
  const isList = Boolean(block && LIST_TYPES.has(block.type));
  return {
    canOutdent: isList && level > 1,
    canIndent: isList && level < 9 && Boolean(previous && LIST_TYPES.has(previous.type)
      && (previous.source?.listLevel ?? 1) >= level),
  };
}

/** A section continues until another block starts a section. */
export function currentPageSetup(blocks: DocumentBlock[], activeId: string | null, style: DocumentStyle | null): DocumentPageSetup {
  const index = blocks.findIndex(block => block.id === activeId);
  for (let position = index; position >= 0; position--) {
    const setup = blocks[position].source?.pageSetup;
    if (setup) return setup;
  }
  const page = style?.definition.layout.page;
  return { size: page?.size ?? 'A4', orientation: page?.orientation ?? 'Portrait' };
}
