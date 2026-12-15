# Контракты API через Gateway

Каталог Gateway включает 50 маршрутов пользователей, групп, приглашений, уведомлений, документов, файлов и стилей (GW-1 #80).

Gateway регистрирует только 50 пар HTTP-метод + путь из `internal/server/routes.go`.
Каждому маршруту назначена политика realm role `user`; глобальный `admin` также
допускается, даже если JWT не содержит `user`. Остальные роли, client roles и
клиентские X-User-* не предоставляют доступ. DTO и бизнес-логика не дублируются.
Новый endpoint backend нужно явно добавить в реестр Gateway и контрактные тесты.
Неизвестный путь возвращает 404, неподдерживаемый метод известного пути — 405;
до маршрутизации внутри `/api` выполняется проверка JWT (401 при ошибке).
Валидный токен без нужной роли на зарегистрированном маршруте получает 403.
Документные маршруты опубликованы явным списком: неопубликованный путь под `/documents` (например, история) получает 404. Идентификаторы ресурсов проверяет backend.
Подписки пока не проверяются. Групповые роли, членство и владение ресурсом
остаются ответственностью backend. Прямой опубликованный порт backend обходит
политику Gateway; его закрытие является отдельной задачей конфигурации сети.

## Общий контракт

Обсуждения поддерживают GET и POST `/api/v1/documents/{documentId}/comments/{commentId}/replies`: чтение страницы (`page` от 1 до 100000, `pageSize` 1–100, по умолчанию 30) возвращает `{ items, hasMore, canReply }`; создание принимает `{ requestId: UUID, text: string }` и возвращает подтверждённый ответ с серверными автором и временем. Текст — 1–4000 символов. Ответ в закрытый тред открывает его заново; повтор requestId не создаёт второе сообщение и не меняет статус повторно. Gateway сохраняет тело и параметры, авторизацию ресурса проверяет backend. Контрактные тесты проверяют оба маршрута, исходный Bearer-токен, JSON, пагинацию и отказ без realm role.

Документные операции опубликованы в Gateway (GW-1). `PUT /api/v1/documents/{id}` и `PUT /api/v1/documents/{id}/style` требуют права изменения: для группового документа его имеют создатель при действующем членстве, текущий администратор и `Manager`. `Reviewer` может читать чужую работу, но получает 403 `Documents.Forbidden` при изменении содержимого или стиля, включая `styleId` в обновлении. Без доступа к документу возвращается 404 `Documents.NotFound`. Отказ не изменяет файл и метаданные. Собственный документ Reviewer и личные документы следуют своим обычным правилам доступа.

- Публичная база локального Gateway: `http://localhost:8080/api/v1`.
- Все запросы требуют исходный `Authorization: Bearer <access-token>`.
- Непустой `sub` обязателен; личность определяется по проверенным `iss` + `sub`.
- Gateway проверяет JWT, удаляет клиентские `X-User-*` и передаёт токен backend.
- HTTP-метод, путь, query string, тело запроса и Content-Type сохраняются.
- JSON передаётся без преобразования; загрузка аватара — multipart с полем `file`.
- HTTP-статус, тело ответа и end-to-end заголовки backend передаются клиенту;
  служебные `Server` и `X-Powered-By` удаляются. CORS настраивается в Gateway.
- Обработка бизнес-ошибок и прав владельца/члена группы остаётся в backend.
- При прямом обращении браузера к Gateway его origin должен быть в
  `ALLOWED_ORIGINS`. При проксировании через сервер фронтенда браузер обращается
  к своему origin. Адрес backend `:5000` не является базой API фронтенда.

## Пользователи

Пути относительно `/api/v1`. `u` — UUID пользователя.

| Метод | Путь | Запрос | Успешный ответ |
| --- | --- | --- | --- |
| GET | `/users/me` | — | 200 CurrentUserResponse |
| PATCH | `/users/me` | `{ "displayName": "Имя" }` | 200 CurrentUserResponse |
| PUT | `/users/me/avatar` | multipart, поле `file` | 200 CurrentUserResponse |
| DELETE | `/users/me/avatar` | — | 204 |
| GET | `/users/{u}` | — | 200 PublicUserResponse |
| GET | `/users/{u}/avatar` | необязательный query `v` | 200, изображение |
| GET | `/users/{u}/groups` | — | 200 UserGroupMembershipResponse[] |

`CurrentUserResponse`: id, username, displayName, email, emailVerified, avatarUrl,
createdAtUtc, updatedAtUtc. `PublicUserResponse`: id, username, displayName,
avatarUrl. `UserGroupMembershipResponse`: groupId, groupName, isAdmin, role.
Список групп другого пользователя запрещён backend.

## Группы

`GET /groups/{g}` возвращает `members[].avatarUrl` (string/null) для каждого участника. Адрес относительный, `/api/v1/users/{u}/avatar?v=...&cache=2`; изображение запрашивается с bearer-токеном через gateway. Это дополнение к `userId`, `name`, `isAdmin`, `role`; внутренних ключей S3 в ответе нет. Следующее чтение группы отражает замену/удаление аватара.

`g` — UUID группы, `u` — UUID пользователя. Роли: Member, Reviewer, Manager.

| Метод | Путь | Запрос | Успешный ответ |
| --- | --- | --- | --- |
| POST | `/groups` | `{ "name": "Группа" }` | 201 GroupResponse |
| GET | `/groups` | query: search, page=1, pageSize=20 | 200 GroupListResponse |
| GET | `/groups/{g}` | — | 200 GroupDetailsResponse |
| PATCH | `/groups/{g}` | `{ "name": "Название" }` | 200 GroupResponse |
| DELETE | `/groups/{g}` | `{ "confirmationName": "Точное название" }` | 200 GroupResponse |
| PATCH | `/groups/{g}/settings` | `{ "membersCanViewDocuments": true }` | 200 GroupResponse |
| POST | `/groups/{g}/administration-transfer` | `{ "targetUserId": "UUID" }` | 200 GroupResponse |
| POST | `/groups/{g}/administration-transfer/accept` | — | 200 GroupResponse |
| POST | `/groups/{g}/administration-transfer/reject` | — | 200 GroupResponse |
| DELETE | `/groups/{g}/administration-transfer` | — | 200 GroupResponse |
| GET | `/groups/{g}/members` | — | 200 GroupMemberSummary[] |
| GET | `/groups/{g}/members/{u}` | — | 200 GroupMembershipResponse |
| PATCH | `/groups/{g}/members/{u}` | `{ "role": "Reviewer" }` | 200 GroupMembershipResponse |
| DELETE | `/groups/{g}/members/{u}` | — | 204 |

`PATCH /groups/{g}/settings` доступен текущему администратору и Manager. Объект содержит только изменяемые настройки; сейчас поддерживается `membersCanViewDocuments` (boolean), включая явное `false`. Отсутствующие поля сохраняют значения. Пустой объект, неизвестные поля, null и неверные типы возвращают 400 в backend. Старый `/settings/member-document-visibility` заменён новым маршрутом; обновите URL клиента. Сохранение всех переданных настроек выполняется одной операцией, ответ — прежний GroupResponse.

`GroupResponse`: id, name, createdByUserId, adminUserId, pendingAdminUserId,
membersCanViewDocuments, status, createdAtUtc, updatedAtUtc.
`GroupDetailsResponse` добавляет members. `GroupListResponse`: items, page,
pageSize, totalCount; элементы списка содержат membersCount и не содержат
pendingAdminUserId. `GroupMemberSummary`: userId, name, isAdmin, role;
`GroupMembershipResponse` дополнительно содержит id и groupId.

Источники DTO и правил — `DiplomaGit/DiplomaGit.Application/Contracts` и
контроллеры `UsersController`/`GroupsController`. Изменение backend-контракта
требует синхронизации каталога и контрактных тестов.

## Проверки и границы подтверждения

[Результаты сквозного прогона 2026-10-06](live-contract-check.md): настоящий
backend и Keycloak, исторические 22 маршрута; успешные операции с S3 пока заблокированы
недоступностью образа MinIO.

`internal/server/contracts_test.go` проверяет все 50 маршрутов через настоящий
HTTP upstream-заглушку и Gateway handler с JWT/JWKS. Проверяются сохранение
методов, пути, имён и значений query-параметров и JSON (включая тело DELETE), multipart и бинарных ответов,
статусов 200/201/204, Location и ETag, удаление X-User-*, обязательность токена
на каждом маршруте и CORS preflight без обращения в backend.

Тела ответов заглушки проверяют прозрачность прокси, а не бизнес-схему .NET DTO.
Существующий `server_test.go` дополнительно проверяет подпись, issuer, audience,
время жизни и отсутствие токенов в логах. Эти проверки не заменяют интеграционный
прогон с Keycloak, PostgreSQL, MinIO и настоящим backend.

Из `authgateway`: `go test ./...` и `go vet ./...`.

## Совместимость с main: приглашения и уведомления

До GW-1 список содержал 31 REST-маршрут и 2 маршрута SignalR (33 пары метод + путь); GW-1 добавил 17 маршрутов документов, файлов и стилей — всего 50.
Прямой POST /groups/{g}/members удалён в backend; вступление выполняется через приглашения.

| Метод | Путь относительно /api/v1 |
| --- | --- |
| GET | /invitations |
| GET | /invitations/{id} |
| POST | /invitations/{id}/accept |
| POST | /invitations/{id}/reject |
| GET, POST | /groups/{g}/invitations |
| POST | /groups/{g}/invitations/{id}/resend |
| POST | /groups/{g}/invitations/{id}/cancel |
| GET | /notifications |
| POST | /notifications/{id}/read |
| GET | /notifications/hub |
| POST | /notifications/hub/negotiate |

Для всех действует проверка realm role user/admin. Только GET hub допускает
access_token в query для браузерного WebSocket; токен проверяется, удаляется
из query и передаётся backend в Authorization. Negotiate требует Authorization.
DTO и бизнес-проверки определены в backend. Создание группы и отправка/повторная отправка приглашений требуют подтверждённого email из валидированного JWT: иначе 403 ProblemDetails с кодом `User.EmailVerificationRequired`. Отмена и чтение новых ограничений не получают. Hub также доставляет `StateChanged` (`id`, `kind`: `Group`/`Document`/`Invitation`/`DocumentComment`, `changedAtUtc`) через личный серверный канал. Payload не содержит данных ресурсов; после события/reconnect клиент перечитывает авторизованный HTTP API. Полный контракт и условия доставки ≤5 секунд: [realtime-state-sync.md](../../../docs/realtime-state-sync.md).
Контрактные тесты используют upstream-заглушку; WebSocket проверяется отдельным
тестом туннеля. Новые маршруты на живом стенде в этой задаче не проверялись.

## Документы, файлы и стили (GW-1)

`d` — UUID документа, `s` — UUID стиля, `g` — UUID группы. Пути относительно `/api/v1`.

| Метод | Путь | Запрос | Успешный ответ |
| --- | --- | --- | --- |
| GET | `/documents` | — | 200 DocumentListItemResponse[] (созданные текущим пользователем) |
| POST | `/documents` | `{ "title": "…", "styleId": null }` | 201 DocumentResponse |
| GET | `/documents/{d}` | — | 200 DocumentDetailsResponse |
| PUT | `/documents/{d}` | `{ "title"?, "styleId"?, "content": { "blocks": [...] } }` | 200 `{ "updated_at_utc": … }` |
| DELETE | `/documents/{d}` | — | 204 |
| GET | `/documents/{d}/file` | — | 200, DOCX, `Content-Disposition` |
| GET | `/documents/{d}/versions` | — | 200 DocumentHistoryResponse |
| POST | `/documents/{d}/versions` | `{ "message": "Введение", "expectedSha256": "…", "expectedHead": null }` | 200 DocumentVersionResponse; 409 при конфликте или дублировании |
| GET | `/documents/{d}/versions/{versionId}/preview` | — | 200 DocumentContent |
| GET | `/documents/{d}/versions/{versionId}/download` | — | 200, DOCX, `Content-Disposition` |
| PUT | `/documents/{d}/style` | `{ "styleId": "UUID" }` | 200 DocumentDetailsResponse |
| GET | `/documents/{d}/users` | — | 200 DocumentUserAccessResponse[] |
| GET | `/documents/{d}/comments` | — | 200 DocumentCommentResponse[] |
| POST | `/documents/{d}/comments` | `{ "commitSha": "…", "blockId": "UUID", "rangeStart": 0, "rangeEnd": 4, "text": "…" }` | 201 DocumentCommentResponse |
| POST | `/documents/{d}/comments/{commentId}/resolve` | — | 200 DocumentCommentResponse |
| POST | `/documents/{d}/comments/{commentId}/reopen` | — | 200 DocumentCommentResponse |
| DELETE | `/documents/{d}/comments/{commentId}` | — | 204 |
| POST | `/documents/{d}/share-links` | `{ "permission": "Comment" }` | 201 DocumentShareLinkResponse |
| GET | `/document-share-links/{token}/claim` | — | 200 DocumentShareLinkClaimResponse |
| GET | `/groups/{g}/documents` | — | 200 DocumentListItemResponse[] |
| POST | `/groups/{g}/documents` | `{ "title": "…", "styleId": null }` | 201 DocumentResponse |
| DELETE | `/groups/{g}/documents/{d}` | — | 204 |
| GET | `/document-styles` | — | 200 DocumentStyleResponse[] |
| POST | `/document-styles` | `{ "name": "…", "definition": {…} }` | 201 DocumentStyleResponse |
| PUT | `/document-styles/{s}` | `{ "name": "…", "definition": {…} }` | 200 DocumentStyleResponse |
| POST | `/groups/{g}/document-styles` | `{ "name": "…", "definition": {…} }` | 201 DocumentStyleResponse |

Выделяемый фрагмент ограничен 10 000 символов в пределах одного текстового блока; сервер сохраняет его полный снимок. Текст самого комментария ограничен 4000 символов.

Тип блока содержимого — `Paragraph`, `Heading1` или `Heading2`. Скачивание DOCX передаётся без изменения тела, `Content-Type` и `Content-Disposition` (контрактный тест сверяет бинарное тело и имя файла). Ответ `share-links` содержит абсолютную ссылку `Link`, которую backend строит из `Request.Host`: за gateway это внутренний адрес backend, поэтому frontend её не использует; исправление относится к backend.

Проверено на локальном стенде 16.10.2026 через фронтенд: создание, чтение, сохранение, скачивание DOCX, список стилей и групповые документы проходят через Gateway.
