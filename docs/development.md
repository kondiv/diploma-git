# Разработка

## Требования окружения

- .NET SDK 10.x;
- Go 1.22+;
- Node.js 20+ и npm — для фронтенда;
- Docker с Compose;
- Git CLI в runtime-контейнере backend после начала реализации версионности документов;
- доступные порты 3000, 5000, 5433, 9000, 9001, 8080 и 8081 для полного локального стенда.

## Планируемый стек документов

- `OfficeIMO.Word` — серверное создание, чтение, изменение и форматирование `.docx`;
- официальный Git CLI — bare-репозитории, commit, branch, merge-base и refs;
- PostgreSQL — бизнес-состояние и перестраиваемые Git read-проекции;
- MinIO — рабочие черновики, временные результаты и резервные копии.

До добавления OfficeIMO и Git в production-код выполни spike из [document-versioning.md](document-versioning.md). По его результату зафиксируй версии зависимостей централизованно, проверь работу в Linux-контейнере и задокументируй неподдерживаемые элементы `.docx`. Не добавляй параллельную каноническую JSON-копию полного текста документа.

## Сборка .NET

```powershell
cd DiplomaGit
dotnet restore
dotnet build --configuration Release
```

CI выполняет те же restore/build/test для изменений внутри `DiplomaGit/**`.

### Конфигурация пользовательского модуля

Backend принимает внешнюю идентичность только из самостоятельно проверенного JWT. Секция `Jwt` содержит `Authority` для discovery/JWKS, ожидаемые `Issuer` и `Audience`, а также `RequireHttpsMetadata`. Для локального HTTP Keycloak последний параметр может быть `false`; в production он должен оставаться `true`. В контейнерной конфигурации `Authority` может указывать на внутренний адрес Keycloak, тогда как `Issuer` обязан точно совпадать со значением `iss` в токене. Gateway всегда передаёт исходный заголовок `Authorization` дальше, сохраняет `/api/v1/...` и удаляет все клиентские `X-User-*`. Настройка `FORWARD_ORIGINAL_TOKEN` удалена. Compose задаёт внутренние адреса discovery/JWKS Keycloak и общий публичный issuer; audience в mapper, Gateway и backend равна `my-gateway-client`. Применение ролей и профиля к существующему realm описано в [документации Gateway](../authgateway/internal/docs/keycloak-integration.md). В Development интерфейс Scalar позволяет вручную указать Keycloak access token без префикса `Bearer`; запросы к endpoint'ам с `[Authorize]` получают заголовок `Authorization: Bearer <token>`.

Аватары используют секцию `S3`: `ServiceUrl`, `Region`, `AccessKey`, `SecretKey`, `AvatarBucket`, `ForcePathStyle` и `CreateBucketIfMissing`. Локальные тестовые значения в `appsettings.Development.json` соответствуют опубликованному порту MinIO из Compose. В контейнере endpoint должен быть переопределён на `S3__ServiceUrl=http://minio:9000`; production credentials передаются только через секреты окружения. Для AWS S3 `ServiceUrl`, `AccessKey` и `SecretKey` можно не задавать: клиент использует регион и стандартную AWS credential chain; обычно также отключаются path-style и создание заранее подготовленного bucket.

Структурированные логи проходят через Serilog и выводятся в console sink. Для каждого HTTP-запроса формируется одно событие завершения с методом, путём, статусом, временем выполнения, host, scheme, protocol и trace identifier. Заголовок `Authorization`, токены и полное query string в request log не добавляются. Уровни и sinks настраиваются секцией `Serilog`; в Development для логгеров `DiplomaGit.*` включён уровень `Debug`.

Для compile-time маппинга используется Mapperly под Apache-2.0: сгенерированный код проверяется компилятором и не использует runtime reflection. AutoMapper 15+ намеренно не используется, потому что его бесплатная Community-лицензия зависит от выручки, внешнего финансирования и типа организации. FluentValidation под Apache-2.0 применяется в Application для проверки составной внешней идентичности, но не заменяет `UserRules`: простые входные значения проверяются правилами напрямую, а Domain остаётся самодостаточным и повторно защищает инварианты исключениями. Для документов пока реализованы только сущности, EF-конфигурации и миграция: документных команд и DTO нет, поэтому их валидаторы FluentValidation и маппинг Mapperly ещё не нужны. Unit-тесты используют Moq вместо локальных fake-реализаций.

