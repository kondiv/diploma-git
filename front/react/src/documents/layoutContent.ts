// Передаёт серверу только необходимые для геометрии данные, исключая двоичное содержимое изображений.
import type { DocumentBlock } from '../demo/types';
import { toServerContent } from './contentMapping';

export function toLayoutContent(blocks: DocumentBlock[]) {
  const content = toServerContent(blocks);
  return {
    ...content,
    blocks: content.blocks.map((block) =>
      block.image ? { ...block, image: { ...block.image, dataBase64: '' } } : block,
    ),
  };
}
