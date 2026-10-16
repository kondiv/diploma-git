import { Outlet, ScrollRestoration, useRouteError } from 'react-router';
import { FullPageMessage } from '../components/app/FullPageMessage';
import { SvgDefs } from '../components/icons';

/** Корень маршрутов: общие SVG-градиенты для иконок и восстановление прокрутки при переходах. */
export function RootLayout() {
  return (
    <>
      <SvgDefs />
      <Outlet />
      <ScrollRestoration />
    </>
  );
}

/** Непредвиденная ошибка рендера или загрузки страницы. */
export function RouteError() {
  const error = useRouteError();
  console.error(error);
  return (
    <FullPageMessage
      title="Что-то пошло не так"
      description="Страница не смогла загрузиться. Обновите её или вернитесь на главную."
    >
      <a href="/app">На главную</a>
    </FullPageMessage>
  );
}
