import { buildApiUrl, currentAccessToken } from './client';
import { NOTIFICATION_CHANGED_EVENT, NOTIFICATIONS_HUB_PATH } from './notifications';
import type { AppNotification } from './types';
import { receiveStateChange, restoreStateAfterConnect, type StateChangedEvent } from './stateSync';

/**
 * Минимальный клиент SignalR JSON Hub Protocol поверх WebSocket.
 *
 * Хаб backend разрешает только транспорт WebSocket; события `NotificationChanged` и
 * `StateChanged` не требуют вызовов сервера, поэтому negotiate пропускается (как `skipNegotiation` в официальном
 * клиенте) и отдельная зависимость не нужна. Протокол: JSON-сообщения, разделённые 0x1E;
 * рукопожатие `{"protocol":"json","version":1}`; type 1 — вызов, 6 — ping, 7 — закрытие.
 *
 * Браузерный WebSocket не позволяет передать заголовок Authorization, поэтому access token
 * идёт в query `access_token` только на этот путь: gateway проверяет его и убирает из адреса.
 */

const RECORD_SEPARATOR = '\u001e';
const HANDSHAKE = JSON.stringify({ protocol: 'json', version: 1 }) + RECORD_SEPARATOR;
const PING = JSON.stringify({ type: 6 }) + RECORD_SEPARATOR;
// Интервалы по умолчанию SignalR: сервер ждёт сообщение клиента не дольше 30 с.
const KEEP_ALIVE_MS = 15_000;
const SERVER_TIMEOUT_MS = 30_000;
const RECONNECT_DELAYS_MS = [0, 2_000, 5_000, 10_000, 30_000];

export type HubStatus = 'connecting' | 'connected' | 'reconnecting' | 'disconnected';

interface HubMessage {
  type: number;
  target?: string;
  arguments?: unknown[];
  error?: string;
  allowReconnect?: boolean;
}

interface HubHandlers {
  onNotification: (notification: AppNotification) => void;
  /** Соединение установлено или восстановлено: пропущенные события нужно дочитать из HTTP-журнала. */
  onConnected: () => void;
  onStatus?: (status: HubStatus) => void;
}

function hubUrl(token: string) {
  const url = new URL(buildApiUrl(NOTIFICATIONS_HUB_PATH));
  url.protocol = url.protocol === 'https:' ? 'wss:' : 'ws:';
  url.searchParams.set('access_token', token);
  return url.toString();
}

/** Подключается к хабу уведомлений и переподключается с паузами. Возвращает функцию остановки. */
export function connectNotificationsHub(handlers: HubHandlers): () => void {
  let socket: WebSocket | null = null;
  let stopped = false;
  let attempt = 0;
  let reconnectTimer: ReturnType<typeof setTimeout> | undefined;
  let pingTimer: ReturnType<typeof setInterval> | undefined;
  let serverTimer: ReturnType<typeof setTimeout> | undefined;

  const clearTimers = () => {
    clearTimeout(reconnectTimer);
    clearInterval(pingTimer);
    clearTimeout(serverTimer);
  };

  const resetServerTimeout = () => {
    clearTimeout(serverTimer);
    // Сервер шлёт ping каждые 15 с; тишина дольше 30 с — соединение потеряно.
    serverTimer = setTimeout(() => socket?.close(4000, 'server timeout'), SERVER_TIMEOUT_MS);
  };

  const scheduleReconnect = () => {
    if (stopped) return;
    handlers.onStatus?.('reconnecting');
    const delay = RECONNECT_DELAYS_MS[Math.min(attempt, RECONNECT_DELAYS_MS.length - 1)];
    attempt += 1;
    reconnectTimer = setTimeout(() => void open(), delay);
  };

  const handle = (message: HubMessage) => {
    switch (message.type) {
      case 1:
        if (message.target === 'StateChanged' && message.arguments?.[0]) {
          receiveStateChange(message.arguments[0] as StateChangedEvent);
        }
        if (message.target === NOTIFICATION_CHANGED_EVENT && message.arguments?.[0]) {
          handlers.onNotification(message.arguments[0] as AppNotification);
        }
        break;
      case 7:
        // Сервер закрывает соединение, например, когда истёк срок access token.
        socket?.close(1000, message.error ?? 'closed by server');
        break;
      default:
        // ping (6) и прочие сообщения только продлевают ожидание.
        break;
    }
  };

  const open = async () => {
    if (stopped) return;
    clearTimers();
    handlers.onStatus?.(attempt === 0 ? 'connecting' : 'reconnecting');

    let token: string | null = null;
    try {
      token = await currentAccessToken();
    } catch {
      token = null;
    }
    if (stopped) return;
    if (!token) {
      // Без токена подключаться бессмысленно: сессию восстановит AuthProvider.
      handlers.onStatus?.('disconnected');
      scheduleReconnect();
      return;
    }

    let handshakeDone = false;
    let buffer = '';
    const ws = new WebSocket(hubUrl(token));
    socket = ws;

    ws.onopen = () => {
      ws.send(HANDSHAKE);
      resetServerTimeout();
    };

    ws.onmessage = (event) => {
      if (typeof event.data !== 'string') return;
      resetServerTimeout();
      buffer += event.data;
      const records = buffer.split(RECORD_SEPARATOR);
      buffer = records.pop() ?? '';
      for (const record of records) {
        if (!record) continue;
        let message: HubMessage | Record<string, unknown>;
        try {
          message = JSON.parse(record) as HubMessage;
        } catch {
          continue;
        }
        if (!handshakeDone) {
          if ('error' in message && message.error) {
            ws.close(4001, 'handshake failed');
            return;
          }
          handshakeDone = true;
          attempt = 0;
          pingTimer = setInterval(() => {
            if (ws.readyState === WebSocket.OPEN) ws.send(PING);
          }, KEEP_ALIVE_MS);
          handlers.onStatus?.('connected');
          handlers.onConnected();
          restoreStateAfterConnect();
          continue;
        }
        handle(message as HubMessage);
      }
    };

    ws.onclose = () => {
      if (socket === ws) socket = null;
      clearTimers();
      if (!stopped) scheduleReconnect();
    };
  };

  // Сеть вернулась или вкладку снова открыли — не ждём очередной паузы переподключения.
  const reconnectNow = () => {
    if (stopped || socket) return;
    attempt = 0;
    void open();
  };
  const onVisibility = () => {
    if (document.visibilityState === 'visible') reconnectNow();
  };
  window.addEventListener('online', reconnectNow);
  document.addEventListener('visibilitychange', onVisibility);

  void open();

  return () => {
    stopped = true;
    clearTimers();
    window.removeEventListener('online', reconnectNow);
    document.removeEventListener('visibilitychange', onVisibility);
    socket?.close(1000, 'stopped');
    socket = null;
    handlers.onStatus?.('disconnected');
  };
}
