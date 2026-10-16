import { apiDownload, apiRequest } from './client';

/**
 * DTO документов и стилей (`DiplomaGit.Application/Contracts/Documents`).
 * Сервер хранит содержимое в DOCX и сейчас поддерживает только три типа блоков.
 */

export type ServerBlockType = 'Paragraph' | 'Heading1' | 'Heading2';

export interface ServerBlock {
  type: ServerBlockType;
  text: string;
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
  lineSpacing: number;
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
  size: 'A4';
  orientation: 'Portrait' | 'Landscape';
  marginLeftMm: number;
  marginRightMm: number;
  marginTopMm: number;
  marginBottomMm: number;
}

export interface DocumentStyleDefinition {
  schemaVersion: number;
  page: PageLayoutDefinition;
  body: ParagraphStyleDefinition;
  heading1: ParagraphStyleDefinition;
  heading2: ParagraphStyleDefinition;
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

const documentPath = (documentId: string) => `/api/v1/documents/${documentId}`;

/** `/api/v1/documents`, `/api/v1/groups/{id}/documents` — документы и их DOCX-файлы. */
export const documentsApi = {
  /** Документы, созданные текущим пользователем: личные и групповые. */
  listCreated: (signal?: AbortSignal) => apiRequest<DocumentListItem[]>('/api/v1/documents', { signal }),

  /** Доступные текущему участнику документы группы. */
  listForGroup: (groupId: string, signal?: AbortSignal) =>
    apiRequest<DocumentListItem[]>(`/api/v1/groups/${groupId}/documents`, { signal }),

  create: (title: string, styleId: string | null) =>
    apiRequest<DocumentSummary>('/api/v1/documents', { method: 'POST', body: { title, styleId } }),

  createForGroup: (groupId: string, title: string, styleId: string | null) =>
    apiRequest<DocumentSummary>(`/api/v1/groups/${groupId}/documents`, {
      method: 'POST',
      body: { title, styleId },
    }),

  get: (documentId: string, signal?: AbortSignal) =>
    apiRequest<DocumentDetails>(documentPath(documentId), { signal }),

  /**
   * Сохраняет содержимое целиком (новый DOCX). `title`/`styleId` не передаются — сохраняются прежние.
   * Ревизий нет: при параллельной записи сохраняется последняя версия (см. DOC-10).
   */
  update: (documentId: string, input: { title?: string; styleId?: string; content: DocumentContent }) =>
    apiRequest<{ updated_at_utc: string }>(documentPath(documentId), { method: 'PUT', body: input }),

  applyStyle: (documentId: string, styleId: string) =>
    apiRequest<DocumentDetails>(`${documentPath(documentId)}/style`, { method: 'PUT', body: { styleId } }),

  remove: (documentId: string) => apiRequest<void>(documentPath(documentId), { method: 'DELETE' }),

  removeFromGroup: (groupId: string, documentId: string) =>
    apiRequest<void>(`/api/v1/groups/${groupId}/documents/${documentId}`, { method: 'DELETE' }),

  /** Скачивает сохранённый на сервере DOCX. */
  download: (documentId: string, title: string) =>
    apiDownload(`${documentPath(documentId)}/file`, `${title || 'document'}.docx`),
};

/** `/api/v1/document-styles` — системные, личные и групповые стили. */
export const stylesApi = {
  list: (signal?: AbortSignal) => apiRequest<DocumentStyle[]>('/api/v1/document-styles', { signal }),

  create: (name: string, definition: DocumentStyleDefinition) =>
    apiRequest<DocumentStyle>('/api/v1/document-styles', { method: 'POST', body: { name, definition } }),

  createForGroup: (groupId: string, name: string, definition: DocumentStyleDefinition) =>
    apiRequest<DocumentStyle>(`/api/v1/groups/${groupId}/document-styles`, {
      method: 'POST',
      body: { name, definition },
    }),

  update: (styleId: string, name: string, definition: DocumentStyleDefinition) =>
    apiRequest<DocumentStyle>(`/api/v1/document-styles/${styleId}`, {
      method: 'PUT',
      body: { name, definition },
    }),
};
