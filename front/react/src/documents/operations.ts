import { documentEditorApi } from '../api/documentEditor';
import { documentsApi, type DocumentListItem } from '../api/documents';
import type { GroupRole, UserGroupMembership } from '../api/types';
import { usersApi } from '../api/users';

/** Документ в кабинете: метаданные списка и что о нём известно без загрузки содержимого. */
export interface DocumentEntry {
  item: DocumentListItem;
  /** Создан текущим пользователем. */
  own: boolean;
  groupName: string | null;
  groupRole: GroupRole | 'admin' | null;
}

/** Управляет чужой групповой работой (переименование, удаление) только администратор группы и Manager. */
export function canManageEntry(entry: DocumentEntry) {
  return entry.own || entry.groupRole === 'admin' || entry.groupRole === 'Manager';
}

/**
 * Личные и групповые документы пользователя: созданные им (`GET /documents`) и доступные
 * в группах (`GET /groups/{id}/documents`). Группы запрашиваются последовательно: gateway
 * ограничивает частоту запросов.
 */
export async function loadDocumentEntries(userId: string, signal?: AbortSignal) {
  const memberships = await usersApi.getGroups(userId, signal);
  const created = await documentsApi.listCreated(signal);
  const byId = new Map<string, DocumentEntry>();
  const membershipOf = (groupId: string | null): UserGroupMembership | undefined =>
    memberships.find((membership) => membership.groupId === groupId);
  const roleOf = (groupId: string | null) => {
    const membership = membershipOf(groupId);
    return membership ? (membership.isAdmin ? 'admin' : membership.role) : null;
  };

  for (const item of created) {
    byId.set(item.id, {
      item,
      own: true,
      groupName: membershipOf(item.groupId)?.groupName ?? null,
      groupRole: roleOf(item.groupId),
    });
  }
  for (const membership of memberships) {
    const documents = await documentsApi.listForGroup(membership.groupId, signal);
    for (const item of documents) {
      if (byId.has(item.id)) continue;
      byId.set(item.id, { item, own: false, groupName: membership.groupName, groupRole: roleOf(item.groupId) });
    }
  }

  const entries = [...byId.values()].sort((a, b) => b.item.updatedAtUtc.localeCompare(a.item.updatedAtUtc));
  return { entries, memberships };
}

/** Переименование: API принимает название только вместе с содержимым, поэтому текущее содержимое сохраняется как есть. */
export async function renameDocument(documentId: string, title: string) {
  const details = await documentsApi.get(documentId);
  await documentEditorApi.edit(documentId, details.commitSha, { action: 'Rename', text: title });
}

export function deleteDocument(item: Pick<DocumentListItem, 'id' | 'groupId'>) {
  return item.groupId ? documentsApi.removeFromGroup(item.groupId, item.id) : documentsApi.remove(item.id);
}
