# diploma-git

Аналог GitHub/GitLab для совместной подготовки курсовых, дипломных и других учебных работ.

## Состав репозитория

- `DiplomaGit/` — ASP.NET Core API, доменная модель, EF Core и DbUp-миграции.
- `authgateway/` — Go API Gateway с проверкой JWT от Keycloak.
- `compose.yaml` — локальный стенд: backend, gateway, Keycloak, PostgreSQL, MinIO и migrations runner.
- `docs/` — продуктовый и технический контекст команды.
- `AGENTS.md` — постоянные правила работы coding-агентов с репозиторием.

Начни знакомство с проектом с [карты документации](docs/README.md). Команды сборки и запуска находятся в [руководстве разработчика](docs/development.md).
