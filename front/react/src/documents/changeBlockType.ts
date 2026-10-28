// Меняет семантический тип блока, удаляя оформление и номер прежнего типа, сохраняя текст и ручные правки.
import type { BlockType, DocumentBlock } from '../demo/types';
import { SERVER_BLOCK_TYPE_BY_EDITOR_TYPE } from './blockTypes';

export function changeBlockType(block: DocumentBlock, type: BlockType): DocumentBlock {
  const serverType = SERVER_BLOCK_TYPE_BY_EDITOR_TYPE[type];
  if (block.type === type && (!block.source || block.source.type === serverType)) {
    return block;
  }

  return {
    ...block,
    type,
    source: block.source
      ? {
          ...block.source,
          type: serverType,
          formatting: null,
          formattingSourceId: null,
          displayNumber: null,
          listId: null,
          listLevel: null,
          listStartAt: null,
        }
      : undefined,
  };
}
