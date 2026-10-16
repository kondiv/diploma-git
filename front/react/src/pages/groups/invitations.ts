import type { BadgeTone } from '../../components/app/Badge';
import {
  INVITATION_LIFETIME_DEFAULT_DAYS,
  INVITATION_LIFETIME_MAX_DAYS,
  INVITATION_LIFETIME_MIN_DAYS,
  type Invitation,
  type InvitationStatus,
} from '../../api/types';
import { formatDate, plural } from '../../utils/format';

/** Значение срока в `<select>`: число дней или `never` для бессрочного приглашения. */
export type LifetimeValue = `${number}` | 'never';

export const LIFETIME_OPTIONS: { value: LifetimeValue; label: string }[] = [
  ...[1, 3, 7, 14, INVITATION_LIFETIME_MAX_DAYS]
    .filter((days) => days >= INVITATION_LIFETIME_MIN_DAYS && days <= INVITATION_LIFETIME_MAX_DAYS)
    .map((days) => ({
      value: `${days}` as LifetimeValue,
      label: plural(days, ['день', 'дня', 'дней']),
    })),
  { value: 'never', label: 'Бессрочно' },
];

export const DEFAULT_LIFETIME: LifetimeValue = `${INVITATION_LIFETIME_DEFAULT_DAYS}`;

export function lifetimeFromValue(value: LifetimeValue): number | null {
  return value === 'never' ? null : Number(value);
}

export const INVITATION_STATUS_LABELS: Record<InvitationStatus, string> = {
  Pending: 'Ожидает ответа',
  Accepted: 'Принято',
  Rejected: 'Отклонено',
  Cancelled: 'Отменено',
  Expired: 'Истекло',
};

export const INVITATION_STATUS_TONES: Record<InvitationStatus, BadgeTone> = {
  Pending: 'blue',
  Accepted: 'success',
  Rejected: 'neutral',
  Cancelled: 'neutral',
  Expired: 'warning',
};

export function expiryLabel(invitation: Invitation) {
  if (invitation.status !== 'Pending') return null;
  return invitation.expiresAtUtc ? `до ${formatDate(invitation.expiresAtUtc)}` : 'бессрочно';
}

// Достаточно для подсказки; точную проверку адреса выполняет backend.
const EMAIL_PATTERN = /^[^\s@]+@[^\s@]+\.[^\s@]+$/;

export function validateEmail(email: string) {
  const trimmed = email.trim();
  if (!trimmed) return 'Введите email.';
  if (!EMAIL_PATTERN.test(trimmed)) return 'Это не похоже на email.';
  return null;
}
