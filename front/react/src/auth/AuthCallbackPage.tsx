import { useEffect, useState } from 'react';
import { Link, useNavigate } from 'react-router';
import { FullPageMessage } from '../components/app/FullPageMessage';
import { userManager, type SigninState } from './userManager';

// StrictMode вызывает эффект дважды, а код авторизации одноразовый — обрабатываем его один раз.
let callbackPromise: Promise<string> | null = null;

function completeSignin(): Promise<string> {
  callbackPromise ??= userManager.signinRedirectCallback().then((user) => {
    const state = user.state as SigninState | undefined;
    // Возвращаем только на внутренние пути, чтобы state не превратился в открытый редирект.
    const returnTo = state?.returnTo;
    return returnTo?.startsWith('/') && !returnTo.startsWith('//') ? returnTo : '/app';
  });
  return callbackPromise;
}

/** Обработка редиректа после входа в Keycloak. */
export function AuthCallbackPage() {
  const navigate = useNavigate();
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    completeSignin()
      .then((returnTo) => navigate(returnTo, { replace: true }))
      .catch((reason: unknown) => {
        callbackPromise = null;
        setError(reason instanceof Error ? reason.message : 'Не удалось завершить вход.');
      });
  }, [navigate]);

  if (error) {
    return (
      <FullPageMessage title="Не удалось войти" description={error}>
        <Link to="/app">Попробовать снова</Link>
      </FullPageMessage>
    );
  }

  return <FullPageMessage title="Входим в BranchEd…" loading />;
}
