import { config } from '../config';

/** Тело ответа об ошибке (RFC 9457 ProblemDetails / ValidationProblemDetails ASP.NET Core). */
interface ProblemDetails {
  title?: string;
  detail?: string;
  status?: number;
  errors?: Record<string, string[]>;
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

const STATUS_MESSAGES: Record<number, string> = {
  400: 'Проверьте введённые данные.',
  401: 'Сессия истекла — войдите снова.',
  403: 'Недостаточно прав для этого действия.',
  404: 'Не найдено или нет доступа.',
  409: 'Действие конфликтует с текущим состоянием.',
  429: 'Слишком много запросов — повторите через пару секунд.',
};

// Gateway ограничивает частоту запросов (RATE_LIMIT_RPS); один повтор сглаживает кратковременные всплески.
const RATE_LIMIT_RETRY_DELAY_MS = 1200;

async function toApiError(response: Response): Promise<ApiError> {
  let problem: ProblemDetails = {};
  try {
    problem = (await response.json()) as ProblemDetails;
  } catch {
    // Тело может быть пустым или не JSON (например, ответ gateway).
  }

  const fieldErrors = problem.errors ?? {};
  const firstFieldError = Object.values(fieldErrors).flat()[0];
  // Бэкенд кладёт в `detail` готовое русское сообщение доменной ошибки.
  const message =
    firstFieldError ??
    problem.detail ??
    STATUS_MESSAGES[response.status] ??
    `Ошибка сервера (${response.status}).`;

  return new ApiError(response.status, message, problem.title, fieldErrors);
}

interface RequestOptions {
  method?: string;
  body?: unknown;
  query?: Record<string, string | number | undefined>;
  signal?: AbortSignal;
}

function buildUrl(path: string, query?: RequestOptions['query']) {
  const url = new URL(`${config.apiBaseUrl}${path}`, window.location.origin);
  for (const [key, value] of Object.entries(query ?? {})) {
    if (value !== undefined && value !== '') url.searchParams.set(key, String(value));
  }
  return url.toString();
}

async function send(path: string, options: RequestOptions, retried = false): Promise<Response> {
  const token = await getAccessToken();
  const headers: Record<string, string> = { Accept: 'application/json' };
  if (token) headers.Authorization = `Bearer ${token}`;

  let body: BodyInit | undefined;
  if (options.body instanceof FormData) {
    body = options.body;
  } else if (options.body !== undefined) {
    headers['Content-Type'] = 'application/json';
    body = JSON.stringify(options.body);
  }

  const response = await fetch(buildUrl(path, options.query), {
    method: options.method ?? 'GET',
    headers,
    body,
    signal: options.signal,
  });

  if (response.status === 429 && !retried) {
    await new Promise((resolve) => setTimeout(resolve, RATE_LIMIT_RETRY_DELAY_MS));
    return send(path, options, true);
  }

  if (response.status === 401) onUnauthorized();
  if (!response.ok) throw await toApiError(response);
  return response;
}

/** Запрос к API с JSON-ответом. Для 204 возвращает `undefined`. */
export async function apiRequest<T>(path: string, options: RequestOptions = {}): Promise<T> {
  const response = await send(path, options);
  if (response.status === 204) return undefined as T;
  return (await response.json()) as T;
}

/** Запрос бинарного содержимого (аватар): ответ требует авторизации, поэтому `<img src>` напрямую не подходит. */
export async function apiBlob(path: string, signal?: AbortSignal): Promise<Blob> {
  const response = await send(path, { signal });
  return response.blob();
}

/** Сообщение для показа пользователю из любой ошибки. */
export function errorMessage(error: unknown): string {
  if (error instanceof ApiError) return error.message;
  if (error instanceof TypeError) return 'Сервер недоступен. Проверьте подключение.';
  if (error instanceof Error) return error.message;
  return 'Что-то пошло не так.';
}
