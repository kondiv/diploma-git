# DiplomaGit — фронтенд

React-приложение DiplomaGit (бренд — BranchEd): публичный лендинг и приложение после входа (`/app`) — файлы, редактор, группы, стили, профиль.

## Стек

- Vite 8, React 19, TypeScript;
- `react-router` 7 — маршрутизация (data router: ленивые страницы, `useBlocker` для несохранённых правок);
- `oidc-client-ts` — вход через Keycloak по Authorization Code + PKCE, продление токена;
- CSS Modules + дизайн-токены в `src/styles/tokens.css`;
- oxlint, Prettier (`.prettierrc`).

Библиотек состояния и запросов нет: для текущего объёма хватает `useApiQuery` (`src/api/useApiQuery.ts`).

## Запуск

```powershell
cd front/react
npm install
npm run dev
```

Dev-сервер — `http://localhost:5173`. Запросы `/api` он проксирует на gateway (`API_PROXY_TARGET`, по умолчанию `http://localhost:8080`), поэтому CORS не нужен. Для входа должен работать Keycloak и существовать публичный клиент — см. «Вход через Keycloak».

Проверки: `npm run lint`, `npm run build` (`tsc -b` + сборка Vite в `dist/`).

Переменные окружения — в `.env.example` (скопируйте в `.env.local`):

| Переменная | Назначение | По умолчанию |
| --- | --- | --- |
| `VITE_OIDC_AUTHORITY` | issuer realm Keycloak | `http://localhost:8081/realms/myrealm` |
| `VITE_OIDC_CLIENT_ID` | публичный клиент SPA | `diplomagit-frontend` |
| `VITE_API_BASE_URL` | адрес gateway; пусто — тот же origin через прокси | пусто |
| `API_PROXY_TARGET` | куда dev-сервер проксирует `/api` | `http://localhost:8080` |

`VITE_*` встраиваются в бандл при сборке.

## Вход через Keycloak

Единственный клиент realm `my-gateway-client` конфиденциальный: его секрет нельзя хранить в браузере. Фронтенду нужен **отдельный публичный клиент** с PKCE. Его описание лежит в `keycloak/diplomagit-frontend-client.json`:

- `publicClient: true`, PKCE `S256`, только Authorization Code;
- redirect URI и web origins для `localhost:5173`, `4000`, `3000`;
- client scope `gateway-audience` — добавляет в токен `aud: my-gateway-client`, который проверяют gateway и backend; `basic`, `profile`, `email` дают обязательные claims `sub`, `preferred_username`, `email_verified`.

Клиент входит в `myrealm.json`, поэтому на новом стенде создаётся автоматически. Но Keycloak импортирует `myrealm.json` только при пустом томе `keycloak_data`: если стенд поднимался раньше, клиента там нет и вход падает с «Client not found». В этом случае импортируйте клиент вручную: Admin Console → realm `myrealm` → Clients → Import client → файл `keycloak/diplomagit-frontend-client.json` → Save (либо пересоздайте стенд с удалением томов — вместе с ними удалятся все данные).

Пользователей в `myrealm.json` нет, а регистрация выключена: учётную запись создают в Admin Console → Users.

Токены хранятся в `sessionStorage` вкладки. После входа приложение вызывает `GET /api/v1/users/me` — бэкенд создаёт локальный профиль при первом обращении.

## Что подключено к API

Используются все текущие ручки бэкенда (`/api/v1/users`, `/api/v1/groups`):

| Страница | Маршрут | API |
| --- | --- | --- |
| Группы | `/app/groups` | список с поиском, роли текущего пользователя |
| Создать группу | `/app/groups/new` | создание, добавление участников по ID |
| Группа | `/app/groups/:id` | участники, роли, переименование, видимость работ, передача администрирования (запрос, принятие, отклонение, отмена), исключение, выход, удаление |
| Профиль | `/app/profile` | имя, аватар (загрузка/удаление), ID для приглашения, мои группы |

Gateway ограничивает частоту запросов (`RATE_LIMIT_RPS`), поэтому страницы делают минимум запросов, обновляют данные ответами мутаций и один раз повторяют запрос после `429`. Аватар отдаётся только с токеном, поэтому загружается через `fetch` и показывается blob-URL; аватары других участников в ответах API не приходят — вместо них инициалы.

API поиска пользователей и приглашений пока нет: участника добавляют по его ID, который он копирует в профиле.

## Демо-разделы

