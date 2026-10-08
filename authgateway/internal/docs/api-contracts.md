# Контракты API через Gateway

Срез backend: `main`, коммит `7f96d59`. Реализованы 22 маршрута пользователей
и групп. Контроллеры документов, документов групп и ссылок доступа пока содержат
`NotImplementedException` и не входят в этот список готовых контрактов.

Gateway — прозрачный прокси: существующий маршрут `/api/*` уже обслуживает эти
контракты. Он не дублирует DTO, валидацию полей или авторизацию ресурсов backend.
Добавление нового backend endpoint под `/api/` не требует отдельного Go handler.
Этот каталог не является allowlist: остальные `/api/*` также передаются backend.

## Общий контракт

- Публичная база локального Gateway: `http://localhost:8080/api/v1`.
- Все запросы требуют исходный `Authorization: Bearer <access-token>`.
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
| PATCH | `/groups/{g}/settings/member-document-visibility` | `{ "membersCanViewDocuments": true }` | 200 GroupResponse |
| POST | `/groups/{g}/administration-transfer` | `{ "targetUserId": "UUID" }` | 200 GroupResponse |
| POST | `/groups/{g}/administration-transfer/accept` | — | 200 GroupResponse |
| POST | `/groups/{g}/administration-transfer/reject` | — | 200 GroupResponse |
| DELETE | `/groups/{g}/administration-transfer` | — | 200 GroupResponse |
| GET | `/groups/{g}/members` | — | 200 GroupMemberSummary[] |
| POST | `/groups/{g}/members` | `{ "userId": "UUID" }` | 201 GroupMembershipResponse |
| GET | `/groups/{g}/members/{u}` | — | 200 GroupMembershipResponse |
| PATCH | `/groups/{g}/members/{u}` | `{ "role": "Reviewer" }` | 200 GroupMembershipResponse |
| DELETE | `/groups/{g}/members/{u}` | — | 204 |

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
backend и Keycloak, все 22 маршрута; успешные операции с S3 пока заблокированы
недоступностью образа MinIO.

`internal/server/contracts_test.go` проверяет все 22 маршрута через настоящий
HTTP upstream-заглушку и Gateway handler с JWT/JWKS. Проверяются сохранение
методов, query и JSON (включая тело DELETE), multipart и бинарных ответов,
статусов 200/201/204, Location и ETag, удаление X-User-*, обязательность токена
на каждом маршруте и CORS preflight без обращения в backend.

Тела ответов заглушки проверяют прозрачность прокси, а не бизнес-схему .NET DTO.
Существующий `server_test.go` дополнительно проверяет подпись, issuer, audience,
время жизни и отсутствие токенов в логах. Эти проверки не заменяют интеграционный
прогон с Keycloak, PostgreSQL, MinIO и настоящим backend.

Из `authgateway`: `go test ./...` и `go vet ./...`.
