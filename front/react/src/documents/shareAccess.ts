import type { DocumentAccessLevel, DocumentUserAccess } from '../api/documents';

export const ACCESS_LEVELS: DocumentAccessLevel[] = ['View', 'Comment', 'Edit', 'ManageGit'];

export const ACCESS_LEVEL_LABELS: Record<DocumentAccessLevel, string> = {
  View: 'Просмотр',
  Comment: 'Комментирование',
  Edit: 'Редактирование',
  ManageGit: 'Ветки и версии',
};

/** Старший из выданных уровней: признаки на сервере хранятся отдельно, но выдаются ссылками по возрастанию. */
export function highestAccess(user: DocumentUserAccess): DocumentAccessLevel | null {
  if (user.canManageGit) return 'ManageGit';
  if (user.canEdit) return 'Edit';
  if (user.canComment) return 'Comment';
  return user.canView ? 'View' : null;
}
