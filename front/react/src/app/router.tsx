import type { ComponentType } from 'react';
import { createBrowserRouter } from 'react-router';
import { AuthCallbackPage } from '../auth/AuthCallbackPage';
import { RequireAuth } from '../auth/RequireAuth';
import { AuthRedirectPage } from '../pages/auth/AuthRedirectPage';
import { FullPageMessage } from '../components/app/FullPageMessage';
import { LandingPage } from '../pages/landing/LandingPage';
import { AppLayout } from './AppLayout';
import { AppNotFound } from './AppNotFound';
import { RootLayout, RouteError } from './RootLayout';

/** Ленивая загрузка страниц приложения: лендинг не тянет их код. */
const page = (load: () => Promise<ComponentType>) => async () => ({ Component: await load() });

export const router = createBrowserRouter([
  {
    element: <RootLayout />,
    errorElement: <RouteError />,
    children: [
      { path: '/', element: <LandingPage /> },
      { path: '/auth/callback', element: <AuthCallbackPage /> },
      // Вход и регистрация: формы Keycloak в теме BranchEd, приложение только перенаправляет.
      { path: '/login', element: <AuthRedirectPage mode="login" /> },
      { path: '/register', element: <AuthRedirectPage mode="register" /> },
      {
        path: '/app',
        element: (
          <RequireAuth>
            <AppLayout />
          </RequireAuth>
        ),
        errorElement: <RouteError />,
        children: [
          { path: 'templates', lazy: page(() => import('../pages/templates/TemplatesPage').then((m) => m.TemplatesPage)) },
          { index: true, lazy: page(() => import('../pages/home/HomePage').then((m) => m.HomePage)) },
          {
            path: 'documents/new',
            lazy: page(() =>
              import('../pages/documents/CreateDocumentPage').then((m) => m.CreateDocumentPage),
            ),
          },
          {
            path: 'documents/import',
            lazy: page(() =>
              import('../pages/documents/ImportDocumentPage').then((m) => m.ImportDocumentPage),
            ),
          },
          {
            path: 'documents/:documentId',
            lazy: page(() => import('../pages/editor/ServerEditorPage').then((m) => m.ServerEditorPage)),
          },
          {
            // Локальные демо-черновики, созданные до подключения API документов.
            path: 'drafts/:draftId',
            lazy: page(() => import('../pages/editor/EditorPage').then((m) => m.EditorPage)),
          },
          {
            path: 'groups',
            lazy: page(() => import('../pages/groups/GroupsPage').then((m) => m.GroupsPage)),
          },
          {
            path: 'groups/new',
            lazy: page(() => import('../pages/groups/CreateGroupPage').then((m) => m.CreateGroupPage)),
          },
          {
            path: 'groups/:groupId',
            lazy: page(() => import('../pages/groups/GroupPage').then((m) => m.GroupPage)),
          },
          {
            path: 'styles',
            lazy: page(() => import('../pages/styles/StylesPage').then((m) => m.StylesPage)),
          },
          {
            path: 'styles/:styleId',
            lazy: page(() => import('../pages/styles/StyleEditorPage').then((m) => m.StyleEditorPage)),
          },
          {
            path: 'profile',
            lazy: page(() => import('../pages/profile/ProfilePage').then((m) => m.ProfilePage)),
          },
          { path: '*', element: <AppNotFound /> },
        ],
      },
      {
        // Адресная ссылка приглашения из `invitationUrl`. Неавторизованный пользователь проходит вход
        // и возвращается сюда же; страница не принимает приглашение без явного действия.
        path: '/invitations/:invitationId',
        element: (
          <RequireAuth>
            <AppLayout />
          </RequireAuth>
        ),
        errorElement: <RouteError />,
        children: [
          {
            index: true,
            lazy: page(() => import('../pages/invitations/InvitationPage').then((m) => m.InvitationPage)),
          },
        ],
      },
      {
        // Одноразовая ссылка доступа к личному документу. Активация — только по явной кнопке:
        // повторный запрос использованной ссылки завершился бы ошибкой.
        path: '/share/:token',
        element: (
          <RequireAuth>
            <AppLayout />
          </RequireAuth>
        ),
        errorElement: <RouteError />,
        children: [
          {
            index: true,
            lazy: page(() => import('../pages/share/ShareLinkPage').then((m) => m.ShareLinkPage)),
          },
        ],
      },
      {
        path: '*',
        element: (
          <FullPageMessage
            title="Страница не найдена"
            description="Проверьте адрес или вернитесь на главную."
          >
            <a href="/">На главную</a>
          </FullPageMessage>
        ),
      },
    ],
  },
]);
