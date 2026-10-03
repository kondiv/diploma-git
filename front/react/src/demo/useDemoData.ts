import { useSyncExternalStore } from 'react';
import { useCurrentUser } from '../auth/currentUserContext';
import { ensureDemoOwner, getDemoState, subscribeDemo } from './demoStore';

/** Демо-данные текущего пользователя; компонент перерисовывается при их изменении. */
export function useDemoData() {
  const { user } = useCurrentUser();
  // Синхронная инициализация до подписки: иначе первый рендер увидел бы данные другого пользователя.
  ensureDemoOwner(user.id);
  return useSyncExternalStore(subscribeDemo, getDemoState);
}
