import type { DocumentContent, DocumentStyle, ParagraphStyleDefinition, ServerBlock, ServerBlockType } from '../api/documents';
import { gostElements, systemStyle } from '../demo/styleDefaults';
import { googleDocsLineHeightPt } from './lineMetrics';
import type { BlockType, DemoStyle, DocumentBlock, ElementFormat, StyleElementKey } from '../demo/types';

const TO_SERVER: Record<BlockType, ServerBlockType> = {
  'heading-5': 'Heading5',
  'heading-6': 'Heading6',
  'heading-7': 'Heading7',
  'heading-8': 'Heading8',
  'heading-9': 'Heading9',
  table: 'Table', image: 'Image', footnote: 'Footnote', 'table-of-contents': 'TableOfContents', 'page-break': 'PageBreak',
  body: 'Paragraph', 'structural-heading': 'StructuralHeading',
  'heading-1': 'Heading1', 'heading-2': 'Heading2', 'heading-3': 'Heading3', 'heading-4': 'Heading4',
  'numbered-list': 'NumberedList', 'unordered-list': 'UnorderedList', 'lettered-list': 'LetteredList',
  'bibliography-item': 'BibliographyItem', 'figure-caption': 'FigureCaption', 'table-caption': 'TableCaption',
  note: 'Note', 'appendix-label': 'AppendixLabel', 'appendix-title': 'AppendixTitle',
};
const FROM_SERVER = Object.fromEntries(Object.entries(TO_SERVER).map(([key, value]) => [value, key])) as Record<ServerBlockType, BlockType>;
export const SERVER_BLOCK_TYPES = new Set<BlockType>(Object.keys(TO_SERVER) as BlockType[]);
export const SERVER_STYLE_ELEMENTS = SERVER_BLOCK_TYPES;

export function toEditorBlocks(content: DocumentContent): DocumentBlock[] {
  return content.blocks.map((block) => ({
    id: crypto.randomUUID(), type: FROM_SERVER[block.type], text: block.text, source: block,
  }));
}

export class UnsupportedBlocksError extends Error {
  readonly types: BlockType[];
  constructor(types: BlockType[]) { super('Документ содержит неподдерживаемые блоки.'); this.types = types; }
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
    if (!added && end >= prefix) { if (inserted) runs.push({ ...run, text: inserted }); added = true; }
    const after = run.text.slice(Math.max(0, source.text.length - suffix - offset));
    if (after) runs.push({ ...run, text: after });
    offset = end;
  }
  if (!added && inserted) runs.push({ text: inserted, link: null });
  return runs;
}

export function toServerContent(blocks: DocumentBlock[]): DocumentContent {
  const unsupported = blocks.filter((block) => !TO_SERVER[block.type]).map((block) => block.type);
  if (unsupported.length) throw new UnsupportedBlocksError(unsupported);
  return { blocks: blocks.map((block) => {
    const isList = ['numbered-list', 'unordered-list', 'lettered-list', 'bibliography-item'].includes(block.type);
    return {
      ...block.source, type: TO_SERVER[block.type], text: block.text,
      runs: block.source ? editedRuns(block.source, block.text) : null,
      listId: isList ? block.source?.listId : null,
      listLevel: isList ? block.source?.listLevel : null,
      listStartAt: isList ? block.source?.listStartAt : null,
    };
  }) };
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
  const a = toServerContent([first]).blocks[0];
  const b = toServerContent([second]).blocks[0];
  return { ...a, text: a.text + b.text,
    runs: a.runs || b.runs ? [...a.runs ?? [{ text: a.text, link: null }], ...b.runs ?? [{ text: b.text, link: null }]] : null };
}

const PT_PER_MM = 72 / 25.4;
export const mmToPt = (mm: number) => Math.round(mm * PT_PER_MM * 20) / 20;
export const ptToMm = (pt: number) => Math.round(pt / PT_PER_MM * 100) / 100;

