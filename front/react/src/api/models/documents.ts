// Описывает DTO документов, параметры стилей и структуры содержимого для HTTP API.
export type ServerBlockType =
  | 'Paragraph'
  | 'StructuralHeading'
  | 'Heading1'
  | 'Heading2'
  | 'Heading3'
  | 'Heading4'
  | 'Heading5'
  | 'Heading6'
  | 'Heading7'
  | 'Heading8'
  | 'Heading9'
  | 'Table'
  | 'Image'
  | 'Footnote'
  | 'TableOfContents'
  | 'PageBreak'
  | 'UnorderedList'
  | 'NumberedList'
  | 'LetteredList'
  | 'BibliographyItem'
  | 'FigureCaption'
  | 'TableCaption'
  | 'Note'
  | 'AppendixLabel'
  | 'AppendixTitle';

export interface ServerBlock {
  pageBreakAfter?: boolean;
  keepWithNextBlock?: boolean;
  importedImageCaption?: {
    text: string;
    formatting: ParagraphStyleDefinition;
    runs: NonNullable<ServerBlock['runs']>;
    beforeImage: boolean;
  } | null;
  importedContents?: ImportedContentsEntry[] | null;
  sourceId?: string | null;
  formattingSourceId?: string | null;
  displayNumber?: string | null;
  sourceBookmarks?: string[];
  isReadOnly?: boolean;
  formatting?: ParagraphStyleDefinition | null;
  type: ServerBlockType;
  text: string;
  runs?:
    | {
        text: string;
        link: string | null;
        bold?: boolean | null;
        formatting?: ParagraphStyleDefinition | null;
        sourceRunId?: number | null;
      }[]
    | null;
  listId?: string | null;
  listLevel?: number | null;
  listStartAt?: number | null;
  bookmark?: string | null;
  caption?: string | null;
  captionPrefix?: string | null;
  table?: {
    rows: string[][];
    headerRow: boolean;
    cellFormatting?: ParagraphStyleDefinition[][] | null;
  } | null;
  image?: {
    dataBase64: string;
    contentType: string;
    altText: string;
    widthMm: number;
    heightMm: number;
  } | null;
}

export interface ImportedContentsEntry {
  text: string;
  pageNumber: string | null;
  formatting: ParagraphStyleDefinition;
  runs: NonNullable<ServerBlock['runs']>;
  tabPositionMm: number | null;
  dottedLeader: boolean;
}

export interface DocumentContent {
  importedStyle?: DocumentStyleDefinition | null;
  importWarnings?: string[];
  blocks: ServerBlock[];
}

export interface DocumentListItem {
  id: string;
  title: string;
  styleId: string | null;
  /** `null` — личный документ. */
  groupId: string | null;
  createdAtUtc: string;
  updatedAtUtc: string;
}

export interface DocumentSummary {
  id: string;
  title: string;
  styleId: string | null;
}

export type TextAlignment = 'Left' | 'Center' | 'Right' | 'Justify';

export interface ParagraphStyleDefinition {
  fontFamily: string;
  fontSizePt: number;
  color: string;
  bold: boolean;
  italic: boolean;
  underline: boolean;
  alignment: TextAlignment;
  lineSpacing: { mode: 'Multiple' | 'Exact' | 'AtLeast'; value: number; unit: 'Multiplier' | 'Point' };
  strikeThrough: boolean;
  smallCaps: boolean;
  textTransform: 'None' | 'Uppercase' | 'Lowercase';
  characterSpacingPt: number;
  characterScalePercent: number;
  keepLinesTogether: boolean;
  widowControl: boolean;
  suppressHyphenation: boolean;
  advanced: StyleObject;
  firstLineIndentMm: number;
  leftIndentMm: number;
  rightIndentMm: number;
  /** Интервалы до/после абзаца на сервере — в миллиметрах. */
  spaceBeforeMm: number;
  spaceAfterMm: number;
  pageBreakBefore: boolean;
  keepWithNext: boolean;
}

export interface PageLayoutDefinition {
  widthMm?: number | null;
  heightMm?: number | null;
  size: 'A4' | 'A3';
  orientation: 'Portrait' | 'Landscape';
  marginLeftMm: number;
  marginRightMm: number;
  marginTopMm: number;
  marginBottomMm: number;
  gutterMm: number;
  mirrorMargins: boolean;
  verticalAlignment: string;
  columns: { count: number; spacingMm: number; equalWidth: boolean; separator: boolean };
}

export type StyleValue = string | number | boolean | null | StyleObject | StyleValue[];
export interface StyleObject {
  [key: string]: StyleValue;
}
export interface SemanticBlockStyle {
  kind: string;
  paragraph: ParagraphStyleDefinition;
  caption?: {
    label: string;
    separator: string;
    position: 'Above' | 'Below';
    endPunctuation: string;
    numbering: { startAt: number; scope?: string; separator?: string };
  } | null;
  table?: { borderWidthPt: number; borderColor: string; cellPaddingMm: number; widthPercent: number } | null;
  list?: {
    marker: string;
    numberFormat: string;
    level: number;
    leftIndentMm: number;
    hangingIndentMm: number;
    restartAfterHigherLevel: boolean;
    includeParentNumbers: boolean;
  } | null;
}

export interface DocumentStyleDefinition {
  schemaVersion: number;
  layout: {
    page: PageLayoutDefinition;
    headerFooter: StyleObject;
    pageNumbering: StyleObject;
    printMode: string;
    defaultLanguageTag: string;
    autoHyphenation: boolean;
  };
  blockStyles: { styles: SemanticBlockStyle[] };
  rules: StyleObject;
  sectionOverrides: StyleObject[];
  inlineStyles: { hyperlinkColor: string; hyperlinkUnderline: boolean };
  legacyConfiguration?: StyleObject | null;
}

export interface DocumentStyle {
  id: string;
  name: string;
  createdByUserId: string | null;
  groupId: string | null;
  isSystem: boolean;
  definition: DocumentStyleDefinition;
}

export interface DocumentDetails {
  id: string;
  title: string;
  styleId: string | null;
  style: DocumentStyle | null;
  content: DocumentContent;
}

export const DOCUMENT_TITLE_MAX_LENGTH = 200;
