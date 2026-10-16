import { config } from '../config';

/** Тело ответа об ошибке (RFC 9457 ProblemDetails / ValidationProblemDetails ASP.NET Core). */
interface ProblemDetails {
  title?: string;
  detail?: string;
  status?: number;
  errors?: Record<string, string[]>;
}

/** Ошибка gateway: `{ "error": "..." }` (проверка JWT, маршрут, лимит частоты, недоступный backend). */
interface GatewayError {
  error?: string;
}

/** Ошибка API с понятным пользователю сообщением. */
export class ApiError extends Error {
  readonly status: number;
  /** Код ошибки бэкенда, например `Groups.Forbidden`. */
  readonly code: string | undefined;
  /** Ошибки валидации по полям. */
  readonly fieldErrors: Record<string, string[]>;

  constructor(status: number, message: string, code?: string, fieldErrors: Record<string, string[]> = {}) {
    super(message);
    this.name = 'ApiError';
    this.status = status;
    this.code = code;
    this.fieldErrors = fieldErrors;
  }
}

type TokenProvider = () => Promise<string | null>;

let getAccessToken: TokenProvider = async () => null;
let onUnauthorized: () => void = () => {};

/** Подключает источник access token и реакцию на 401. Вызывается из AuthProvider. */
export function configureApiAuth(tokenProvider: TokenProvider, unauthorizedHandler: () => void) {
  getAccessToken = tokenProvider;
  onUnauthorized = unauthorizedHandler;
}

/** Актуальный access token (с продлением при необходимости) для соединений вне `fetch`, например WebSocket. */
export function currentAccessToken() {
  return getAccessToken();
}

const sessionResetHandlers = new Set<() => void>();

/**
 * Регистрирует очистку данных, привязанных к пользователю (кэши, blob-URL).
 * Вызывается при выходе, отзыве сессии и смене пользователя. Возвращает отписку.
 */
export function onApiSessionReset(handler: () => void): () => void {
  sessionResetHandlers.add(handler);
  return () => sessionResetHandlers.delete(handler);
}

/** Сбрасывает все кэши прежнего пользователя. */
export function resetApiSession() {
  for (const handler of sessionResetHandlers) handler();
}

const STATUS_MESSAGES: Record<number, string> = {
  400: 'Проверьте введённые данные.',
  401: 'Сессия истекла — войдите снова.',
  403: 'Недостаточно прав для этого действия.',
  404: 'Не найдено или нет доступа.',
  405: 'Действие недоступно.',
  409: 'Действие конфликтует с текущим состоянием — обновите страницу.',
  413: 'Файл слишком большой.',
  415: 'Неподдерживаемый формат файла.',
  429: 'Слишком много запросов — повторите через пару секунд.',
  500: 'Внутренняя ошибка сервера. Повторите позже.',
  502: 'Сервер временно недоступен. Повторите позже.',
  503: 'Сервер временно недоступен. Повторите позже.',
  504: 'Сервер не ответил вовремя. Повторите позже.',
};

/** Сообщения gateway на английском — переводятся, остальные заменяются сообщением по статусу. */
const GATEWAY_MESSAGES: Record<string, string> = {
  'authentication required': STATUS_MESSAGES[401],
  'upstream service unavailable': STATUS_MESSAGES[502],
  'upstream timeout': STATUS_MESSAGES[504],
  'too many requests, please slow down': STATUS_MESSAGES[429],
};

/**
 * 429 возвращает только rate limiter gateway — до проксирования в backend, поэтому
 * повтор безопасен и для мутаций: исходный запрос не выполнялся.
 */
const RATE_LIMIT_DEFAULT_DELAY_MS = 1200;
const RATE_LIMIT_MAX_DELAY_MS = 10_000;

const TRANSIENT_STATUSES = new Set([500, 502, 503]);
const TRANSIENT_RETRY_DELAY_MS = 400;

