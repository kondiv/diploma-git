import type {
  DocumentContent,
  DocumentStyle,
  DocumentStyleDefinition,
  ParagraphStyleDefinition,
  ServerBlockType,
  TextAlignment,
} from '../api/documents';
import { gostElements, systemStyle } from '../demo/styleDefaults';
import type { Alignment, BlockType, DemoStyle, DocumentBlock, ElementFormat, StyleElementKey } from '../demo/types';

/**
 * Сопоставление богатой модели редактора с текущим контрактом сервера.
 *
 * Сервер хранит DOCX только с абзацами и заголовками 1–2 уровня (DOC-4 #99 расширит набор).
 * Остальные типы блоков редактора в серверном документе недоступны: их нельзя ни создать,
 * ни молча превратить в абзацы при сохранении.
 */

const TO_SERVER: Partial<Record<BlockType, ServerBlockType>> = {
  body: 'Paragraph',
  'heading-1': 'Heading1',
  'heading-2': 'Heading2',
};

const FROM_SERVER: Record<ServerBlockType, BlockType> = {
  Paragraph: 'body',
  Heading1: 'heading-1',
  Heading2: 'heading-2',
};

/** Типы блоков, которые сервер сохраняет без потерь. */
export const SERVER_BLOCK_TYPES = new Set<BlockType>(Object.keys(TO_SERVER) as BlockType[]);

/** Элементы стиля, которые есть в серверной модели. Прочие параметры появятся с DOC-5 #60. */
export const SERVER_STYLE_ELEMENTS = new Set<StyleElementKey>(['heading-1', 'heading-2', 'body']);

export function toEditorBlocks(content: DocumentContent): DocumentBlock[] {
  // У серверных блоков нет идентификаторов (появятся с DOC-2 #97): создаём локальные на время сессии.
  return content.blocks.map((block) => ({
    id: crypto.randomUUID(),
    type: FROM_SERVER[block.type] ?? 'body',
    text: block.text,
  }));
}

export class UnsupportedBlocksError extends Error {
  readonly types: BlockType[];

  constructor(types: BlockType[]) {
    super('Документ содержит блоки, которые сервер пока не сохраняет.');
    this.name = 'UnsupportedBlocksError';
    this.types = types;
  }
}

/** Содержимое для `PUT /documents/{id}`. Неподдерживаемый блок — ошибка, а не тихое преобразование. */
export function toServerContent(blocks: DocumentBlock[]): DocumentContent {
  const unsupported = [...new Set(blocks.map((block) => block.type).filter((type) => !TO_SERVER[type]))];
  if (unsupported.length) throw new UnsupportedBlocksError(unsupported);
  return { blocks: blocks.map((block) => ({ type: TO_SERVER[block.type]!, text: block.text })) };
}

// ---------- Стили ----------

const PT_PER_MM = 72 / 25.4;

/** Интервалы до/после: в модели редактора — pt, на сервере — мм. */
export const mmToPt = (mm: number) => Math.round(mm * PT_PER_MM * 10) / 10;
export const ptToMm = (pt: number) => Math.round((pt / PT_PER_MM) * 100) / 100;

const ALIGNMENT_FROM_SERVER: Record<TextAlignment, Alignment> = {
  Left: 'left',
  Center: 'center',
  Right: 'right',
  Justify: 'justify',
};

const ALIGNMENT_TO_SERVER: Record<Alignment, TextAlignment> = {
  left: 'Left',
  center: 'Center',
  right: 'Right',
  justify: 'Justify',
};

function formatFromServer(paragraph: ParagraphStyleDefinition, base: ElementFormat): ElementFormat {
  return {
    ...base,
    fontFamily: paragraph.fontFamily,
    fontSize: paragraph.fontSizePt,
    bold: paragraph.bold,
    italic: paragraph.italic,
    underline: paragraph.underline,
    // Регистра и автонумерации в серверном DOCX нет: показываем ровно то, что попадёт в файл.
    uppercase: false,
    autoNumber: false,
    alignment: ALIGNMENT_FROM_SERVER[paragraph.alignment] ?? base.alignment,
    lineSpacing: paragraph.lineSpacing,
    spaceBefore: mmToPt(paragraph.spaceBeforeMm),
    spaceAfter: mmToPt(paragraph.spaceAfterMm),
    indentLeft: paragraph.leftIndentMm,
    firstLineIndent: paragraph.firstLineIndentMm,
    pageBreakBefore: paragraph.pageBreakBefore,
  };
}

/** Серверный стиль в модели редактора: для предпросмотра и редактора стиля. */
export function styleFromServer(style: DocumentStyle | null): DemoStyle {
  if (!style) return { ...systemStyle, elements: withoutNumbering(systemStyle.elements) };
  const defaults = gostElements();
  const elements = withoutNumbering(defaults);
  elements.body = formatFromServer(style.definition.body, defaults.body);
  elements['heading-1'] = formatFromServer(style.definition.heading1, defaults['heading-1']);
  elements['heading-2'] = formatFromServer(style.definition.heading2, defaults['heading-2']);
  return { id: style.id, name: style.name, isSystem: style.isSystem, elements, updatedAt: '' };
}

function withoutNumbering(elements: Record<StyleElementKey, ElementFormat>) {
  const copy = structuredClone(elements);
  for (const key of Object.keys(copy) as StyleElementKey[]) copy[key].autoNumber = false;
  return copy;
}

function keepMm(pt: number, previousMm: number) {
  return pt === mmToPt(previousMm) ? previousMm : ptToMm(pt);
}

function formatToServer(format: ElementFormat, previous: ParagraphStyleDefinition): ParagraphStyleDefinition {
  return {
    // Поля, которых нет в редакторе (цвет, правый отступ, «не отрывать от следующего»), сохраняются как были.
    ...previous,
    fontFamily: format.fontFamily,
    fontSizePt: format.fontSize,
    bold: format.bold,
    italic: format.italic,
    underline: format.underline,
    alignment: ALIGNMENT_TO_SERVER[format.alignment],
    lineSpacing: format.lineSpacing,
    // Неизменённый интервал не пересчитываем: двойное преобразование мм → pt → мм дало бы погрешность.
    spaceBeforeMm: keepMm(format.spaceBefore, previous.spaceBeforeMm),
    spaceAfterMm: keepMm(format.spaceAfter, previous.spaceAfterMm),
    leftIndentMm: format.indentLeft,
    firstLineIndentMm: format.firstLineIndent,
    pageBreakBefore: format.pageBreakBefore,
  };
}

/** Определение для `PUT /document-styles/{id}` на основе исходного серверного стиля. */
export function definitionFromEditor(
  elements: Record<StyleElementKey, ElementFormat>,
  base: DocumentStyleDefinition,
): DocumentStyleDefinition {
  return {
    ...base,
    body: formatToServer(elements.body, base.body),
    heading1: formatToServer(elements['heading-1'], base.heading1),
    heading2: formatToServer(elements['heading-2'], base.heading2),
  };
}
