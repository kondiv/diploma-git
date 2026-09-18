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

CI выполняет те же restore/build для изменений внутри `DiplomaGit/**`.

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

Проверки: `npm run lint` и `npm run build`. Dev-сервер Vite поднимается на `http://localhost:5173`. Структура и соглашения фронтенда описаны в `front/react/README.md`. Каталог `front/landing/` хранит исходный HTML-макет лендинга и не является частью сборки.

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

## Ветки и CI

- Основная ветка — `main`.
- Feature-ветка должна быть актуальна относительно `origin/main`; CI проверяет отставание.
- CI также собирает .NET-решение и Docker Compose.
- Существующие имена рабочих веток используют формат вида `dg/30`; следуй задаче команды, а не создавай ветку без запроса.

## Соглашения для новых функций

1. Сначала зафиксируй бизнес-инварианты и права доступа.
2. Спроектируй доменную модель независимо от HTTP и EF Core.
3. Определи контракты API и коды ошибок.
4. Добавь EF-конфигурации и новый нумерованный DbUp-скрипт.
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
