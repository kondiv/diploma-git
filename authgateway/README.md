# Gateway: путь запроса и ответа

Gateway проверяет входящие HTTP-запросы и проксирует разрешённые маршруты в
ASP.NET Core backend. Бизнес-операции и проверка доступа к конкретному ресурсу
выполняются в backend.

## Схема

```mermaid
sequenceDiagram
    participant F as Frontend в браузере
    participant N as Nginx / Vite
    participant G as Gateway
    participant B as Backend
    F->>N: /api/v1/... + Bearer-токен
    N->>G: Запрос
    G->>G: Rate limit, JWT, маршрут, роль
    alt Проверки пройдены
        G->>B: Исходный метод, путь, тело и токен
        B->>B: Проверка JWT, прав на ресурс и бизнес-логика
        B-->>G: HTTP-статус, заголовки, тело
        G-->>N: Ответ
    else Запрос отклонён Gateway
        G-->>N: Ошибка без обращения к backend
    end
    N-->>F: Ответ для обработки интерфейсом
```

Схема описывает запуск через frontend proxy: в Docker это Nginx, при разработке —
Vite. При явно заданном адресе Gateway frontend может обращаться к нему напрямую;
тогда origin frontend должен быть разрешён настройкой CORS. Для входа браузер
отдельно обращается к Keycloak и получает access token.

## 1. Frontend отправляет запрос

Например, изменение имени:

```http
PATCH /api/v1/users/me
Authorization: Bearer <access-token>
Content-Type: application/json

{"displayName":"Алексей"}
```

В локальном Docker-стенде браузер обращается к `http://localhost:4000/api/v1/users/me`.
Nginx передаёт запрос на `http://gateway:8080/api/v1/users/me`.
Frontend не требуется знать внутренний адрес backend.

## 2. Gateway проверяет запрос

Порядок подключения middleware задан в [server.go](internal/server/server.go):

1. Общая цепочка: определение IP, логирование, обработка паник, защитные заголовки и CORS.
2. Для `/api` — ограничение частоты запросов.
3. Проверка JWT: подпись через JWKS, issuer, audience, срок действия и наличие `sub`.
4. Выбор разрешённой пары HTTP-метод + путь из [routes.go](internal/server/routes.go).
5. Проверка realm role маршрута. Текущие маршруты допускают `user` либо `admin`.

При отказе запрос не достигает backend: например, `401` означает отсутствие или
невалидность токена, `403` — недостаточную роль, `429` — превышение лимита.
После прохождения аутентификации неизвестный маршрут получает `404`, неподдерживаемый
метод — `405`. CORS preflight обрабатывается отдельно. `/healthz` не требует JWT.

**Оставшееся ограничение (GW-5):** текущие `RealIP` и rate limiter доверяют
forwarded-заголовкам без настройки доверенных прокси. Подмена IP пока не устранена.

## 3. Gateway передаёт запрос backend

[gateway_handler.go](internal/handlers/gateway_handler.go) использует
`httputil.NewSingleHostReverseProxy`. Адрес назначения берётся из `BACKEND_URL`.
В Compose пример выше направляется на:

```text
http://diplomagit:5000/api/v1/users/me
```

Метод, путь, query-параметры и тело передаются дальше; `/api` не отрезается.
Исходный `Authorization` сохраняется, новый JWT не создаётся. Клиентские
`X-User-*` удаляются, forwarded-заголовки формируются прокси. Служебные заголовки
соединения обрабатываются стандартным ReverseProxy.

Gateway не разбирает JSON изменения профиля и не меняет имя: это делает backend.

## 4. Backend выполняет операцию

Backend независимо проверяет JWT, определяет пользователя и проверяет полномочия
на ресурс: например, членство в группе и право редактировать документ.
Затем выполняет бизнес-операцию и формирует HTTP-ответ.

## 5. Ответ возвращается frontend

Gateway передаёт статус и тело ответа backend обратно через frontend proxy.
Это может быть JSON, ответ без тела или бинарный файл с `Content-Type` и
`Content-Disposition`. Заголовки `Server` и `X-Powered-By` удаляются.

Если соединение с backend не удалось, Gateway возвращает `502`. Если превышен
`PROXY_TIMEOUT_SECONDS` (по умолчанию 15 секунд), текущий `http.TimeoutHandler`
возвращает `503`. Эта обёртка буферизует обычный ответ; её ограничения для файловых
операций предстоит проработать в GW-4. Истечение тайм-аута само по себе не гарантирует
откат операции, которую backend уже успел выполнить.

Frontend получает ответ своего запроса и обновляет интерфейс либо показывает ошибку.

## SignalR / WebSocket

Для `/api/v1/notifications/hub` предусмотрен upgrade до WebSocket. Браузер может
передать токен в `access_token` query-параметре: middleware валидирует его,
переносит в `Authorization` и удаляет из query перед проксированием.
Это исключение не распространяется на обычные API-маршруты.

После upgrade соединение остаётся открытым для двустороннего обмена сообщениями;
обычный proxy timeout к нему не применяется. Проверка JWT при установлении
соединения не является постоянной повторной проверкой токена на каждом сообщении.

## Связанные документы

- [Контракты API](internal/docs/api-contracts.md).
- [Интеграция Keycloak и JWT](internal/docs/keycloak-integration.md).
- [Архитектура проекта](../docs/architecture.md).
- [Запуск и проверки](../docs/development.md).
