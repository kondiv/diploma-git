export type ServerBlockType = 'Paragraph' | 'StructuralHeading' | 'Heading1' | 'Heading2' | 'Heading3' | 'Heading4' | 'Heading5' | 'Heading6' | 'Heading7' | 'Heading8' | 'Heading9' | 'Table' | 'Image' | 'Footnote' | 'TableOfContents' | 'PageBreak'
  | 'UnorderedList' | 'NumberedList' | 'LetteredList' | 'BibliographyItem' | 'FigureCaption' | 'TableCaption'
  | 'Note' | 'AppendixLabel' | 'AppendixTitle';

export interface ServerBlock {
  type: ServerBlockType;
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
  table?: { rows: string[][]; headerRow: boolean } | null;
  image?: { dataBase64: string; contentType: string; altText: string; widthMm: number; heightMm: number } | null;
}

export interface DocumentContent {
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
  list?: { marker: string; numberFormat: string; level: number; leftIndentMm: number; hangingIndentMm: number; restartAfterHigherLevel: boolean; includeParentNumbers: boolean } | null;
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
export const COMMENT_SELECTION_MAX_LENGTH = 300;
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