Пользовательский API:

- `GET /api/v1/users/me` — текущий профиль и JIT-создание локального пользователя;
- `PATCH /api/v1/users/me` — изменение `DisplayName`;
- `PUT /api/v1/users/me/avatar` и `DELETE /api/v1/users/me/avatar` — управление аватаром;
- `GET /api/v1/users/{userId}` — публичный профиль;
- `GET /api/v1/users/{userId}/avatar` — содержимое аватара со стабильным URL.

## Проверка Gateway

```powershell
cd authgateway
go test ./...
go vet ./...
```

Локальную конфигурацию создавай на основе `authgateway/.env.example`; реальные секреты не коммить.

## Фронтенд

```powershell
cd front/react
npm install
npm run dev
```

Проверки: `npm run lint` и `npm run build`. Dev-сервер Vite поднимается на `http://localhost:5173` и проксирует `/api` на gateway (`http://localhost:8080`); в production то же делает nginx образа фронтенда, поэтому браузер ходит в API с того же origin. Структура и соглашения фронтенда описаны в `front/react/README.md`. Каталог `front/landing/` хранит исходный HTML-макет лендинга и не является частью сборки.

Вход в приложение (`/app`) выполняется через Keycloak по Authorization Code + PKCE и требует публичного клиента `diplomagit-frontend`: конфиденциальный `my-gateway-client` в браузере использовать нельзя. Клиент описан в `myrealm.json` и создаётся на новом стенде автоматически. `myrealm.json` применяется только к пустому тому `keycloak_data`, поэтому на стенде, поднятом раньше, клиент нужно импортировать вручную из `front/react/keycloak/diplomagit-frontend-client.json` (Admin Console → Clients → Import client). Пользователей realm не содержит, регистрация выключена — учётные записи создаются в Admin Console → Users. Клиент подключает scope `gateway-audience`, чтобы access token содержал `aud: my-gateway-client`.

Страницы групп и профиля работают с API. Документы, стили, комментарии и уведомления пока используют локальные демо-данные фронтенда и помечены в интерфейсе, пока соответствующих API нет.

В Docker фронтенд собирается multi-stage `front/react/Dockerfile`: stage `final` — статика `dist/` под nginx (используется в `compose.yaml`), stage `dev` — Vite dev-сервер с hot reload. Для разработки фронтенда внутри Docker:

```powershell
docker compose -f compose.yaml -f compose.dev.yaml up --build
```

`compose.dev.yaml` монтирует `front/react` в контейнер, хранит `node_modules` в отдельном томе и включает polling для отслеживания изменений через bind mount. После изменения `package.json` пересоберите образ (`--build`).

## Полный стенд

Из корня репозитория:

```powershell
docker compose config
docker compose build
docker compose up
```

Сервисы:

- Frontend: `http://localhost:3000`, health check `/healthz`;
- Gateway: `http://localhost:8080`, health check `/healthz`;
- Keycloak: `http://localhost:8081`;
- backend: `http://localhost:5000`;
- PostgreSQL: `localhost:5433`;
- MinIO API: `http://localhost:9000`;
- MinIO Console: `http://localhost:9001`.

`docker compose up` применяет DbUp-миграции перед запуском backend. Полный запуск требует Docker images и может занимать заметное время; для локальной правки контрактов обычно достаточно `dotnet build`.

### Локальная схема документов

Текущий срез сущностей документа завершён. Миграция `20260926_141806_create_documents_templates_styles.sql` создаёт таблицы `document_styles`, `document_templates` и `documents`, их связи, индексы и ограничения. Конфигурации шаблона и стиля хранятся в `jsonb`, а документ содержит ключ объекта в S3. Начальных записей ГОСТ и академического шаблона миграция не создаёт: формат их содержимого будет определён в следующей задаче. Типизированных моделей JSON, документных Application-команд, DTO и S3-адаптера документов пока нет.

DbUp не применяет повторно скрипт с уже записанным именем. Если в локальную БД ранее был применён экспериментальный скрипт `20260921_234328_create_document_structure.sql`, новая миграция не преобразует его таблицы в новую схему. Для проверки используйте отдельную чистую БД; обновление существующей БД потребует самостоятельного переходного скрипта. Тесты сейчас сверяют конфигурацию EF и имена ограничений с SQL, но не заменяют прогон миграции на PostgreSQL.

## Ветки и CI

