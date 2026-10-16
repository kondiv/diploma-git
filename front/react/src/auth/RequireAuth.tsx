import { useEffect, useMemo, useState, type ReactNode } from 'react';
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
  const [loginError, setLoginError] = useState(false);
  const [attempt, setAttempt] = useState(0);

  useEffect(() => {
    if (status !== 'anonymous') return;
    let cancelled = false;
    // Адрес текущей страницы (путь и query) сохраняется в state и восстанавливается после входа.
    login().catch(() => {
      if (!cancelled) setLoginError(true);
    });
    return () => {
      cancelled = true;
    };
  }, [status, login, attempt]);

  if (status === 'anonymous' && loginError) {
    return (
      <FullPageMessage
        title="Сервис входа недоступен"
        description="Не удалось связаться с Keycloak. Проверьте подключение и попробуйте ещё раз."
      >
        <button
          type="button"
          onClick={() => {
            setLoginError(false);
            setAttempt((value) => value + 1);
          }}
        >
          Повторить
        </button>
        <a href="/">На главную</a>
      </FullPageMessage>
    );
  }

  if (status !== 'authenticated') {
    const title =
      status === 'loading' ? 'Загрузка…' : status === 'signingOut' ? 'Выходим…' : 'Перенаправляем на вход…';
    return <FullPageMessage title={title} loading />;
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
