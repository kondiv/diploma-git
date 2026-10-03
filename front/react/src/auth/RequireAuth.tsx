import { useEffect, useMemo, type ReactNode } from 'react';
import { errorMessage } from '../api/client';
import { usersApi } from '../api/users';
import { useApiQuery } from '../api/useApiQuery';
import { FullPageMessage } from '../components/app/FullPageMessage';
import { useAuth } from './authContext';
import { CurrentUserContext } from './currentUserContext';

interface RequireAuthProps {
  children: ReactNode;
}

/** Пускает только вошедших пользователей и загружает их профиль. */
export function RequireAuth({ children }: RequireAuthProps) {
  const { status, login } = useAuth();

  useEffect(() => {
    if (status === 'anonymous') void login();
  }, [status, login]);

  if (status !== 'authenticated') {
    return <FullPageMessage title={status === 'loading' ? 'Загрузка…' : 'Перенаправляем на вход…'} loading />;
  }

  return <CurrentUserGate>{children}</CurrentUserGate>;
}

function CurrentUserGate({ children }: RequireAuthProps) {
  const { logout } = useAuth();
  const {
    data: user,
    error,
    isLoading,
    reload,
    setData,
  } = useApiQuery((signal) => usersApi.getMe(signal), []);

  const value = useMemo(() => (user ? { user, setUser: setData } : null), [user, setData]);

  if (value) {
    return <CurrentUserContext.Provider value={value}>{children}</CurrentUserContext.Provider>;
  }

  if (isLoading) return <FullPageMessage title="Загружаем профиль…" loading />;

  return (
    <FullPageMessage title="Не удалось загрузить профиль" description={errorMessage(error)}>
      <button type="button" onClick={reload}>
        Повторить
      </button>
      <button type="button" onClick={() => void logout()}>
        Выйти
      </button>
    </FullPageMessage>
  );
}
