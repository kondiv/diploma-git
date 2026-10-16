import { apiRequest } from './client';
import {
  API_MAX_PAGE_SIZE,
  type Group,
  type GroupDetails,
  type GroupList,
  type GroupMembership,
  type GroupRole,
  type GroupSummary,
} from './types';

const base = '/api/v1/groups';

/** Изменяемые настройки группы: отсутствующее поле не меняется, явное `false` сохраняется. */
export interface GroupSettingsPatch {
  membersCanViewDocuments?: boolean;
}

// Защита от бесконечного цикла при некорректном totalCount: 20 страниц по 100 групп.
const MAX_PAGES = 20;

/** `/api/v1/groups` — группы, участники, роли и передача администрирования. */
export const groupsApi = {
  create: (name: string) => apiRequest<Group>(base, { method: 'POST', body: { name } }),

  /** Одна страница групп текущего пользователя. */
  list: (params: { search?: string; page?: number; pageSize?: number }, signal?: AbortSignal) =>
    apiRequest<GroupList>(base, { query: params, signal }),

  /**
   * Все группы текущего пользователя по страницам API (не больше 100 за запрос).
   * Страницы запрашиваются последовательно: gateway ограничивает частоту запросов.
   */
  listAll: async (search: string, signal?: AbortSignal) => {
    const items: GroupSummary[] = [];
    let totalCount = 0;
    for (let page = 1; page <= MAX_PAGES; page++) {
      const result = await groupsApi.list({ search, page, pageSize: API_MAX_PAGE_SIZE }, signal);
      items.push(...result.items);
      totalCount = result.totalCount;
      if (result.items.length < API_MAX_PAGE_SIZE || items.length >= totalCount) break;
    }
    return { items, totalCount };
  },

  get: (groupId: string, signal?: AbortSignal) => apiRequest<GroupDetails>(`${base}/${groupId}`, { signal }),

  rename: (groupId: string, name: string) =>
    apiRequest<Group>(`${base}/${groupId}`, { method: 'PATCH', body: { name } }),

  /** Удаляет группу; требует точного текущего названия. */
  remove: (groupId: string, confirmationName: string) =>
    apiRequest<Group>(`${base}/${groupId}`, { method: 'DELETE', body: { confirmationName } }),

  updateSettings: (groupId: string, settings: GroupSettingsPatch) =>
    apiRequest<Group>(`${base}/${groupId}/settings`, { method: 'PATCH', body: settings }),

  requestAdministrationTransfer: (groupId: string, targetUserId: string) =>
    apiRequest<Group>(`${base}/${groupId}/administration-transfer`, {
      method: 'POST',
      body: { targetUserId },
    }),

  acceptAdministrationTransfer: (groupId: string) =>
    apiRequest<Group>(`${base}/${groupId}/administration-transfer/accept`, { method: 'POST' }),

  rejectAdministrationTransfer: (groupId: string) =>
    apiRequest<Group>(`${base}/${groupId}/administration-transfer/reject`, { method: 'POST' }),

  cancelAdministrationTransfer: (groupId: string) =>
    apiRequest<Group>(`${base}/${groupId}/administration-transfer`, { method: 'DELETE' }),

  changeMemberRole: (groupId: string, userId: string, role: GroupRole) =>
    apiRequest<GroupMembership>(`${base}/${groupId}/members/${userId}`, { method: 'PATCH', body: { role } }),

  /** Исключение участника либо выход из группы, если `userId` — текущий пользователь. */
  removeMember: (groupId: string, userId: string) =>
    apiRequest<void>(`${base}/${groupId}/members/${userId}`, { method: 'DELETE' }),
};
