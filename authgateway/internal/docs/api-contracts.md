# Контракты API через Gateway

Каталог Gateway включает 33 маршрута пользователей, групп, приглашений и уведомлений. Операции документов, документов групп и ссылок доступа реализованы в backend, но не входят в этот список опубликованных контрактов Gateway.

Gateway регистрирует только 33 пары HTTP-метод + путь из `internal/server/routes.go`.
Каждому маршруту назначена политика realm role `user`; глобальный `admin` также
допускается, даже если JWT не содержит `user`. Остальные роли, client roles и
клиентские X-User-* не предоставляют доступ. DTO и бизнес-логика не дублируются.
Новый endpoint backend нужно явно добавить в реестр Gateway и контрактные тесты.
Неизвестный путь возвращает 404, неподдерживаемый метод известного пути — 405;
до маршрутизации внутри `/api` выполняется проверка JWT (401 при ошибке).
Валидный токен без нужной роли на зарегистрированном маршруте получает 403.
Документные маршруты пока не публикуются. Идентификаторы ресурсов проверяет backend.
Подписки пока не проверяются. Групповые роли, членство и владение ресурсом
остаются ответственностью backend. Прямой опубликованный порт backend обходит
политику Gateway; его закрытие является отдельной задачей конфигурации сети.

## Общий контракт

Документные операции уже реализованы в backend, но ещё не зарегистрированы в Gateway (публикация относится к GW-1). При прямом обращении к backend `PUT /api/v1/documents/{id}` и `PUT /api/v1/documents/{id}/style` требуют права изменения: для группового документа его имеют создатель при действующем членстве, текущий администратор и `Manager`. `Reviewer` может читать чужую работу, но получает 403 `Documents.Forbidden` при изменении содержимого или стиля, включая `styleId` в обновлении. Без доступа к документу возвращается 404 `Documents.NotFound`. Отказ не изменяет файл и метаданные. Собственный документ Reviewer и личные документы следуют своим обычным правилам доступа.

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

`internal/server/contracts_test.go` проверяет все 33 маршрута через настоящий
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

Список содержит 31 REST-маршрут и 2 маршрута SignalR (33 пары метод + путь).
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
DTO и бизнес-проверки определены в backend и docs/group-invitations-implementation.md.
Контрактные тесты используют upstream-заглушку; WebSocket проверяется отдельным
тестом туннеля. Новые маршруты на живом стенде в этой задаче не проверялись.
