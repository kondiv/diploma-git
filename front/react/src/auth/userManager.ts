import { UserManager, WebStorageStateStore, type UserManagerSettings } from 'oidc-client-ts';
import { config } from '../config';

/** Настройки OIDC-клиента: общие для входа и регистрации, чтобы callback обработал оба сценария. */
const settings: UserManagerSettings = {
  authority: config.oidcAuthority,
  client_id: config.oidcClientId,
  redirect_uri: `${window.location.origin}/auth/callback`,
  post_logout_redirect_uri: `${window.location.origin}/`,
  response_type: 'code',
  scope: 'openid profile email',
  // Продлевает access token по refresh token до истечения срока.
  automaticSilentRenew: true,
  userStore: new WebStorageStateStore({ store: window.sessionStorage }),
};

/**
 * OIDC-клиент Keycloak: Authorization Code + PKCE для публичного клиента.
 * Секрет в браузере не хранится; токены живут в sessionStorage вкладки.
 */
export const userManager = new UserManager(settings);

/** Состояние, которое переносится через редирект на Keycloak и обратно. */
export interface SigninState {
  returnTo: string;
}

/** Только внутренний путь приложения: адрес возврата не должен превращаться в открытый редирект. */
export function safeReturnTo(value: string | null | undefined, fallback = '/app') {
  return value?.startsWith('/') && !value.startsWith('//') && !value.startsWith('/\\') ? value : fallback;
}

/**
 * Открывает форму регистрации Keycloak (`…/protocol/openid-connect/registrations`) тем же
 * Authorization Code + PKCE, что и вход: после регистрации пользователь сразу возвращается вошедшим.
 * Keycloak 25 не поддерживает `prompt=create`, поэтому подменяется только endpoint авторизации;
 * state и PKCE хранятся в общем хранилище, и `/auth/callback` обрабатывает ответ как обычный вход.
 */
export async function registrationRedirect(state: SigninState) {
  const metadata = await userManager.metadataService.getMetadata();
  const authorization = metadata.authorization_endpoint;
  if (!authorization) throw new Error('Keycloak не сообщил адрес авторизации.');
  const registration = new UserManager({
    ...settings,
    automaticSilentRenew: false,
    metadata: { ...metadata, authorization_endpoint: authorization.replace(/\/auth$/, '/registrations') },
  });
  await registration.signinRedirect({ state });
}
