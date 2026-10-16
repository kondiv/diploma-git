import { apiBlob, apiRequest } from './client';
import type { CurrentUser, PublicUser, UserGroupMembership } from './types';

/** `/api/v1/users` — профиль, аватар и группы пользователя. */
export const usersApi = {
  /** Текущий пользователь. Бэкенд создаёт локальный профиль при первом запросе. */
  getMe: (signal?: AbortSignal) => apiRequest<CurrentUser>('/api/v1/users/me', { signal }),

  updateDisplayName: (displayName: string) =>
    apiRequest<CurrentUser>('/api/v1/users/me', { method: 'PATCH', body: { displayName } }),

  uploadAvatar: (file: File) => {
    const form = new FormData();
    form.append('file', file);
    return apiRequest<CurrentUser>('/api/v1/users/me/avatar', { method: 'PUT', body: form });
  },

  deleteAvatar: () => apiRequest<void>('/api/v1/users/me/avatar', { method: 'DELETE' }),

  /** Публичный профиль: без email и внешней идентичности. */
  getById: (userId: string, signal?: AbortSignal) =>
    apiRequest<PublicUser>(`/api/v1/users/${userId}`, { signal }),

  /** Группы и роли пользователя. Доступно только для самого себя — чужой id даёт 403. */
  getGroups: (userId: string, signal?: AbortSignal) =>
    apiRequest<UserGroupMembership[]>(`/api/v1/users/${userId}/groups`, { signal }),

  /** Содержимое аватара по `avatarUrl` из профиля. */
  getAvatar: (avatarUrl: string, signal?: AbortSignal) => apiBlob(avatarUrl, signal),
};
