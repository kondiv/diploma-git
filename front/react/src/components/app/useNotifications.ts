import { useCallback, useEffect, useRef, useState } from 'react';
import { errorMessage } from '../../api/client';
import { notificationsApi } from '../../api/notifications';
import { connectNotificationsHub, type HubStatus } from '../../api/notificationsHub';
import type { AppNotification } from '../../api/types';

// Первая страница журнала; колокольчик показывает последние записи, счётчик — все непрочитанные.
const PAGE_SIZE = 20;
// Сколько ждать хаб, прежде чем загрузить журнал по HTTP.
const HUB_FALLBACK_MS = 2000;

interface NotificationsState {
  items: AppNotification[];
  unreadCount: number;
  loaded: boolean;
  error: string | null;
}

/** Порядок журнала: новые и обновлённые сверху. */
function byUpdated(a: AppNotification, b: AppNotification) {
  return b.updatedAtUtc.localeCompare(a.updatedAtUtc) || b.createdAtUtc.localeCompare(a.createdAtUtc);
}

/**
 * Объединяет запись с журналом. Повтор или устаревшая версия события (тот же Id и не более новое
 * `UpdatedAtUtc`) игнорируется, а счётчик непрочитанных меняется только при смене состояния прочтения.
 */
function merge(state: NotificationsState, incoming: AppNotification): NotificationsState {
  const existing = state.items.find((item) => item.id === incoming.id);
  if (existing && existing.updatedAtUtc >= incoming.updatedAtUtc && existing.readAtUtc === incoming.readAtUtc) {
    return state;
  }
  if (existing && existing.updatedAtUtc > incoming.updatedAtUtc) return state;

  const wasUnread = existing ? existing.readAtUtc === null : false;
  const isUnread = incoming.readAtUtc === null;
  // Неизвестная запись могла быть за пределами первой страницы, поэтому прочтение такой записи
  // счётчик не уменьшает: его поправит следующая загрузка журнала.
  const delta = existing ? Number(isUnread) - Number(wasUnread) : isUnread ? 1 : 0;

  return {
    ...state,
    items: [incoming, ...state.items.filter((item) => item.id !== incoming.id)].sort(byUpdated).slice(0, PAGE_SIZE),
    unreadCount: Math.max(0, state.unreadCount + delta),
  };
}

/** Журнал уведомлений с сервера и онлайн-обновления через SignalR. Прочтение хранится на сервере. */
export function useNotifications() {
  const [state, setState] = useState<NotificationsState>({ items: [], unreadCount: 0, loaded: false, error: null });
  const [hubStatus, setHubStatus] = useState<HubStatus>('connecting');
  const loadController = useRef<AbortController | null>(null);

  const load = useCallback(async () => {
    loadController.current?.abort();
    const controller = new AbortController();
    loadController.current = controller;
    try {
      const page = await notificationsApi.list({ page: 1, pageSize: PAGE_SIZE }, controller.signal);
      if (controller.signal.aborted) return;
      setState({ items: [...page.items].sort(byUpdated), unreadCount: page.unreadCount, loaded: true, error: null });
    } catch (reason) {
      if (!controller.signal.aborted) setState((previous) => ({ ...previous, error: errorMessage(reason) }));
    }
  }, []);

  useEffect(() => {
    // Журнал загружается при каждом (пере)подключении к хабу: так восстанавливаются события,
    // пропущенные офлайн или до установки соединения. Если WebSocket недоступен, журнал
    // всё равно загружается по HTTP — без параллельного дубля, который отменял бы первый запрос.
    let connected = false;
    const fallback = window.setTimeout(() => {
      if (!connected) void load();
    }, HUB_FALLBACK_MS);
    const stop = connectNotificationsHub({
      onConnected: () => {
        connected = true;
        void load();
      },
      onNotification: (notification) => setState((previous) => merge(previous, notification)),
      onStatus: setHubStatus,
    });
    return () => {
      window.clearTimeout(fallback);
      stop();
      loadController.current?.abort();
    };
  }, [load]);

  const markRead = useCallback(async (notification: AppNotification) => {
    if (notification.readAtUtc) return;
    const updated = await notificationsApi.markRead(notification.id);
    setState((previous) => merge(previous, updated));
  }, []);

  /**
   * Bulk-операции в API нет: отмечаем загруженные непрочитанные записи по одной и последовательно
   * (gateway ограничивает частоту запросов). Прочтение не снимается только на клиенте.
   */
  const markLoadedRead = useCallback(async () => {
    const unread = state.items.filter((item) => item.readAtUtc === null);
    for (const notification of unread) {
      const updated = await notificationsApi.markRead(notification.id);
      setState((previous) => merge(previous, updated));
    }
  }, [state.items]);

  const loadedUnread = state.items.filter((item) => item.readAtUtc === null).length;

  return {
    ...state,
    hubStatus,
    loadedUnread,
    reload: load,
    markRead,
    markLoadedRead,
  };
}
