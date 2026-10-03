import type { BadgeTone } from '../../components/app/Badge';
import type { GroupLifecycleStatus, GroupRole } from '../../api/types';

export const ROLE_LABELS: Record<GroupRole, string> = {
  Member: 'Участник',
  Reviewer: 'Проверяющий',
  Manager: 'Руководитель',
};

export const ROLE_DESCRIPTIONS: Record<GroupRole, string> = {
  Member: 'Видит свои работы и, если разрешено, читает работы других.',
  Reviewer: 'Видит все работы группы, комментирует и отмечает проверку.',
  Manager: 'Управляет группой и работами участников. В группе не больше одного.',
};

export const ROLE_TONES: Record<GroupRole, BadgeTone> = {
  Member: 'neutral',
  Reviewer: 'blue',
  Manager: 'violet',
};

export const STATUS_LABELS: Record<GroupLifecycleStatus, string | null> = {
  Active: null,
  Deleting: 'Удаляется',
  DeletionFailed: 'Ошибка удаления',
};
