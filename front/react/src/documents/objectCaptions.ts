import type { DocumentBlock } from '../demo/types';
import type { SemanticBlockStyle } from '../api/models/documents';

export function objectCaptionSeparator(separator?: string) {
  return !separator || ['—', '–', '−', '-', '•'].includes(separator.trim()) ? ' - ' : separator;
}

export function objectCaptionNumber(blocks: DocumentBlock[], id: string, counter?: NonNullable<SemanticBlockStyle['caption']>['numbering']) {
  const index = blocks.findIndex((block) => block.id === id);
  let boundary = -1;
  let prefix = '';
  if (counter?.scope === 'WithinSection') {
    const headings = blocks.slice(0, index + 1).map((block, position) => ({ block, position })).filter((item) => item.block.type === 'heading-1');
    if (headings.length) { boundary = headings.at(-1)!.position; prefix = headings.length + (counter.separator ?? '.'); }
  } else if (counter?.scope === 'WithinAppendix') {
    boundary = blocks.slice(0, index + 1).findLastIndex((block) => block.type === 'appendix-label');
    if (boundary >= 0) prefix = blocks[boundary].text.trim().split(' ').at(-1) + (counter.separator ?? '.');
  }
  // Preview the current object's prospective number even before its caption is entered.
  const number = 1 + blocks.slice(boundary + 1, index).filter((block) => block.type === blocks[index]?.type
    && (block.source?.caption?.trim() || block.source?.captionPrefix?.trim())).length;
  return prefix + (number + (counter?.startAt ?? 1) - 1);
}
