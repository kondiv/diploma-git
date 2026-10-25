import type { BlockType } from '../demo/types';

export class UnsupportedBlocksError extends Error {
  readonly types: BlockType[];

  constructor(types: BlockType[]) {
    super('Документ содержит неподдерживаемые блоки.');
    this.types = types;
  }
}
