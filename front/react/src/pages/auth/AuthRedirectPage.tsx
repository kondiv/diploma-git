import { useEffect, useState } from 'react';
import { Navigate, useSearchParams } from 'react-router';
import { useAuth } from '../../auth/authContext';
import { safeReturnTo } from '../../auth/userManager';
import { FullPageMessage } from '../../components/app/FullPageMessage';

interface AuthRedirectPageProps {
  mode: 'login' | 'register';
}

const TEXT = {
  login: { title: 'Переходим ко входу…', error: 'Не удалось открыть вход' },
  register: { title: 'Переходим к регистрации…', error: 'Не удалось открыть регистрацию' },
} as const;

/**
 * `/login` и `/register`: точки входа приложения. Формы показывает Keycloak в теме BranchEd
 * (`docker/keycloak/themes/branched`), поэтому пароль вводится только на странице Keycloak,
 * а приложение лишь перенаправляет туда и принимает результат в `/auth/callback`.
 * `?returnTo=` — внутренний путь, куда вернуться после входа или регистрации.
 */
export function AuthRedirectPage({ mode }: AuthRedirectPageProps) {
  const { status, login, register } = useAuth();
  const [searchParams] = useSearchParams();
  const returnTo = safeReturnTo(searchParams.get('returnTo'));
  const [failed, setFailed] = useState(false);
  const [attempt, setAttempt] = useState(0);

  useEffect(() => {
    if (status !== 'anonymous') return;
    let cancelled = false;
    (mode === 'login' ? login(returnTo) : register(returnTo)).catch(() => {
      if (!cancelled) setFailed(true);
    });
    return () => {
      cancelled = true;
    };
  }, [status, mode, returnTo, login, register, attempt]);

  // Уже вошли — сразу туда, куда собирались.
  if (status === 'authenticated') return <Navigate to={returnTo} replace />;

  if (failed) {
    return (
      <FullPageMessage
        title={TEXT[mode].error}
        description="Сервис входа недоступен. Проверьте подключение и попробуйте ещё раз."
      >
        <button
          type="button"
          onClick={() => {
            setFailed(false);
            setAttempt((value) => value + 1);
          }}
        >
          Повторить
        </button>
        <a href="/">На главную</a>
      </FullPageMessage>
    );
  }

  return <FullPageMessage title={TEXT[mode].title} loading />;
}
