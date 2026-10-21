import { apiRequest } from './client';
import type { DocumentTemplate, SaveDocumentTemplate } from './models/documentTemplates';

const path = '/api/v1/document-templates';
export const templatesApi = {
  list: (groupId: string | null, signal?: AbortSignal) => apiRequest<DocumentTemplate[]>(path + (groupId ? `?groupId=${encodeURIComponent(groupId)}` : ''), { signal }),
  create: (groupId: string | null, input: SaveDocumentTemplate) => apiRequest<DocumentTemplate>(groupId ? `/api/v1/groups/${groupId}/document-templates` : path, { method: 'POST', body: input }),
  update: (id: string, input: SaveDocumentTemplate) => apiRequest<DocumentTemplate>(`${path}/${id}`, { method: 'PUT', body: input }),
};