function retryDelay(response: Response): number {
  const header = response.headers.get('Retry-After');
  if (!header) return RATE_LIMIT_DEFAULT_DELAY_MS;
  const seconds = Number(header);
  const delay = Number.isFinite(seconds) ? seconds * 1000 : Date.parse(header) - Date.now();
  if (!Number.isFinite(delay)) return RATE_LIMIT_DEFAULT_DELAY_MS;
  return Math.min(Math.max(delay, 300), RATE_LIMIT_MAX_DELAY_MS);
}

function abortError() {
  return new DOMException('Запрос отменён.', 'AbortError');
}

/** Пауза, которую прерывает отмена запроса: отменённый запрос не ждёт и не повторяется. */
function wait(ms: number, signal?: AbortSignal) {
  return new Promise<void>((resolve, reject) => {
    if (signal?.aborted) {
      reject(abortError());
      return;
    }
    const timer = setTimeout(() => {
      signal?.removeEventListener('abort', onAbort);
      resolve();
    }, ms);
    const onAbort = () => {
      clearTimeout(timer);
      reject(abortError());
    };
    signal?.addEventListener('abort', onAbort, { once: true });
  });
}

function parseBody(text: string): unknown {
  if (!text) return undefined;
  try {
    return JSON.parse(text);
  } catch {
    return undefined;
  }
}

async function toApiError(response: Response): Promise<ApiError> {
  let text = '';
  try {
    text = await response.text();
  } catch {
    // Тело недоступно — останется сообщение по статусу.
  }
  const body = parseBody(text);
  const fallback = STATUS_MESSAGES[response.status] ?? `Ошибка сервера (${response.status}).`;

  if (body && typeof body === 'object' && 'error' in body) {
    const gatewayMessage = (body as GatewayError).error;
    return new ApiError(response.status, (gatewayMessage && GATEWAY_MESSAGES[gatewayMessage]) ?? fallback);
  }

  const problem = (body && typeof body === 'object' ? body : {}) as ProblemDetails;
  const fieldErrors = problem.errors ?? {};
  const firstFieldError = Object.values(fieldErrors).flat()[0];
  // Код доменной ошибки бэкенда имеет вид `Area.Reason`; в `detail` у него готовое русское сообщение.
  const code = problem.title && /^[A-Za-z]+\.[A-Za-z.]+$/.test(problem.title) ? problem.title : undefined;
  // Необработанные 5xx могут содержать технические подробности — показываем их только для доменной ошибки.
  const detail = response.status < 500 || code ? problem.detail : undefined;

  return new ApiError(response.status, firstFieldError ?? detail ?? fallback, code, fieldErrors);
}

export interface RequestOptions {
  method?: string;
  body?: unknown;
  query?: Record<string, string | number | boolean | undefined | null>;
  signal?: AbortSignal;
}

/** Origin, которому разрешено передавать access token: gateway (или тот же origin через прокси). */
function apiOrigin() {
  return new URL(config.apiBaseUrl || '/', window.location.origin).origin;
}

/**
 * Строит адрес запроса. Принимает путь `/api/...` или абсолютный адрес из ответа API.
 * Абсолютный адрес чужого origin (например, внутреннего backend) отклоняется:
 * токен уходит только в gateway.
 */
export function buildApiUrl(path: string, query?: RequestOptions['query']) {
  const absolute = /^[a-z][a-z\d+.-]*:/i.test(path) || path.startsWith('//');
  const url = absolute ? new URL(path) : new URL(`${config.apiBaseUrl}${path}`, window.location.origin);
  if (url.origin !== apiOrigin() || !url.pathname.startsWith('/api/')) {
    throw new ApiError(0, 'Адрес ресурса не относится к API приложения.');
  }
  for (const [key, value] of Object.entries(query ?? {})) {
    if (value !== undefined && value !== null && value !== '') url.searchParams.set(key, String(value));
  }
  return url.toString();
}

