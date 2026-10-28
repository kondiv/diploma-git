// Отправляет запросы создания, редактирования, импорта и скачивания документов и управления стилями.
import { apiDownload, apiRequest } from './client';
import type { DocumentLayout } from './models/documentLayout';
import type {
  DocumentContent,
  DocumentListItem,
  DocumentSummary,
  DocumentStyleDefinition,
  DocumentStyle,
  DocumentDetails,
} from './models/documents';
export type * from './models/documents';
export { DOCUMENT_TITLE_MAX_LENGTH } from './models/documents';

const documentPath = (documentId: string) => `/api/v1/documents/${documentId}`;

/** `/api/v1/documents`, `/api/v1/groups/{id}/documents` — документы и их DOCX-файлы. */
export const documentsApi = {
  layout: (documentId: string, content?: DocumentContent, signal?: AbortSignal) =>
    apiRequest<DocumentLayout>(`${documentPath(documentId)}/layout`, {
      method: content ? 'POST' : 'GET',
      body: content ? { content } : undefined,
      signal,
    }),

  importPersonal: (file: File) => {
    const body = new FormData();
    body.append('file', file);
    return apiRequest<DocumentSummary>('/api/v1/documents/import', { method: 'POST', body });
  },
  /** Документы, созданные текущим пользователем: личные и групповые. */
  listCreated: (signal?: AbortSignal) => apiRequest<DocumentListItem[]>('/api/v1/documents', { signal }),

  /** Доступные текущему участнику документы группы. */
  listForGroup: (groupId: string, signal?: AbortSignal) =>
    apiRequest<DocumentListItem[]>(`/api/v1/groups/${groupId}/documents`, { signal }),

  create: (title: string, styleId: string | null, templateId: string | null = null) =>
    apiRequest<DocumentSummary>('/api/v1/documents', {
      method: 'POST',
      body: { title, styleId, templateId },
    }),

  createForGroup: (
    groupId: string,
    title: string,
    styleId: string | null,
    templateId: string | null = null,
  ) =>
    apiRequest<DocumentSummary>(`/api/v1/groups/${groupId}/documents`, {
      method: 'POST',
      body: { title, styleId, templateId },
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
  remove: (styleId: string) => apiRequest<void>(`/api/v1/document-styles/${styleId}`, { method: 'DELETE' }),
  listForGroup: (groupId: string, signal?: AbortSignal) =>
    apiRequest<DocumentStyle[]>(`/api/v1/document-styles?groupId=${encodeURIComponent(groupId)}`, { signal }),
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
