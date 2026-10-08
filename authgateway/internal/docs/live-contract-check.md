# Сквозная проверка Gateway → backend, 2026-10-06

Проверен backend `7f96d59` в ветке `contracts-gateway`. Собраны Docker images
Gateway, backend и миграций; миграции применены успешно. Запросы выполнены через
`http://localhost:8080/api/v1` с access tokens настоящего Keycloak. Прохождение
подтверждено логами Gateway и backend. Браузерный фронтенд не участвовал.

## Результат

Выполнено 30 запросов, охватывающих все 22 готовых маршрута (повторные операции
нужны для передачи администрирования и негативных сценариев). 28 запросов дали
ожидаемый статус; два сценария с аватарами не подтвердили успешную работу.
Проверены JSON-ответы и основные поля профиля, групп и членства, изменение имени,
роли Reviewer, видимости документов и adminUserId/pendingAdminUserId при передаче.
Это не исчерпывающая проверка всех полей и всех комбинаций ошибок каждого endpoint.

| Маршрут относительно /api/v1 | Фактический статус |
| --- | --- |
| GET /users/me | 200 |
| PATCH /users/me | 200 |
| GET /users/{id} | 200 |
| GET /users/{id}/groups (свой профиль) | 200 |
| PUT /users/me/avatar | **503 — upstream timeout** |
| GET /users/{id}/avatar после неудачной загрузки | **404 — User.AvatarNotFound** |
| DELETE /users/me/avatar (аватар отсутствует) | 204 |
| POST /groups | 201 |
| GET /groups?search=Contract&page=1&pageSize=10 | 200 |
| GET /groups/{id} | 200 |
| PATCH /groups/{id} | 200 |
| DELETE /groups/{id} с confirmationName | 200 |
| PATCH /groups/{id}/settings/member-document-visibility | 200 |
| POST /groups/{id}/administration-transfer | 200 |
| DELETE /groups/{id}/administration-transfer | 200 |
| POST /groups/{id}/administration-transfer/reject | 200 |
| POST /groups/{id}/administration-transfer/accept | 200 |
| GET /groups/{id}/members | 200 |
| POST /groups/{id}/members | 201 |
| GET /groups/{id}/members/{userId} | 200 |
| PATCH /groups/{id}/members/{userId} | 200 |
| DELETE /groups/{id}/members/{userId} | 204 |

Негативные сценарии: пустое имя группы → 400 с errors.Name; отсутствующая группа
→ 404 Groups.NotFound; список групп другого пользователя → 403 Groups.Forbidden;
отсутствующий/некорректный bearer-токен → 401 от Gateway.

## Ограничение хранилища

MinIO запустить не удалось: manifest inspect для quay.io/minio/minio:latest
вернул no such manifest. Проверенная фиксированная версия в Quay также недоступна,
Docker Hub для неё вернул denied/unauthorized. Backend запущен через --no-deps
без MinIO, с штатным S3__ServiceUrl=http://minio:9000. Compose не изменялся.

Загрузка дошла до backend, но через 15 секунд Gateway вернул
`{"error":"upstream timeout"}` со статусом 503; backend зарегистрировал отмену
запроса (499). Аватар не сохранён, поэтому последующий 404 ожидаем в этом состоянии,
но не подтверждает успешную выдачу изображения. Удаление существующего объекта
из S3 тоже не проверено. Нужен доступный MinIO и повтор трёх аватарных операций.

## Тестовые данные

Созданы два отдельных временных пользователя Keycloak и одна тестовая группа.
Группа удалена через API, временные аккаунты удалены из Keycloak (204), локальные
профили удалены из PostgreSQL по точной паре issuer + subject. Существующие
пользователи и группы не использовались в изменяющих запросах. Токены не включены
в отчёт. Контроллеры документов с NotImplementedException не проверялись.
