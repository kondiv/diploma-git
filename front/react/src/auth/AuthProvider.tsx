import { useCallback, useEffect, useMemo, useState, type ReactNode } from 'react';
import { configureApiAuth } from '../api/client';
import { AuthContext, type AuthStatus } from './authContext';
import { userManager, type SigninState } from './userManager';

interface AuthProviderProps {
  children: ReactNode;
}

/** Хранит состояние входа и передаёт access token в API-клиент. */
export function AuthProvider({ children }: AuthProviderProps) {
  const [status, setStatus] = useState<AuthStatus>('loading');

  const login = useCallback(async (returnTo?: string) => {
    const state: SigninState = {
      returnTo: returnTo ?? `${window.location.pathname}${window.location.search}`,
    };
    await userManager.signinRedirect({ state });
  }, []);

  const logout = useCallback(async () => {
    try {
      await userManager.signoutRedirect();
    } catch {
      // Keycloak недоступен — хотя бы забываем локальную сессию.
      await userManager.removeUser();
      setStatus('anonymous');
    }
  }, []);

  useEffect(() => {
    let cancelled = false;

    userManager
      .getUser()
      .then((user) => {
        if (!cancelled) setStatus(user && !user.expired ? 'authenticated' : 'anonymous');
      })
      .catch(() => {
        if (!cancelled) setStatus('anonymous');
      });

    const handleLoaded = () => setStatus('authenticated');
    const handleUnloaded = () => setStatus('anonymous');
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
        try {
          const renewed = await userManager.signinSilent();
          return renewed?.access_token ?? null;
        } catch {
          return null;
        }
      },
      () => {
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

  const value = useMemo(() => ({ status, login, logout }), [status, login, logout]);
  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>;
}
