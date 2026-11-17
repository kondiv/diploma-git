import type { ServerBlock, SemanticBlockStyle } from '../api/documents';

/**
 * Модели разделов, которые пока работают на локальных данных: документы, стили, комментарии.
 * Форма данных следует принятым требованиям (`docs/product-requirements.md`,
 * `docs/style-profile-gost-7-32-2017.md`), но это не контракт сервера.
 */

/** Семантические блоки редактора: тип определяет оформление, а не ручное форматирование. */
export type BlockType =
  | 'structural-heading'
  | 'heading-1'
  | 'heading-2'
  | 'heading-3'
  | 'heading-4'
  | 'heading-5'
  | 'heading-6'
  | 'heading-7'
  | 'heading-8'
  | 'heading-9'
  | 'table' | 'image' | 'footnote' | 'table-of-contents' | 'page-break'
  | 'body'
  | 'numbered-list'
  | 'unordered-list'
  | 'bibliography-item'
  | 'figure-caption'
  | 'table-caption'
  | 'lettered-list'
  | 'note'
  | 'appendix-label'
  | 'appendix-title';

export interface DocumentBlock {
  id: string;
  type: BlockType;
  text: string;
  source?: ServerBlock;
}

export interface DocumentComment {
  id: string;
  blockId: string;
  authorName: string;
  text: string;
  createdAt: string;
  /** Глобальный статус обсуждения: `true` — Resolved (кто может закрывать — см. «Проверка и комментарии» в требованиях). */
  resolved: boolean;
  replies: { id: string; authorName: string; text: string; createdAt: string }[];
}

export interface DemoDocument {
  id: string;
  title: string;
  styleId: string;
  /** Групповое пространство; `null` — личный документ. */
  groupId: string | null;
  groupName: string | null;
  branch: string;
  branches: string[];
  blocks: DocumentBlock[];
  comments: DocumentComment[];
  createdAt: string;
  updatedAt: string;
}

// ---------- Стили ----------

export type StyleElementKey = BlockType;

export type Alignment = 'left' | 'center' | 'right' | 'justify';

export interface ElementFormat {
  keepWithNext?: boolean;
  keepLinesTogether?: boolean;
  widowControl?: boolean;
  color?: string;
  indentRight?: number;
  strikeThrough?: boolean;
  characterSpacingPt?: number;
  characterScalePercent?: number;
  lineHeightPt?: number;
  listMarker?: string;
  listNumberFormat?: string;
  includeParentNumbers?: boolean;
  fontFamily: string;
  /** Кегль, pt. */
  fontSize: number;
  bold: boolean;
  italic: boolean;
  underline: boolean;
  uppercase: boolean;
  alignment: Alignment;
  /** Межстрочный интервал (множитель). */
  lineSpacing: number;
  /** Интервалы до/после, pt. */
  spaceBefore: number;
  spaceAfter: number;
  /** Отступ слева, мм. */
  indentLeft: number;
  listLevelIndentStepMm?: number;
  /** Отступ первой строки, мм. */
  firstLineIndent: number;
  /** Разрыв страницы перед блоком. */
  pageBreakBefore: boolean;
  /** Автоматическая нумерация блока (заголовки, списки, источники). */
  autoNumber: boolean;
}

export interface DemoStyle {
  id: string;
  name: string;
  /** Системный стиль нельзя изменять — только дублировать. */
  isSystem: boolean;
  elements: Record<StyleElementKey, ElementFormat>;
  captions?: { table?: SemanticBlockStyle['caption']; image?: SemanticBlockStyle['caption'] };
  table?: { cell: ElementFormat; header: ElementFormat; borderWidthPt: number; borderColor: string; cellPaddingMm: number; widthPercent: number };
  headingNumbering?: {
    enabled: boolean;
    maximumDepth: number;
    separator: string;
    trailingPeriod: boolean;
    numberSuffix: string;
  };
  tableOfContents?: { minimumHeadingLevel: number; maximumHeadingLevel: number; includeStructuralHeadings: boolean };
  updatedAt: string;
}

