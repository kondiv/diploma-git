Интеграция с Keycloak: архитектура и взаимодействие

1. Общая схема

Компоненты:

Frontend  –  приложение (React/Vue/Angular)
Keycloak – сервер аутентификации (OIDC/OAuth2)
Gateway (Go) – API Gateway, проверяет JWT, проксирует запросы
Backend – основной бизнес-сервис (микросервис с бизнес-логикой)


[Frontend] 
    ↓ (1) перенаправление на Keycloak для входа
[Keycloak]
    ↓ (2) возвращает токены (access, refresh)
[Frontend] 
    ↓ (3) запрос к Gateway с Bearer токеном
[Gateway]
    ↓ (4) проверяет JWT, валидирует подпись, срок, аудиторию
    ↓ (5) извлекает sub (user_id) и кладёт в контекст
    ↓ (6) проксирует запрос к Backend, добавляя заголовки X-User-Id, X-User-Email, X-User-Roles
[Backend]
    ↓ (7) обрабатывает запрос, используя user_id для своей логики
    ↓ (8) возвращает ответ
[Gateway]
    ↓
[Frontend]


3. Роли и права доступа

Глобальные роли

- Хранятся в Keycloak (Realm roles).
- Включаются в JWT в поле realm_access.roles.
- Используются для базовой авторизации 


4. Пользователи: где и как хранить?
Keycloak – хранит:

- Учётные данные (email, пароль, верификация, блокировка, MFA).

- Глобальные роли.

- Управляет аутентификацией, регистрацией, восстановлением пароля.

Бэкенд (своя БД) – хранит:

- Бизнес-профиль пользователя: настройки, предпочтения, связи с группами/курсовыми.

- Специфичные для приложения права (роли администраторов групп и т.д.).

- Связь с sub (Keycloak ID) через поле keycloak_id (UNIQUE).

(Совет от ИИ) 
Почему не стоит хранить всех пользователей только в Keycloak:

- Keycloak не предназначен для сложных запросов и связей.

- Хранение бизнес-данных в Keycloak нарушает разделение ответственности и усложняет масштабирование.


5. Структура JWT (access token)

Основные поля, которые использует Gateway и бэкенд:

Поле	            Описание	                                    Где используется
sub	                Уникальный ID пользователя в Keycloak (UUID)	Идентификация пользователя, передаётся в X-User-Id
email	            Email пользователя	                            Передаётся в X-User-Email
preferred_username	Username	                                    Передаётся в X-User-Username
realm_access.roles	Список глобальных ролей	                        Передаётся в X-User-Roles (для бэкенда)
aud	                Аудитория (массив)	                            Gateway проверяет, что содержит my-gateway-client
iss	                Издатель (Issuer)	                            Gateway проверяет, что совпадает KEYCLOAK_ISSUER_URL
exp	                Время истечения	                                Проверяется Gateway
iat	                Время выдачи	                                Для информации


Как Gateway обрабатывает токен:

- Проверяет подпись через JWKS Keycloak.

- Проверяет iss, aud, exp.

- Извлекает sub, email, roles и добавляет их в заголовки прокси-запроса к бэкенду.


6. Взаимодействие между компонентами

6.1. Запрос от фронтенда к Gateway

6.2. Gateway → Бэкенд

После проверки токена Gateway создаёт новый запрос к бэкенду:

GET /orders HTTP/1.1
Host: backend:80
X-User-Id: <sub>
X-User-Email: <email>
X-User-Roles: user,admin
X-Forwarded-Host: gateway
X-Forwarded-Proto: https

Gateway удаляет префикс /api из пути перед отправкой к бэкенду.

6.3. Бэкенд → Gateway
Бэкенд возвращает ответ (JSON), Gateway передаёт его клиенту без изменений.



Как это будет работать в вашей системе
Пользователь регистрируется через Keycloak — заполняет username, email, firstName, lastName и, возможно, avatar_url (если вы добавите это поле в форму регистрации).

При первом запросе к вашему бэкенду через Gateway:

Бэкенд получает X-User-Id (sub), X-User-Email, X-User-Username и X-User-Roles.

Если avatar_url сохранён в Keycloak, вы можете получить его через UserInfo endpoint (/realms/myrealm/protocol/openid-connect/userinfo) или если Gateway добавляет его в заголовки.

Бэкенд создаёт запись в своей таблице users с полями:

keycloak_id = X-User-Id

email = X-User-Email

login = X-User-Username

avatar_url = (если передаётся через заголовок или отдельным запросом)

name = можно позже запросить из Keycloak (firstName + lastName)