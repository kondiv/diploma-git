import { apiRequest } from './client';
import type { AppNotification, NotificationList } from './types';

/** `/api/v1/notifications` — личный журнал уведомлений. Прочтение хранится на сервере. */
export const notificationsApi = {
  list: (params: { page?: number; pageSize?: number }, signal?: AbortSignal) =>
    apiRequest<NotificationList>('/api/v1/notifications', { query: params, signal }),

  /** Отмечает уведомление прочитанным; повторный вызов не меняет дату прочтения. */
  markRead: (notificationId: string) =>
    apiRequest<AppNotification>(`/api/v1/notifications/${notificationId}/read`, { method: 'POST' }),
};

/** SignalR-хаб уведомлений (только WebSocket) и имя серверного события. */
export const NOTIFICATIONS_HUB_PATH = '/api/v1/notifications/hub';
export const NOTIFICATION_CHANGED_EVENT = 'NotificationChanged';

/** Адрес, на который ведёт уведомление. */
export function notificationTarget(notification: AppNotification): string | null {
  if (notification.type === 'GroupInvitation') return `/invitations/${notification.referenceId}`;
  return null;
}