- Основная ветка — `main`.
- Feature-ветка должна быть актуальна относительно `origin/main`; CI проверяет отставание.
- CI собирает .NET-решение, запускает все добавленные в solution тестовые проекты и проверяет сборку Docker Compose.
- Существующие имена рабочих веток используют формат вида `dg/30`; следуй задаче команды, а не создавай ветку без запроса.

## Соглашения для новых функций

1. Сначала зафиксируй бизнес-инварианты и права доступа.
2. Спроектируй доменную модель независимо от HTTP и EF Core.
3. Определи контракты API и коды ошибок.
4. Добавь EF-конфигурации и новый DbUp-скрипт с именем по шаблону `yyyyMMdd_HHmmss_description.sql`, используя текущие дату и время без отдельного порядкового номера.
5. Добавь тесты на доменные правила и критичные сценарии доступа.
6. Собери решение и, для схемы данных, проверь миграцию на чистой БД.
7. Обнови статус требований в `docs/`.

## Шаблон задачи для агента

```text
Цель: <какой результат нужен>
Контекст: <ссылки на требования, issue и связанные файлы>
Объём: <что можно и нужно менять>
Не входит: <что сознательно откладывается>
Ограничения: <совместимость, безопасность, зависимости>
Критерии готовности: <проверяемые результаты>
Проверки: <команды или ожидаемые тесты>
Git: <нужны ли ветка, commit, push или PR>
```

Если задача говорит только «спроектировать», агент сначала выдаёт модель, инварианты, связи и открытые решения и не создаёт production-код без отдельного указания.

## API групп

Все операции требуют валидированный JWT и используют `/api/v1/groups`. Идентификаторы — UUID; роли — строки `Member`, `Reviewer`, `Manager`. Администратор хранится отдельно от роли.

| Метод и путь относительно `/api/v1/groups` | Назначение |
| --- | --- |
| POST | Создание, `{ "name": "Название" }`, ответ 201 |
| GET | Только свои группы; `search`, `page` (от 1), `pageSize` (1–100), ответ 200 |
| GET /{groupId} | Группа и участники |
| PATCH /{groupId} | Переименование, `{ "name": "Новое название" }` |
| DELETE /{groupId} | Синхронное удаление, `{ "confirmationName": "Точное название" }`, ответ 200 |
| PATCH /{groupId}/settings/member-document-visibility | `{ "membersCanViewDocuments": true }` |
| POST /{groupId}/administration-transfer | `{ "targetUserId": "UUID" }` |
| POST /{groupId}/administration-transfer/accept | Принять передачу |
| POST /{groupId}/administration-transfer/reject | Отклонить передачу |
| DELETE /{groupId}/administration-transfer | Отменить передачу |
| GET /{groupId}/members | Участники с именами и ролями |
| POST /{groupId}/members | `{ "userId": "UUID" }`, ответ 201 |
| GET /{groupId}/members/{userId} | Членство конкретного пользователя |
| PATCH /{groupId}/members/{userId} | `{ "role": "Reviewer" }` |
| PUT /{groupId}/members/{userId}/role | Альтернативный маршрут изменения роли |
| DELETE /{groupId}/members/{userId} | Исключение или выход, ответ 204 |

Ошибки: 400 — неверные значения, 401 — нет аутентификации, 403 — нет полномочий, 404 — ресурс отсутствует или группа недоступна пользователю, 409 — конфликт доменных правил. Публичный профиль остаётся на `GET /api/v1/users/{userId}`; список групп пользователя доступен только самому пользователю.

Валидаторы FluentValidation выполняются единым `RequestValidationFilter` после model binding и до вызова action. Поэтому сервисы не зависят от `IValidator<T>`, а ошибки всех request DTO возвращаются в одном формате `ValidationProblemDetails`.

Пока документы не реализованы, группа удаляется синхронно в транзакции сохранения, а связанные участники и стили удаляются каскадами БД. До появления групповых документов необходимо заменить этот временный сценарий возобновляемым заданием Quartz, которое сначала переносит документы в личные пространства.

Проверка: `dotnet restore`, `dotnet build --configuration Release`, `dotnet test --configuration Release --no-build`. Тесты групп проверяют авторизацию, валидацию, лимит участников, роли, передачу администрирования, удаление, приватность списков и HTTP-результаты. Проверка реальных блокировок и каскадов требует работающего PostgreSQL; unit-тесты её не заменяют.
