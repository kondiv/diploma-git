import { UserManager, WebStorageStateStore } from 'oidc-client-ts';
import { config } from '../config';

/**
 * OIDC-клиент Keycloak: Authorization Code + PKCE для публичного клиента.
 * Секрет в браузере не хранится; токены живут в sessionStorage вкладки.
 */
export const userManager = new UserManager({
  authority: config.oidcAuthority,
  client_id: config.oidcClientId,
  redirect_uri: `${window.location.origin}/auth/callback`,
  post_logout_redirect_uri: `${window.location.origin}/`,
  response_type: 'code',
  scope: 'openid profile email',
  // Продлевает access token по refresh token до истечения срока.
  automaticSilentRenew: true,
  userStore: new WebStorageStateStore({ store: window.sessionStorage }),
});

/** Состояние, которое переносится через редирект на Keycloak и обратно. */
export interface SigninState {
  returnTo: string;
}
