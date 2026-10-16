import { createContext, useContext } from 'react';

/** `signingOut` — идёт переход на logout Keycloak; автоматический вход в это время не запускается. */
export type AuthStatus = 'loading' | 'authenticated' | 'anonymous' | 'signingOut';

export interface AuthContextValue {
  status: AuthStatus;
  /** Перенаправляет на вход в Keycloak; после входа вернёт на `returnTo`. */
  login: (returnTo?: string) => Promise<void>;
  /** Перенаправляет на регистрацию в Keycloak; после неё пользователь возвращается вошедшим на `returnTo`. */
  register: (returnTo?: string) => Promise<void>;
  logout: () => Promise<void>;
  /**
   * Получает свежий access token без редиректа (например, после подтверждения email в Keycloak,
   * чтобы backend увидел новый `email_verified`). `false` — продлить сессию не удалось.
   */
  refresh: () => Promise<boolean>;
  /**
   * Глобальная realm role `admin` из access token. Используется только для ограничений интерфейса
   * (#116); права проверяют gateway и backend по подписанному токену.
   */
  isGlobalAdmin: boolean;
}

export const AuthContext = createContext<AuthContextValue | null>(null);

export function useAuth(): AuthContextValue {
  const value = useContext(AuthContext);
  if (!value) throw new Error('useAuth можно использовать только внутри AuthProvider');
  return value;
}
