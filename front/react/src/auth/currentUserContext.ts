import { createContext, useContext } from 'react';
import type { CurrentUser } from '../api/types';

export interface CurrentUserContextValue {
  user: CurrentUser;
  /** Обновляет профиль после изменения имени или аватара. */
  setUser: (user: CurrentUser) => void;
}

export const CurrentUserContext = createContext<CurrentUserContextValue | null>(null);

/** Профиль вошедшего пользователя. Доступен на всех страницах внутри `/app`. */
export function useCurrentUser(): CurrentUserContextValue {
  const value = useContext(CurrentUserContext);
  if (!value) throw new Error('useCurrentUser можно использовать только внутри RequireAuth');
  return value;
}
