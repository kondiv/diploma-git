import { AppButton } from '../components/app/AppButton';
import { EmptyState } from '../components/app/StateViews';

export function AppNotFound() {
  return (
    <EmptyState
      title="Страница не найдена"
      description="Такого раздела нет. Вернитесь к своим файлам."
      action={<AppButton to="/app">Мои файлы</AppButton>}
    />
  );
}
