# Gateway и Keycloak

Каталог 50 реализованных backend-маршрутов и границы контрактных тестов:
[Контракты API через Gateway](api-contracts.md).

## Контракт с backend

Gateway публикует явный список 50 маршрутов пользователей, групп, приглашений, уведомлений, документов и стилей под `/api/v1`
(см. `internal/server/routes.go`). Для каждого нужна realm role `user` или `admin`
из проверенного JWT; иначе возвращается 403. Незарегистрированные маршруты
получают 404, неподдерживаемые методы — 405 после успешной аутентификации.
CORS preflight обрабатывается отдельно и не передаётся backend.

Gateway проверяет RS256-подпись через JWKS, точное совпадение
`iss`, наличие `KEYCLOAK_AUDIENCE` в `aud` (строка или массив), обязательный `exp`
и ограничение `nbf`, если оно задано. `azp` не заменяет audience.
Отсутствующий, неоднозначный или невалидный bearer-токен отклоняется с `401`
до обращения к backend. Rate limiting, CORS и security headers сохраняются.

После проверки Gateway передаёт исходный `Authorization: Bearer <access-token>`.
Новый JWT не создаётся. Передача обязательна: настройка `FORWARD_ORIGINAL_TOKEN`
удалена; старое значение переменной окружения больше не влияет на поведение.
Все клиентские заголовки `X-User-*` удаляются без учёта регистра и не создаются заново.
Путь сохраняется: `/api/v1/users/me` приходит в backend как `/api/v1/users/me`.
Прежнее удаление префикса `/api` больше не выполняется; клиентам нужно использовать
публичные пути backend без дополнительного префикса `/api`.

.NET backend независимо проверяет подпись через JWKS, issuer, audience и срок
действия, затем извлекает `iss`, `sub`, `preferred_username`, `email`, `email_verified`
из валидированного ClaimsPrincipal. Пара `iss + sub` связывает внешнюю идентичность
с локальным UUIDv7 пользователя. `X-User-*` не является контрактом идентичности.

Токены передаются только в Authorization, не в URL. Логи Gateway не включают
заголовки, JWT или query string; ошибки валидации и прокси не раскрывают токен.

## Audience и контейнерные адреса

Для локального стенда согласованы:

| Настройка | Значение |
| --- | --- |
| Keycloak scope `gateway-audience`, audience mapper | `my-gateway-client` в access token `aud` |
| Gateway `KEYCLOAK_AUDIENCE` | `my-gateway-client` |
| Backend `Jwt:Audience` / `Jwt__Audience` | `my-gateway-client` |
| Публичный issuer | `http://localhost:8081/realms/myrealm` |
| Gateway `KEYCLOAK_JWKS_URL` | `http://keycloak:8080/realms/myrealm/protocol/openid-connect/certs` |
| Backend `Jwt:Authority` | `http://keycloak:8080/realms/myrealm` |

Scope включён в default scopes клиента. При смене аудитории нужно согласованно
изменить mapper и обе проверки, затем получить новый токен.