function formatFromServer(paragraph: ParagraphStyleDefinition, base: ElementFormat): ElementFormat {
  return {
    ...base, fontFamily: paragraph.fontFamily, fontSize: Math.round(paragraph.fontSizePt * 2) / 2,
    bold: paragraph.bold, italic: paragraph.italic, underline: paragraph.underline,
    uppercase: paragraph.textTransform === 'Uppercase', autoNumber: false,
    alignment: paragraph.alignment.toLowerCase() as ElementFormat['alignment'],
    lineSpacing: paragraph.lineSpacing.mode === 'Multiple' ? paragraph.lineSpacing.value : paragraph.lineSpacing.value / paragraph.fontSizePt,
    spaceBefore: mmToPt(paragraph.spaceBeforeMm), spaceAfter: mmToPt(paragraph.spaceAfterMm),
    indentLeft: paragraph.leftIndentMm, firstLineIndent: paragraph.firstLineIndentMm,
    pageBreakBefore: paragraph.pageBreakBefore,
    keepWithNext: paragraph.keepWithNext,
    keepLinesTogether: paragraph.keepLinesTogether,
    widowControl: paragraph.widowControl,
    color: paragraph.color, indentRight: paragraph.rightIndentMm,
    strikeThrough: paragraph.strikeThrough, characterSpacingPt: paragraph.characterSpacingPt,
    characterScalePercent: paragraph.characterScalePercent,
    lineHeightPt: googleDocsLineHeightPt(paragraph.fontFamily, paragraph.fontSizePt, paragraph.lineSpacing),
  };
}

export function styleFromServer(style: DocumentStyle | null): DemoStyle {
  if (!style) return structuredClone(systemStyle);
  const defaults = gostElements();
  const elements = structuredClone(defaults);
  for (const key of Object.keys(elements) as StyleElementKey[]) {
    elements[key].autoNumber = false;
    const kind = key === 'image' ? 'Figure' : key === 'table-of-contents' ? 'TocEntry1' : TO_SERVER[key] === 'Paragraph' ? 'Body' : TO_SERVER[key];
    const definition = style?.definition.blockStyles.styles.find((item) => item.kind === kind);
    if (definition) {
      elements[key] = formatFromServer(definition.paragraph, defaults[key]);
      if (key.startsWith('heading-')) elements[key].autoNumber = Boolean(style?.definition.rules.headingNumbering
        && (style.definition.rules.headingNumbering as { enabled?: boolean }).enabled);
      if (definition.list) {
        elements[key].listMarker = definition.list.marker;
        elements[key].listNumberFormat = definition.list.numberFormat;
        elements[key].includeParentNumbers = definition.list.includeParentNumbers;
        elements[key].autoNumber = definition.list.numberFormat !== 'Bullet';
      }
    }
  }
  return { ...systemStyle, id: style?.id ?? systemStyle.id, name: style?.name ?? systemStyle.name,
    isSystem: style?.isSystem ?? true, elements,
    captions: { table: style.definition.blockStyles.styles.find((item) => item.kind === 'TableCaption')?.caption,
      image: style.definition.blockStyles.styles.find((item) => item.kind === 'FigureCaption')?.caption },
    table: {
      cell: formatFromServer(style.definition.blockStyles.styles.find((item) => item.kind === 'TableCell')!.paragraph, defaults.body),
      header: formatFromServer(style.definition.blockStyles.styles.find((item) => item.kind === 'TableHeader')!.paragraph, defaults.body),
      borderWidthPt: 0.5, borderColor: '#000000', cellPaddingMm: 2, widthPercent: 100,
      ...style.definition.blockStyles.styles.find((item) => item.kind === 'Table')?.table,
    },
    headingNumbering: style.definition.rules.headingNumbering as unknown as DemoStyle['headingNumbering'],
    tableOfContents: style.definition.rules.tableOfContents as unknown as DemoStyle['tableOfContents'] };
}
