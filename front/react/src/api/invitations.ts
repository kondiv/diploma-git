import { apiRequest } from './client';
import { API_MAX_PAGE_SIZE, type Invitation } from './types';

/**
 * Приглашения в группу (`/api/v1/invitations`, `/api/v1/groups/{id}/invitations`).
 * Вступление — только явным принятием адресатом с тем же подтверждённым email; GET ничего не меняет.
 */
export const invitationsApi = {
  /** Приглашает по email. `lifetime` — дни 1–30, `null` — бессрочно. Повтор для того же email продлевает срок. */
  send: (groupId: string, email: string, lifetime: number | null) =>
    apiRequest<Invitation>(`/api/v1/groups/${groupId}/invitations`, {
      method: 'POST',
      body: { email, lifetime },
    }),

  /** Повторная отправка: срок отсчитывается заново и адресат получает уведомление. */
  resend: (groupId: string, invitationId: string, lifetime: number | null) =>
    apiRequest<Invitation>(`/api/v1/groups/${groupId}/invitations/${invitationId}/resend`, {
      method: 'POST',
      body: { lifetime },
    }),

  cancel: (groupId: string, invitationId: string) =>
    apiRequest<Invitation>(`/api/v1/groups/${groupId}/invitations/${invitationId}/cancel`, { method: 'POST' }),

  /** Приглашения группы — для текущего администратора и Manager. */
  listForGroup: (groupId: string, signal?: AbortSignal) =>
    apiRequest<Invitation[]>(`/api/v1/groups/${groupId}/invitations`, {
      query: { page: 1, pageSize: API_MAX_PAGE_SIZE },
      signal,
    }),

  /** Входящие приглашения текущего пользователя (нужен подтверждённый email). */
  listIncoming: (signal?: AbortSignal) => apiRequest<Invitation[]>('/api/v1/invitations', { signal }),

  /** Просмотр приглашения адресатом. Не выполняет вступление. */
  get: (invitationId: string, signal?: AbortSignal) =>
    apiRequest<Invitation>(`/api/v1/invitations/${invitationId}`, { signal }),

  accept: (invitationId: string) =>
    apiRequest<Invitation>(`/api/v1/invitations/${invitationId}/accept`, { method: 'POST' }),

  reject: (invitationId: string) =>
    apiRequest<Invitation>(`/api/v1/invitations/${invitationId}/reject`, { method: 'POST' }),
};
