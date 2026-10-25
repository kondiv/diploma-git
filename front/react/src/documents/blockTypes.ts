import type { ServerBlockType } from '../api/documents';
import type { BlockType } from '../demo/types';

export const SERVER_BLOCK_TYPE_BY_EDITOR_TYPE: Record<BlockType, ServerBlockType> = {
  'heading-5': 'Heading5',
  'heading-6': 'Heading6',
  'heading-7': 'Heading7',
  'heading-8': 'Heading8',
  'heading-9': 'Heading9',
  table: 'Table',
  image: 'Image',
  footnote: 'Footnote',
  'table-of-contents': 'TableOfContents',
  'page-break': 'PageBreak',
  body: 'Paragraph',
  'structural-heading': 'StructuralHeading',
  'heading-1': 'Heading1', 'heading-2': 'Heading2', 'heading-3': 'Heading3', 'heading-4': 'Heading4',
  'numbered-list': 'NumberedList',
  'unordered-list': 'UnorderedList',
  'lettered-list': 'LetteredList',
  'bibliography-item': 'BibliographyItem',
  'figure-caption': 'FigureCaption',
  'table-caption': 'TableCaption',
  note: 'Note',
  'appendix-label': 'AppendixLabel',
  'appendix-title': 'AppendixTitle',
};
export const EDITOR_BLOCK_TYPE_BY_SERVER_TYPE = Object.fromEntries(Object.entries(SERVER_BLOCK_TYPE_BY_EDITOR_TYPE).map(([key, value]) => [value, key])) as Record<ServerBlockType, BlockType>;
export const SERVER_BLOCK_TYPES = new Set<BlockType>(Object.keys(SERVER_BLOCK_TYPE_BY_EDITOR_TYPE) as BlockType[]);
export const SERVER_STYLE_ELEMENTS = SERVER_BLOCK_TYPES;

