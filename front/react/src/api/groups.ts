import { apiRequest } from './client';
import type { Group, GroupDetails, GroupList, GroupMembership, GroupRole } from './types';

const base = '/api/v1/groups';

/** `/api/v1/groups` — группы, участники, роли и передача администрирования. */
export const groupsApi = {
  create: (name: string) => apiRequest<Group>(base, { method: 'POST', body: { name } }),

  /** Только группы текущего пользователя. */
  list: (params: { search?: string; page?: number; pageSize?: number }, signal?: AbortSignal) =>
    apiRequest<GroupList>(base, { query: params, signal }),

  get: (groupId: string, signal?: AbortSignal) => apiRequest<GroupDetails>(`${base}/${groupId}`, { signal }),

  rename: (groupId: string, name: string) =>
    apiRequest<Group>(`${base}/${groupId}`, { method: 'PATCH', body: { name } }),

  /** Удаляет группу; требует точного текущего названия. */
  remove: (groupId: string, confirmationName: string) =>
    apiRequest<Group>(`${base}/${groupId}`, { method: 'DELETE', body: { confirmationName } }),

  setMemberDocumentVisibility: (groupId: string, membersCanViewDocuments: boolean) =>
    apiRequest<Group>(`${base}/${groupId}/settings/member-document-visibility`, {
      method: 'PATCH',
      body: { membersCanViewDocuments },
    }),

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

  /** Добавляет пользователя с ролью Member. */
  addMember: (groupId: string, userId: string) =>
    apiRequest<GroupMembership>(`${base}/${groupId}/members`, { method: 'POST', body: { userId } }),

  changeMemberRole: (groupId: string, userId: string, role: GroupRole) =>
    apiRequest<GroupMembership>(`${base}/${groupId}/members/${userId}`, { method: 'PATCH', body: { role } }),

  /** Исключение участника либо выход из группы, если `userId` — текущий пользователь. */
  removeMember: (groupId: string, userId: string) =>
    apiRequest<void>(`${base}/${groupId}/members/${userId}`, { method: 'DELETE' }),
};
