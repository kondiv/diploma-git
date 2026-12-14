import { apiDownload, apiRequest } from './client';
import type {
  CommentReplies,
  CommentReply,
  DocumentAccessLevel,
  DocumentComment,
  DocumentContent,
  DocumentDetails,
  DocumentListItem,
  DocumentShareLink,
  DocumentShareLinkClaim,
  DocumentStyle,
  DocumentStyleDefinition,
  DocumentSummary,
  DocumentUserAccess,
  DocumentVersion,
  DocumentVersionHistory,
} from './models/documents';
export type * from './models/documents';
export { COMMENT_SELECTION_MAX_LENGTH, COMMENT_TEXT_MAX_LENGTH, DOCUMENT_TITLE_MAX_LENGTH } from './models/documents';

const documentPath = (documentId: string) => `/api/v1/documents/${documentId}`;

/** `/api/v1/documents`, `/api/v1/groups/{id}/documents` — документы и их DOCX-файлы. */
export const documentsApi = {
  importFile: (file: File, styleId: string | null, title: string, styleName: string) => {
    const form = new FormData();
    form.append('file', file);
    form.append('title', title);
    if (styleId) form.append('styleId', styleId);
    else form.append('styleName', styleName);
    return apiRequest<DocumentSummary>('/api/v1/documents/import', { method: 'POST', body: form });
  },

  /** Документы, созданные текущим пользователем: личные и групповые. */
  listCreated: (signal?: AbortSignal) => apiRequest<DocumentListItem[]>('/api/v1/documents', { signal }),

  /** Доступные текущему участнику документы группы. */
  listForGroup: (groupId: string, signal?: AbortSignal) =>
    apiRequest<DocumentListItem[]>(`/api/v1/groups/${groupId}/documents`, { signal }),

  create: (title: string, styleId: string | null, templateId: string | null = null) =>
    apiRequest<DocumentSummary>('/api/v1/documents', { method: 'POST', body: { title, styleId, templateId } }),

  createForGroup: (groupId: string, title: string, styleId: string | null, templateId: string | null = null) =>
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
    apiRequest<{ updated_at_utc: string; commitSha: string }>(documentPath(documentId), { method: 'PUT', body: input }),

  applyStyle: (documentId: string, styleId: string) =>
    apiRequest<DocumentDetails>(`${documentPath(documentId)}/style`, { method: 'PUT', body: { styleId } }),

  remove: (documentId: string) => apiRequest<void>(documentPath(documentId), { method: 'DELETE' }),

  removeFromGroup: (groupId: string, documentId: string) =>
    apiRequest<void>(`/api/v1/groups/${groupId}/documents/${documentId}`, { method: 'DELETE' }),

  /** Скачивает сохранённый на сервере DOCX. */
  download: (documentId: string, title: string) =>
    apiDownload(`${documentPath(documentId)}/file`, `${title || 'document'}.docx`),

  /** Владелец и пользователи с персональным доступом. Только владельцу личного документа. */
  listUsers: (documentId: string, signal?: AbortSignal) =>
    apiRequest<DocumentUserAccess[]>(`${documentPath(documentId)}/users`, { signal }),

  /** Одноразовая ссылка доступа к личному документу на 7 дней. */
  createShareLink: (documentId: string, permission: DocumentAccessLevel) =>
    apiRequest<DocumentShareLink>(`${documentPath(documentId)}/share-links`, {
      method: 'POST',
      body: { permission },
    }),

  /** Активирует ссылку: текущий пользователь получает доступ, ссылка становится использованной. */
  claimShareLink: (token: string) =>
    apiRequest<DocumentShareLinkClaim>(`/api/v1/document-share-links/${encodeURIComponent(token)}/claim`),
};

const versionsPath = (documentId: string) => `${documentPath(documentId)}/versions`;

/** Явные снимки DOCX. Эти запросы не перезаписывают рабочий документ. */
export const versionsApi = {
  list: (documentId: string, signal?: AbortSignal) =>
    apiRequest<DocumentVersionHistory>(versionsPath(documentId), { signal }),

  create: (documentId: string, input: { message: string; expectedSha256: string; expectedHead: string | null }) =>
    apiRequest<DocumentVersion>(versionsPath(documentId), { method: 'POST', body: input }),

  preview: (documentId: string, versionId: string, signal?: AbortSignal) =>
    apiRequest<DocumentContent>(`${versionsPath(documentId)}/${encodeURIComponent(versionId)}/preview`, { signal }),

  download: (documentId: string, version: DocumentVersion) =>
    apiDownload(`${versionsPath(documentId)}/${encodeURIComponent(version.id)}/download`, `version-${version.number}.docx`),
};

/** `/api/v1/documents/{id}/comments` — комментарии к фрагментам текста. */
export const commentsApi = {
  replies: (documentId: string, commentId: string, page = 1, signal?: AbortSignal) =>
    apiRequest<CommentReplies>(`${documentPath(documentId)}/comments/${commentId}/replies?page=${page}&pageSize=30`, { signal }),

  reply: (documentId: string, commentId: string, text: string, requestId: string) =>
    apiRequest<CommentReply>(`${documentPath(documentId)}/comments/${commentId}/replies`, { method: 'POST', body: { text, requestId } }),
  list: (documentId: string, signal?: AbortSignal) =>
    apiRequest<DocumentComment[]>(`${documentPath(documentId)}/comments`, { signal }),

  /** `commitSha` — версия, которую видит пользователь; если документ с тех пор сохранён, сервер ответит 409. */
  create: (documentId: string, input: { commitSha: string; blockId: string; rangeStart: number; rangeEnd: number; text: string }) =>
    apiRequest<DocumentComment>(`${documentPath(documentId)}/comments`, { method: 'POST', body: input }),

  resolve: (documentId: string, commentId: string) =>
    apiRequest<DocumentComment>(`${documentPath(documentId)}/comments/${commentId}/resolve`, { method: 'POST' }),

  reopen: (documentId: string, commentId: string) =>
    apiRequest<DocumentComment>(`${documentPath(documentId)}/comments/${commentId}/reopen`, { method: 'POST' }),

  remove: (documentId: string, commentId: string) =>
    apiRequest<void>(`${documentPath(documentId)}/comments/${commentId}`, { method: 'DELETE' }),
};

/** Токен из API-адреса `.../document-share-links/{token}/claim`. */
export function shareLinkToken(link: string) {
  const match = /\/document-share-links\/([^/?#]+)\/claim/.exec(link);
  return match ? decodeURIComponent(match[1]) : null;
}

/** Адрес страницы фронтенда, через которую получатель активирует ссылку после входа. */
export const shareLinkUrl = (token: string) => `${window.location.origin}/share/${encodeURIComponent(token)}`;

/** `/api/v1/document-styles` — системные, личные и групповые стили. */
export const stylesApi = {
  remove: (styleId: string) => apiRequest<void>(`/api/v1/document-styles/${styleId}`, { method: 'DELETE' }),
  listForGroup: (groupId: string, signal?: AbortSignal) => apiRequest<DocumentStyle[]>(`/api/v1/document-styles?groupId=${encodeURIComponent(groupId)}`, { signal }),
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