`KC_HOSTNAME` закрепляет публичный issuer, а `KC_HOSTNAME_BACKCHANNEL_DYNAMIC=true`
позволяет discovery отдавать backend доступные внутренние адреса JWKS.
См. [настройки hostname Keycloak](https://www.keycloak.org/server/hostname).
HTTP и `Jwt__RequireHttpsMetadata=false` предназначены для локального Compose;
в production используются HTTPS и проверка HTTPS metadata.

## Роли и профиль

В `myrealm.json` явно объявлены realm roles:

- `user` включена в `default-roles-myrealm` и выдаётся обычным новым пользователям;
- `admin` предназначена разработчикам и включает `user`, но не входит в default role;
- группа `/developers` назначает `admin` своим участникам и не является default group.

В export нет пользовательских аккаунтов. Назначение разработчика: в realm
`myrealm` открыть Users → нужный пользователь → Groups → Join → `developers`.
Аккаунт администратора Keycloak в master realm сам по себе не получает роль
администратора DiplomaGit. Роли доступны в `realm_access.roles` access token.

Глобальный admin не равен `AdminUserId` группы, `Manager` или `Reviewer`.
По принятому решению `admin` имеет полный доступ ко всем ресурсам и операциям
DiplomaGit независимо от владельца, членства и групповой роли, включая чтение
содержимого файлов, скачивание, изменение, удаление и управление доступом.
Ограничений приватности содержимого для `admin` нет.

Keycloak выдаёт `admin` в `realm_access.roles`; описание роли в export фиксирует
её назначение, но не является исполняемой политикой доступа. Backend должен после
собственной JWT-валидации разрешать все операции для этой realm role. Эта проверка
в backend пока не реализована и относится к зоне ответственности команды backend.
Gateway продолжает проверять JWT и применять пограничные политики для всех ролей.
Роль приложения не предоставляет административный доступ к самому Keycloak или
инфраструктуре; роли `realm-management` для неё не назначаются.

`avatar_url` удалён из декларативного User Profile. Аватары DiplomaGit продолжают
работать через backend и S3/MinIO, локальный профиль хранит `AvatarKey`.

## Обновление существующего realm

Compose импортирует корневой `myrealm.json` при создании realm. Импорт при запуске
пропускает уже существующий realm: перезапуска контейнера недостаточно.
Для действующего стенда примените через Admin Console или Admin API:

1. Создайте роли `user`, `admin`; включите `user` в composite `admin`.
2. Добавьте `user` в composite `default-roles-myrealm`. Для аккаунтов без default
   role назначьте `user` явно; не назначайте `admin` всем пользователям.
3. Создайте `developers`, назначьте ей `admin`, добавьте только разработчиков.
4. В Realm settings → User profile удалите `avatar_url`; удалите сохранённые
   значения этого атрибута из существующих пользователей через Admin API.
5. Проверьте default scope `gateway-audience` и получите новые access tokens.

Не удаляйте volume Keycloak ради применения конфигурации: это уничтожит аккаунты.

Если после регистрации фронтенд показывает «Не удалось загрузить профиль» и
`GET /api/v1/users/me` возвращает `403`, проверьте наличие `user` именно в
`realm_access.roles` access token. Открытие формы входа само по себе не проверяет
доступ к API. В существующем realm могут отсутствовать роли из обновлённого
`myrealm.json`: восстановите `user` и её включение в `default-roles-myrealm`
по шагам выше. После исправления выйдите из приложения и войдите заново, чтобы
получить новый токен; уже выданный JWT не меняется. Не отключайте проверку ролей
в Gateway и не назначайте обычным пользователям `admin`.

## Проверки

Из `authgateway` выполните `go test ./...` и `go vet ./...`.
Тесты поднимают локальный JWKS и upstream с независимой JWT-проверкой. Они проверяют
неизменность Authorization и URL, удаление всех X-User-*, отказ для отсутствующего,
просроченного, неверно подписанного токена, неверных iss/aud, запрет azp-only,
обязательность exp, nbf и отсутствие токена в логах/ответах, включая сбой upstream.

Проверка реального стенда: запустите `docker compose config`, затем
`docker compose up --build`; получите access token клиента `my-gateway-client`
и вызовите `GET http://localhost:8080/api/v1/users/me` с Authorization.
Ожидается `200` с локальным профилем после повторной проверки JWT backend.
Без токена ожидается `401`. Подставленные `X-User-Id`/`X-User-Roles` не должны
изменять возвращаемую идентичность. Не сохраняйте токен в истории команд или логах.

Регистрация, подтверждение email и восстановление пароля включены в export realm. SMTP, адреса окружения, точные callback URI и применение к существующему realm: [инструкция GW-2](../../../docs/email-verification.md). Живая доставка писем пока не подтверждена.
