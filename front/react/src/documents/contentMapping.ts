import type { DocumentContent } from '../api/documents';
import type { DocumentBlock } from '../demo/types';
import { EDITOR_BLOCK_TYPE_BY_SERVER_TYPE } from './blockTypes';

export function toEditorBlocks(content: DocumentContent): DocumentBlock[] {
  return content.blocks.map(block => {
    if (!block.blockId) throw new Error('Сервер не вернул идентификатор блока.');
    return { id: block.blockId, type: EDITOR_BLOCK_TYPE_BY_SERVER_TYPE[block.type], text: block.text, source: block };
  });
}
