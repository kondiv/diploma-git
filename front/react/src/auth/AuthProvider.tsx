import { useCallback, useEffect, useMemo, useRef, useState, type ReactNode } from 'react';
import type { User } from 'oidc-client-ts';
import { configureApiAuth, resetApiSession } from '../api/client';
import { AuthContext, type AuthStatus } from './authContext';
import { registrationRedirect, userManager, type SigninState } from './userManager';

interface AuthProviderProps {
  children: ReactNode;
}

/** Получает новый access token по refresh token без редиректа; `null` — сессию нужно начать заново. */
async function renewSilently(): Promise<User | null> {
  try {
    return await userManager.signinSilent();
  } catch {
    return null;
  }
}

/** Realm roles из payload access token Keycloak (`realm_access.roles`). Подпись здесь не проверяется. */
function realmRoles(user: User | null): string[] {
  const payload = user?.access_token.split('.')[1];
  if (!payload) return [];
  try {
    const json = atob(payload.replace(/-/g, '+').replace(/_/g, '/'));
    const bytes = Uint8Array.from(json, (char) => char.charCodeAt(0));
    const claims = JSON.parse(new TextDecoder().decode(bytes)) as { realm_access?: { roles?: unknown } };
    const roles = claims.realm_access?.roles;
    return Array.isArray(roles) ? roles.filter((role): role is string => typeof role === 'string') : [];
  } catch {
    return [];
  }
}

/** Хранит состояние входа и передаёт access token в API-клиент. */
export function AuthProvider({ children }: AuthProviderProps) {
  const [status, setStatus] = useState<AuthStatus>('loading');
  const [isGlobalAdmin, setIsGlobalAdmin] = useState(false);
  // Идентичность текущей сессии: при смене пользователя сбрасываются кэши прежнего.
  const subjectRef = useRef<string | null>(null);

  const login = useCallback(async (returnTo?: string) => {
    const state: SigninState = {
      returnTo: returnTo ?? `${window.location.pathname}${window.location.search}`,
    };
    // Ошибку (например, недоступный Keycloak) обрабатывает вызывающий код.
    await userManager.signinRedirect({ state });
  }, []);

  const register = useCallback(async (returnTo?: string) => {
    await registrationRedirect({ returnTo: returnTo ?? '/app' });
  }, []);

  // Выход уже начат: удаление пользователя внутри signoutRedirect не должно запускать новый вход.
  const signingOutRef = useRef(false);

  const logout = useCallback(async () => {
    // Сначала переводим приложение в «выходим»: иначе RequireAuth увидит анонимную сессию и запустит
    // signinRedirect параллельно с переходом на logout Keycloak. Если вход успевал перехватить
    // навигацию, живая SSO-сессия Keycloak сразу возвращала пользователя обратно.
    signingOutRef.current = true;
    setStatus('signingOut');
    resetApiSession();
    try {
      await userManager.signoutRedirect();
    } catch {
      // Keycloak недоступен — забываем локальную сессию и уходим на публичную страницу.
      await userManager.removeUser();
      window.location.assign('/');
    }
  }, []);

  const refresh = useCallback(async () => Boolean(await renewSilently()), []);

  useEffect(() => {
    let cancelled = false;

    const remember = (user: User) => {
      if (subjectRef.current && subjectRef.current !== user.profile.sub) resetApiSession();
      subjectRef.current = user.profile.sub;
      setIsGlobalAdmin(realmRoles(user).includes('admin'));
    };

    const restore = async () => {
      let user = await userManager.getUser();
      if (user?.expired) {
        // Вкладка была неактивна дольше срока access token — пробуем продлить без повторного входа.
        user = user.refresh_token ? await renewSilently() : null;
        if (!user) await userManager.removeUser();
      }
      return user;
    };

    restore()
      .then((user) => {
        if (cancelled) return;
        if (user) remember(user);
        setStatus(user ? 'authenticated' : 'anonymous');
      })
      .catch(() => {
        if (!cancelled) setStatus('anonymous');
      });

    const handleLoaded = (user: User) => {
      remember(user);
      setStatus('authenticated');
    };
    const handleUnloaded = () => {
      subjectRef.current = null;
      setIsGlobalAdmin(false);
      resetApiSession();
      if (!signingOutRef.current) setStatus('anonymous');
    };
    const handleRenewError = () => {
      // Refresh token истёк или отозван — сессию нужно начать заново.
      void userManager.removeUser();
    };
    userManager.events.addUserLoaded(handleLoaded);
    userManager.events.addUserUnloaded(handleUnloaded);
    userManager.events.addSilentRenewError(handleRenewError);

    configureApiAuth(
      async () => {
        const user = await userManager.getUser();
        if (!user) return null;
        if (!user.expired) return user.access_token;
        const renewed = await renewSilently();
        return renewed?.access_token ?? null;
      },
      () => {
        // Токен отклонён (отозван, сессия Keycloak завершена) — данные прежней сессии не показываем.
        void userManager.removeUser();
      },
    );

    return () => {
      cancelled = true;
      userManager.events.removeUserLoaded(handleLoaded);
      userManager.events.removeUserUnloaded(handleUnloaded);
      userManager.events.removeSilentRenewError(handleRenewError);
    };
  }, []);

  const value = useMemo(
    () => ({ status, login, register, logout, refresh, isGlobalAdmin }),
    [status, login, register, logout, refresh, isGlobalAdmin],
  );
  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>;
}
