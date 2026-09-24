# Разработка

## Требования окружения

- .NET SDK 10.x;
- Go 1.22+;
- Docker с Compose;
- Git CLI в runtime-контейнере backend после начала реализации версионности документов;
- доступные порты 5000, 5433, 9000, 9001, 8080 и 8081 для полного локального стенда.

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

Для compile-time маппинга используется Mapperly под Apache-2.0: сгенерированный код проверяется компилятором и не использует runtime reflection. AutoMapper 15+ намеренно не используется, потому что его бесплатная Community-лицензия зависит от выручки, внешнего финансирования и типа организации. FluentValidation под Apache-2.0 применяется в Application для проверки составной внешней идентичности, но не заменяет `UserRules`: простые входные значения проверяются правилами напрямую, а Domain остаётся самодостаточным и повторно защищает инварианты исключениями. Unit-тесты используют Moq вместо локальных fake-реализаций.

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

## Полный стенд

Из корня репозитория:

```powershell
docker compose config
docker compose build
docker compose up
```

Сервисы:

- Gateway: `http://localhost:8080`, health check `/healthz`;
- Keycloak: `http://localhost:8081`;
- backend: `http://localhost:5000`;
- PostgreSQL: `localhost:5433`;
- MinIO API: `http://localhost:9000`;
- MinIO Console: `http://localhost:9001`.

`docker compose up` применяет DbUp-миграции перед запуском backend. Полный запуск требует Docker images и может занимать заметное время; для локальной правки контрактов обычно достаточно `dotnet build`.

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
