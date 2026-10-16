import { documentsApi, type DocumentListItem } from '../api/documents';
import type { GroupRole } from '../api/types';
import { usersApi } from '../api/users';

/**
 * Что интерфейс знает о документе до загрузки содержимого.
 *
 * «Свой» документ — созданный текущим пользователем (`CreatedByUserId`, список `GET /documents`),
 * личный или групповой. Членство, роль Manager и `AdminUserId` группы не делают чужой документ своим.
 */
export interface DocumentAccess {
  item: DocumentListItem | null;
  own: boolean;
  groupId: string | null;
  groupName: string | null;
  /** Роль в группе документа; `admin` — текущий администратор группы. */
  groupRole: GroupRole | 'admin' | null;
  /**
   * Можно ли изменять: `true`/`false` по правилам группы, `null` — неизвестно заранее
   * (личный документ с персональным доступом); окончательно решает сервер (403).
   */
  canEdit: boolean | null;
}

/**
 * Определяет принадлежность и права без загрузки содержимого документа.
 * Запросы последовательны: gateway ограничивает частоту.
 */
export async function resolveDocumentAccess(
  documentId: string,
  userId: string,
  signal?: AbortSignal,
): Promise<DocumentAccess> {
  const memberships = await usersApi.getGroups(userId, signal);
  const groupName = (groupId: string | null) =>
    memberships.find((membership) => membership.groupId === groupId)?.groupName ?? null;
  const roleIn = (groupId: string | null) => {
    const membership = memberships.find((item) => item.groupId === groupId);
    if (!membership) return null;
    return membership.isAdmin ? 'admin' : membership.role;
  };

  const created = await documentsApi.listCreated(signal);
  const own = created.find((item) => item.id === documentId);
  if (own) {
    return {
      item: own,
      own: true,
      groupId: own.groupId,
      groupName: groupName(own.groupId),
      groupRole: roleIn(own.groupId),
      canEdit: true,
    };
  }

  for (const membership of memberships) {
    const documents = await documentsApi.listForGroup(membership.groupId, signal);
    const found = documents.find((item) => item.id === documentId);
    if (found) {
      const role = roleIn(found.groupId);
      return {
        item: found,
        own: false,
        groupId: found.groupId,
        groupName: membership.groupName,
        groupRole: role,
        // Чужую групповую работу изменяют текущий администратор и Manager; Reviewer и Member — только читают.
        canEdit: role === 'admin' || role === 'Manager',
      };
    }
  }

  return { item: null, own: false, groupId: null, groupName: null, groupRole: null, canEdit: null };
}

/**
 * Ограничение интерфейса для глобального realm role `admin` (#116): содержимое чужих документов
 * не загружается и не показывается. Серверный доступ admin это правило не меняет.
 */
export function contentHiddenForGlobalAdmin(isGlobalAdmin: boolean, access: Pick<DocumentAccess, 'own'>) {
  return isGlobalAdmin && !access.own;
}