async function send(path: string, options: RequestOptions, accept: string, retried = false): Promise<Response> {
  const url = buildApiUrl(path, options.query);
  const token = await getAccessToken();
  if (options.signal?.aborted) throw abortError();

  const headers: Record<string, string> = { Accept: accept };
  if (token) headers.Authorization = `Bearer ${token}`;

  let body: BodyInit | undefined;
  if (options.body instanceof FormData) {
    body = options.body;
  } else if (options.body !== undefined) {
    headers['Content-Type'] = 'application/json';
    body = JSON.stringify(options.body);
  }

  const response = await fetch(url, {
    method: options.method ?? 'GET',
    headers,
    body,
    signal: options.signal,
  });

  if (response.status === 429 && !retried) {
    await wait(retryDelay(response), options.signal);
    return send(path, options, accept, true);
  }

  // Чтение (GET) идемпотентно: один повтор сглаживает кратковременный сбой — например, конфликт
  // сериализуемых транзакций backend при параллельной первой привязке приглашений. Мутации не повторяются.
  if (TRANSIENT_STATUSES.has(response.status) && !retried && (options.method ?? 'GET') === 'GET') {
    await wait(TRANSIENT_RETRY_DELAY_MS, options.signal);
    return send(path, options, accept, true);
  }

  if (response.status === 401) onUnauthorized();
  if (!response.ok) throw await toApiError(response);
  return response;
}

/** Запрос к API с JSON-ответом. Для 204 и пустого тела возвращает `undefined`. */
export async function apiRequest<T>(path: string, options: RequestOptions = {}): Promise<T> {
  const response = await send(path, options, 'application/json');
  if (response.status === 204) return undefined as T;
  const text = await response.text();
  if (!text) return undefined as T;
  try {
    return JSON.parse(text) as T;
  } catch {
    throw new ApiError(response.status, 'Сервер вернул ответ в неожиданном формате.');
  }
}

/** Запрос бинарного содержимого (аватар): ответ требует авторизации, поэтому `<img src>` напрямую не подходит. */
export async function apiBlob(path: string, signal?: AbortSignal): Promise<Blob> {
  const response = await send(path, { signal }, '*/*');
  return response.blob();
}

/** Имя файла из `Content-Disposition` (`filename*` по RFC 5987 приоритетнее `filename`). */
function fileNameFrom(header: string | null): string | null {
  if (!header) return null;
  const extended = /filename\*\s*=\s*(?:UTF-8|utf-8)''([^;]+)/.exec(header);
  if (extended) {
    try {
      return decodeURIComponent(extended[1].trim().replace(/^"|"$/g, ''));
    } catch {
      // Некорректное кодирование — пробуем обычное имя.
    }
  }
  const plain = /filename\s*=\s*("?)([^";]+)\1/.exec(header);
  return plain ? plain[2].trim() : null;
}

/** Скачивает файл с сервера и предлагает сохранить его под серверным (или запасным) именем. */
export async function apiDownload(path: string, fallbackName: string, signal?: AbortSignal) {
  const response = await send(path, { signal }, '*/*');
  const blob = await response.blob();
  const name = fileNameFrom(response.headers.get('Content-Disposition')) ?? fallbackName;
  const href = URL.createObjectURL(blob);
  try {
    const link = document.createElement('a');
    link.href = href;
    link.download = name;
    document.body.append(link);
    link.click();
    link.remove();
  } finally {
    // Браузеру нужно время, чтобы начать загрузку по blob-URL.
    setTimeout(() => URL.revokeObjectURL(href), 10_000);
  }
}

/** Отмена запроса: такие ошибки не показываются пользователю. */
export function isAbortError(error: unknown) {
  return error instanceof DOMException && error.name === 'AbortError';
}

/** Сообщение для показа пользователю из любой ошибки. */
export function errorMessage(error: unknown): string {
  if (error instanceof ApiError) return error.message;
  if (isAbortError(error)) return 'Запрос отменён.';
  if (error instanceof TypeError) return 'Сервер недоступен. Проверьте подключение.';
  if (error instanceof Error) return error.message;
  return 'Что-то пошло не так.';
}