Для документов, стилей, комментариев и уведомлений API в бэкенде ещё нет. Эти страницы работают на локальных данных `src/demo/` (localStorage, отдельно для каждого пользователя) и помечены плашкой «Демо»:

- «Мои файлы» `/app`, «Создание документа» `/app/documents/new`;
- редактор `/app/documents/:id` — семантические блоки, автоматическая нумерация разделов, списков, источников и рисунков по стилю, содержание, комментарии с ответами, автосохранение черновика. Ветки, коммиты, проверка и автоформатирование отключены до появления API;
- стили `/app/styles` и редактор стиля `/app/styles/:id` — системный профиль ГОСТ 7.32-2017 (значения из `docs/style-profile-gost-7-32-2017.md`) только для чтения, свои стили — копии;
- уведомления (колокольчик в шапке).

Модуль `src/demo/demoStore.ts` собран вокруг тех операций, которые понадобятся API, — когда ручки появятся, его заменит клиент в `src/api/`.

## Docker

Из корня репозитория:

```powershell
docker compose up --build frontend
```

Production-образ (`Dockerfile`, stage `final`): сборка в `node:24-alpine`, раздача `nginx:alpine`. Конфиг — шаблон `nginx.conf.template`: SPA-fallback, gzip, долгий кэш `assets/*`, `/healthz` и прокси `/api` → gateway. Адрес gateway задаётся при старте контейнера (`API_UPSTREAM`, по умолчанию `http://gateway:8080`) и резолвится лениво — без gateway контейнер стартует, а `/api` отвечает 502. Параметры OIDC — build-аргументы `VITE_OIDC_AUTHORITY`, `VITE_OIDC_CLIENT_ID`, `VITE_API_BASE_URL`.

Режим разработки с hot reload (stage `dev`):

```powershell
docker compose -f compose.yaml -f compose.dev.yaml up --build frontend
```

Исходники монтируются в контейнер, `node_modules` живут в томе `frontend_node_modules`; `/api` проксируется на `gateway:8080` внутри сети compose.

## Структура

```text
src/
  main.tsx, App.tsx        точка входа и провайдеры (вход, согласие, уведомления, роутер)
  config.ts                переменные окружения
  app/                     маршруты, оболочка приложения, корневой layout
  auth/                    OIDC-клиент, AuthProvider, RequireAuth, текущий пользователь
  api/                     HTTP-клиент, DTO по контрактам бэкенда, users/groups, useApiQuery
  demo/                    демо-данные разделов без API и модель стиля
  components/
    icons/                 SVG-иконки и SvgDefs (градиент #bGrad, фильтр #softGlow)
    ui/                    примитивы лендинга: Button, Container, Modal, Reveal…
    app/                   примитивы приложения: AppButton, Field, Panel, Avatar, Badge, ConfirmDialog, тосты…
  content/legal/           сгенерированные тексты юридических документов
  features/legal-consent/  окно согласия и просмотр документов
  pages/
    landing/               лендинг
    home/, documents/, editor/, groups/, styles/, profile/
  styles/                  токены и глобальные стили
```

`SvgDefs` рендерится один раз в корневом layout: иконки с градиентной обводкой ссылаются на `url(#bGrad)`.

## Анимации лендинга

Все анимации — на CSS, без библиотек:

- `Reveal` (`components/ui/Reveal.tsx`) через IntersectionObserver показывает блок при первом попадании в viewport и вешает глобальный класс `is-in-view`; дочерние анимации запускаются селектором `.wrapper:global(.is-in-view) .child`;
- общие keyframes (`float`, `glow-drift`, `pulse-ring`, `shimmer`) — в `styles/global.css`;
- при `prefers-reduced-motion: reduce` анимации и переходы отключаются глобально.

## Согласие с документами

При первом открытии сайта показывается блокирующее окно (`features/legal-consent`) с тремя документами: согласие на обработку персональных данных, политика конфиденциальности и соглашение о cookie-файлах. Кнопка «Принять и продолжить» активна только когда отмечены все три. После согласия документы доступны по ссылкам в футере лендинга и приложения.

Факт согласия хранится в `localStorage` (`branched:legal-consent`) вместе с версией комплекта документов; серверной фиксации пока нет.

Тексты лежат в `src/content/legal/documents.ts` и **генерируются** из .docx в `docs/contracts`:

```powershell
cd front/react
python scripts/generate-legal-content.py
```

После изменения документов перегенерируйте файл и увеличьте `LEGAL_DOCUMENTS_VERSION`.
