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
  avatarUrl: string | null;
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

// ---------- Приглашения ----------

export type InvitationStatus = 'Pending' | 'Accepted' | 'Rejected' | 'Cancelled' | 'Expired';

export interface Invitation {
  id: string;
  groupId: string;
  email: string;
  recipientUserId: string | null;
  status: InvitationStatus;
  /** Срок в днях (1–30); `null` — бессрочное приглашение. */
  lifetime: number | null;
  createdAtUtc: string;
  updatedAtUtc: string;
  expiresAtUtc: string | null;
  /** Адресная ссылка на frontend-маршрут `/invitations/{id}`. */
  invitationUrl: string;
}

// ---------- Уведомления ----------

/** Тип записи журнала; сейчас backend создаёт только `GroupInvitation`. */
export type NotificationType = 'GroupInvitation' | (string & {});

export interface AppNotification {
  id: string;
  type: NotificationType;
  /** Идентификатор связанного ресурса: для `GroupInvitation` — ID приглашения. */
  referenceId: string;
  title: string;
  createdAtUtc: string;
  updatedAtUtc: string;
  readAtUtc: string | null;
}

export interface NotificationList {
  items: AppNotification[];
  page: number;
  pageSize: number;
  totalCount: number;
  unreadCount: number;
}

/** Ограничения домена, продублированные для подсказок в интерфейсе. Сервер проверяет их сам. */
export const GROUP_NAME_MAX_LENGTH = 200;
/** Максимальный размер страницы в списках API. */
export const API_MAX_PAGE_SIZE = 100;
export const INVITATION_LIFETIME_MIN_DAYS = 1;
export const INVITATION_LIFETIME_MAX_DAYS = 30;
export const INVITATION_LIFETIME_DEFAULT_DAYS = 3;
export const DISPLAY_NAME_MAX_LENGTH = 200;
export const AVATAR_MAX_BYTES = 5 * 1024 * 1024;
export const AVATAR_CONTENT_TYPES = ['image/jpeg', 'image/png', 'image/webp'] as const;
