/**
 * Настройки окружения. Значения подставляются Vite при сборке из переменных `VITE_*`
 * (см. `.env.example`); по умолчанию — локальный стенд из `compose.yaml`.
 */
export const config = {
  /** Issuer realm Keycloak. */
  oidcAuthority: import.meta.env.VITE_OIDC_AUTHORITY ?? 'http://localhost:8081/realms/myrealm',
  /** Публичный клиент Keycloak для SPA (Authorization Code + PKCE, без секрета). */
  oidcClientId: import.meta.env.VITE_OIDC_CLIENT_ID ?? 'diplomagit-frontend',
  /**
   * Базовый адрес API Gateway. Пустая строка — тот же origin: запросы `/api` проксирует
   * Vite dev-сервер или nginx, поэтому CORS не нужен.
   */
  apiBaseUrl: import.meta.env.VITE_API_BASE_URL ?? '',
} as const;
