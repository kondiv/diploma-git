export type ServerBlockType = 'Paragraph' | 'StructuralHeading' | 'Heading1' | 'Heading2' | 'Heading3' | 'Heading4' | 'Heading5' | 'Heading6' | 'Heading7' | 'Heading8' | 'Heading9' | 'Table' | 'Image' | 'Footnote' | 'TableOfContents' | 'PageBreak'
  | 'UnorderedList' | 'NumberedList' | 'LetteredList' | 'BibliographyItem' | 'FigureCaption' | 'TableCaption'
  | 'Note' | 'AppendixLabel' | 'AppendixTitle';

export interface DocumentImageData {
  dataBase64: string;
  contentType: string;
  altText: string;
  widthMm: number;
  heightMm: number;
}

/** Объекты после текста ячейки: вложенная таблица (до 4 уровней) и до 20 рисунков без подписей. */
export interface DocumentTableCellContent {
  nestedTable?: DocumentTableData | null;
  images: DocumentImageData[];
}

export interface DocumentTableData {
  rows: string[][];
  headerRow: boolean;
  /** Матрица того же размера, что `rows`; `null` — в ячейках только текст. */
  cellContents?: DocumentTableCellContent[][] | null;
  /** Сумма 100; количество — по числу столбцов. */
  columnWidthsPercent?: number[] | null;
  rowHeightsMm?: number[] | null;
  /** Оформление ячеек из импортированного файла; интерфейс его только сохраняет. */
  cellFormatting?: unknown[][] | null;
}

/** Начало секции: этот и следующие блоки — на листах указанного размера и ориентации. */
export interface DocumentPageSetup {
  size: 'A4' | 'A3';
  orientation: 'Portrait' | 'Landscape';
}

export interface ServerBlock {
  type: ServerBlockType;
  checked?: boolean | null;
  alignment?: TextAlignment | null;
  pageSetup?: DocumentPageSetup | null;
  /** Постоянный идентификатор блока: к нему привязаны комментарии. Новые блоки получают UUID в редакторе. */
  blockId?: string | null;
  text: string;
  runs?: { text: string; link: string | null; bold?: boolean | null }[] | null;
  listId?: string | null;
  listLevel?: number | null;
  listStartAt?: number | null;
  bookmark?: string | null;
  caption?: string | null;
  captionPrefix?: string | null;
  table?: DocumentTableData | null;
  image?: DocumentImageData | null;
}

export interface DocumentContent {
  blocks: ServerBlock[];
}

/** id идентифицирует Git-коммит, sha256 — содержимое DOCX, как commitSha в редакторе. */
export interface DocumentVersion {
  id: string;
  number: number;
  createdAtUtc: string;
  authorName: string;
  sha256: string;
  sizeBytes: number;
  isCurrent: boolean;
  message: string;
}

export interface DocumentVersionHistory {
  versions: DocumentVersion[];
  canCreate: boolean;
  currentSha256: string;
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
export interface StyleObject { [key: string]: StyleValue }
export interface SemanticBlockStyle {
  kind: string;
  paragraph: ParagraphStyleDefinition;
  caption?: { label: string; separator: string; position: 'Above' | 'Below'; endPunctuation: string; numbering: { startAt: number; scope?: string; separator?: string } } | null;
  table?: { borderWidthPt: number; borderColor: string; cellPaddingMm: number; widthPercent: number } | null;
  list?: { marker: string; numberFormat: string; level: number; leftIndentMm: number; hangingIndentMm: number; levelIndentStepMm?: number; restartAfterHigherLevel: boolean; includeParentNumbers: boolean } | null;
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
  /** SHA-256 сохранённого DOCX: версия, к которой привязывается новый комментарий. */
  commitSha: string;
}

export type DocumentCommentStatus = 'Open' | 'Resolved';

export interface CommentReply {
  isDeleted: boolean;
  id: string;
  authorUserId: string;
  authorName: string;
  text: string;
  createdAtUtc: string;
}
export interface CommentReplies {
  items: CommentReply[];
  hasMore: boolean;
  canReply: boolean;
}

/** `GET /documents/{id}/comments`: комментарий к фрагменту `[rangeStart, rangeEnd)` текста блока. */
export interface DocumentComment {
  id: string;
  documentId: string;
  authorUserId: string;
  authorName: string;
  commitSha: string;
  blockId: string;
  rangeStart: number;
  rangeEnd: number;
  selectedTextHash: string;
  selectedTextSnapshot: string;
  text: string;
  status: DocumentCommentStatus;
  /** Фрагмент изменился так, что сервер не смог однозначно найти его заново. */
  isAnchorStale: boolean;
  resolvedByUserId: string | null;
  resolvedAtUtc: string | null;
  isDeleted: boolean;
  deletedAtUtc: string | null;
  createdAtUtc: string;
  updatedAtUtc: string;
}

/** Длина комментируемого фрагмента ограничена сервером. */
export const COMMENT_SELECTION_MAX_LENGTH = 10000;
export const COMMENT_TEXT_MAX_LENGTH = 4000;

export const DOCUMENT_TITLE_MAX_LENGTH = 200;

/** Уровень персонального доступа к личному документу (`DocumentAccessLevel`). */
export type DocumentAccessLevel = 'View' | 'Comment' | 'Edit' | 'ManageGit';

/** `GET /documents/{id}/users` — владелец и пользователи с выданными правами. */
export interface DocumentUserAccess {
  userId: string;
  name: string;
  isOwner: boolean;
  canView: boolean;
  canComment: boolean;
  canEdit: boolean;
  canManageGit: boolean;
}

/** `POST /documents/{id}/share-links`. `link` указывает на API-адрес активации, а не на страницу фронтенда. */
export interface DocumentShareLink {
  id: string;
  documentId: string;
  permission: DocumentAccessLevel;
  link: string;
  expiresAtUtc: string;
}

/** `GET /document-share-links/{token}/claim`. */
export interface DocumentShareLinkClaim {
  documentId: string;
  permission: DocumentAccessLevel;
  claimedAtUtc: string;
}

