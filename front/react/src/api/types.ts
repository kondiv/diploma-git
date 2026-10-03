/**
 * DTO API бэкенда. Повторяют контракты из `DiplomaGit.Application/Contracts`
 * (сериализация System.Text.Json: camelCase, enum — строки).
 */

export type GroupRole = 'Member' | 'Manager' | 'Reviewer';

export type GroupLifecycleStatus = 'Active' | 'Deleting' | 'DeletionFailed';

// ---------- Пользователи ----------

export interface CurrentUser {
  id: string;
  username: string;
  displayName: string;
  email: string | null;
  emailVerified: boolean;
  avatarUrl: string | null;
  createdAtUtc: string;
  updatedAtUtc: string;
}

export interface PublicUser {
  id: string;
  username: string;
  displayName: string;
  avatarUrl: string | null;
}

export interface UserGroupMembership {
  groupId: string;
  groupName: string;
  isAdmin: boolean;
  role: GroupRole;
}

// ---------- Группы ----------

export interface Group {
  id: string;
  name: string;
  createdByUserId: string;
  adminUserId: string;
  pendingAdminUserId: string | null;
  membersCanViewDocuments: boolean;
  status: GroupLifecycleStatus;
  createdAtUtc: string;
  updatedAtUtc: string;
}

export interface GroupMemberSummary {
  userId: string;
  name: string;
  isAdmin: boolean;
  role: GroupRole;
}

export interface GroupDetails extends Group {
  members: GroupMemberSummary[];
}

export interface GroupSummary extends Omit<Group, 'pendingAdminUserId'> {
  membersCount: number;
}

export interface GroupList {
  items: GroupSummary[];
  page: number;
  pageSize: number;
  totalCount: number;
}

export interface GroupMembership {
  id: string;
  groupId: string;
  userId: string;
  name: string;
  isAdmin: boolean;
  role: GroupRole;
}

/** Ограничения домена, продублированные для подсказок в интерфейсе. Сервер проверяет их сам. */
export const GROUP_NAME_MAX_LENGTH = 200;
export const GROUP_MAX_MEMBERS = 5;
export const DISPLAY_NAME_MAX_LENGTH = 200;
export const AVATAR_MAX_BYTES = 5 * 1024 * 1024;
export const AVATAR_CONTENT_TYPES = ['image/jpeg', 'image/png', 'image/webp'] as const;
