# Приглашения и уведомления: итог реализации и ревью

## Реализовано

- Приглашения по нормализованному email, адресные ссылки, принятие только подтверждённым адресатом, запрет приглашать себя и существующих участников.
- Срок: integer 1–30 дней, null означает бессрочно, значение по умолчанию 3. Лимита участников нет.
- Уведомление только о приглашении/явной повторной отправке; ответ, отмена и истечение только отмечают существующую запись прочитанной.
- Request/response DTO и FluentValidation-валидаторы разделены по файлам. Пагинация проверяется RequestValidationFilter до action.
- InvitationRepository и NotificationRepository разделены; группы/членство читаются через IGroupRepository, пользователи — через IUserRepository; общий UnitOfWork сохраняет атомарность с Serializable и возвращает общую Persistence.ConcurrencyConflict.
- CollaborationMapper использует Mapperly; эффективный статус и URL передаются дополнительными параметрами; генератор ссылки возвращает ErrorOr<string>.
- Quartz заменяет собственный BackgroundService: NotificationDeliveryJob каждые 2 секунды доставляет события, ExpiredInvitationsCleanupJob каждую минуту удаляет истёкшие ожидающие приглашения; обе обрабатывают по 100 записей и запрещают одновременный запуск одной джобы.
- Публичные controller methods имеют XML summary. Сжатые if/try/catch и проверки nullable через is {} заменены читаемым кодом.
- Каталоговые enum CHECK удалены из EF; новый скрипт снимает их также с существующих таблиц. FK, единственный Manager, сроки и прочие ограничения целостности сохранены.

## Пояснения к комментариям

- HubPath /api/v1/notifications/hub — авторизованный SignalR WebSocket endpoint, не REST-операция OpenAPI. Он не отображается в Scalar как обычный HTTP action.
- NotificationsHub получает локальную идентичность из валидированного JWT, выбирает личную группу соединения на сервере и привязывает приглашения после синхронизации подтверждённого email. Клиент не может выбрать чужой UserId.
- Браузерный WebSocket не позволяет установить Authorization вручную, поэтому backend читает access_token только на точном пути hub при отсутствии заголовка. Проверка подписи, issuer/audience и срока JWT не отключается. Gateway проверяет токен отдельно.
- Program.cs остаётся composition root для маршрутов; детали MapHub вынесены в MapNotificationEndpoints, путь используется из общей константы.
- Пользовательские OpenAPI schema transformers удалены по запросу владельца; стандартная схема может отражать ограничения менее точно. Реальные JSON/FV-правила сохранены.
- UTC-момент передаётся в Domain намеренно: это даёт согласованную проверку срока одной операции и тесты точной границы без sleeps. Application использует TimeProvider.
- Очистка сохраняет принятые, отклонённые и отменённые приглашения. Просроченные ожидающие записи удаляются физически, их уведомления остаются прочитанными. До удаления принятие даёт 409, после удаления старый URL/ID даёт 404; нужна новая отправка.
- Quartz.Extensions.Hosting 3.15.1 добавлен по запросу владельца для общего планировщика. Он запускает scheduler в жизненном цикле host; собственных фоновых циклов больше нет.

## AAA во всех тестах

- Все .NET-методы Fact/Theory имеют явные Arrange, Act, Assert.
- Проверяемые вызовы и Record.Exception/Record.ExceptionAsync находятся в Act; Assert и Verify моков — в Assert.
- Промежуточные состояния сохранены отдельными значениями, чтобы перенос проверок не ослаблял сценарии.
- Go-тесты имеют AAA, включая каждый subtest табличного теста; ошибки подготовки сетевого стенда обрабатываются сразу.
- Новые тесты покрывают атомарную очистку, сохранение флага доставки при транспортной ошибке и отказ фильтра по неверной пагинации.

## Уточнения по последним комментариям

- ITransactionRunner удалён. IUnitOfWork расширен ExecuteAsync; его отдельная реализация UnitOfWork обрабатывает SaveChanges, Serializable-транзакцию, commit/rollback и очистку tracked state. Вложенный Execute возвращает явную ошибку. Обычный SaveChanges внутри явной транзакции не фиксирует её целиком.
- Ошибки профиля при конкурентной вставке и единственного Manager сохранены. Неожиданные исключения и отмена распространяются после rollback; rollback использует CancellationToken.None.
- UnitOfWork-тесты проверяют успешный commit, rollback по бизнес-ошибке и конфликту, отсутствие commit при промежуточном сохранении и отказ от вложенного Execute. Транзакционный менеджер mock; это не тест реальной PostgreSQL.
- CollaborationService явно реализует ICollaborationService, наследующий IInvitationService/INotificationService. DI регистрирует один общий scoped-экземпляр через интерфейс; потребители продолжают использовать узкие интерфейсы.
- Type GroupInvitation получен через InvitationType.GroupInvitation.ToString(); шаблон RU-заголовка вынесен в InvitationMessageTemplates. Новых библиотек нет.
- PublicAppUrl localhost:3000 находится только в Development: это frontend из Compose. В production необходим реальный Invitations__PublicAppUrl; общая настройка пустая и проверяется при старте.
- Link generator возвращает ErrorOr<string>; ошибочный ID/конфигурация не превращаются в успешный DTO, ошибка сценария приводит к rollback.
- InvitationRepository больше не читает группы, членство и пользователей. Для групп используется существующий GetAsync с понятным groupId; поиск профилей перенесён в IUserRepository. LINQ query expression и цепочка Where/Join/Any обе переводятся EF в SQL; выбрана единая запись методами.
- Оба schema transformer удалены вместе с регистрацией. Это изменения схемы документации и генерации клиентов, не ослабление runtime-валидации.

## Выполненные проверки

- dotnet restore — успешно.
- dotnet build --configuration Release — успешно, 0 предупреждений и ошибок.
- dotnet test --configuration Release --no-build — 116 тестовых случаев прошли, пропусков нет.
- go test ./... — успешно.
- go vet ./... — успешно.
- dotnet format whitespace --no-restore для изменённого кода и всех .NET-тестов — успешно.
- Синтаксический аудит .NET-тестовых методов: AAA-блоки в правильном порядке, Assert до блока Assert нет.

## Ограничения

- Миграции на реальной PostgreSQL не применялись и не проверены: доступ к Docker был запрещён, запуск вне песочницы ранее не разрешён пользователем.
- Живой SignalR hub с Keycloak/PostgreSQL/браузером не проверялся. Go-тест проверяет WebSocket-прокси; unit-тест доставки использует mock клиента.
- Quartz использует локальное расписание в памяти. Восстанавливаемые состояния хранятся в PostgreSQL. Несколько backend-экземпляров требуют отдельного решения для scheduler/backplane.
- Frontend-страница `/invitations/:id`, вход с возвратом и явное принятие/отклонение реализованы в UI-6 (#72); колокольчик с журналом и SignalR — в UI-7 (#73). Сквозной прогон выполнен на локальном стенде 16.10.2026: отправка → ссылка → вход → принятие → Member, онлайн-доставка `NotificationChanged`.
- Keycloak, регистрация, подтверждение email и правило для неподтверждённого создателя/отправителя не изменялись. SMTP и пользовательский сценарий подтверждения — отдельная задача.
- Все новые изменения схемы объединены в один скрипт 20261005_000521_invitations_and_notifications.sql: он снимает каталоговые enum CHECK с групп и участников и создаёт приглашения/уведомления сразу с итоговой схемой. Дополнительный скрипт правок удалён; исторические скрипты групп не переписаны. DbUp не повторяет уже применённый скрипт автоматически; для локальной проверки нужна чистая/пересозданная БД.
- Публикация backend-изменений связана с [задачей dg-54](https://github.com/kondiv/diploma-git/issues/54). Фиксация и push текущей ветки выполняются по явному запросу владельца.


## Изменённые файлы

- [authgateway/internal/handlers/gateway_handler.go](../authgateway/internal/handlers/gateway_handler.go)
- [authgateway/internal/middleware/keycloak_auth.go](../authgateway/internal/middleware/keycloak_auth.go)
- [authgateway/internal/middleware/logging.go](../authgateway/internal/middleware/logging.go)
- [authgateway/internal/server/server_test.go](../authgateway/internal/server/server_test.go)
- [DiplomaGit/DiplomaGit.Application/Collaboration/CollaborationMapper.cs](../DiplomaGit/DiplomaGit.Application/Collaboration/CollaborationMapper.cs)
- [DiplomaGit/DiplomaGit.Application/Collaboration/CollaborationService.cs](../DiplomaGit/DiplomaGit.Application/Collaboration/CollaborationService.cs)
- [DiplomaGit/DiplomaGit.Application/Collaboration/ICollaborationService.cs](../DiplomaGit/DiplomaGit.Application/Collaboration/ICollaborationService.cs)
- [DiplomaGit/DiplomaGit.Application/Collaboration/IInvitationCleanupService.cs](../DiplomaGit/DiplomaGit.Application/Collaboration/IInvitationCleanupService.cs)
- [DiplomaGit/DiplomaGit.Application/Collaboration/IInvitationLinkGenerator.cs](../DiplomaGit/DiplomaGit.Application/Collaboration/IInvitationLinkGenerator.cs)
- [DiplomaGit/DiplomaGit.Application/Collaboration/IInvitationRepository.cs](../DiplomaGit/DiplomaGit.Application/Collaboration/IInvitationRepository.cs)
- [DiplomaGit/DiplomaGit.Application/Collaboration/IInvitationService.cs](../DiplomaGit/DiplomaGit.Application/Collaboration/IInvitationService.cs)
- [DiplomaGit/DiplomaGit.Application/Collaboration/INotificationRepository.cs](../DiplomaGit/DiplomaGit.Application/Collaboration/INotificationRepository.cs)
- [DiplomaGit/DiplomaGit.Application/Collaboration/INotificationService.cs](../DiplomaGit/DiplomaGit.Application/Collaboration/INotificationService.cs)
- [DiplomaGit/DiplomaGit.Application/Collaboration/InvitationCleanupService.cs](../DiplomaGit/DiplomaGit.Application/Collaboration/InvitationCleanupService.cs)
- [DiplomaGit/DiplomaGit.Application/Collaboration/InvitationErrors.cs](../DiplomaGit/DiplomaGit.Application/Collaboration/InvitationErrors.cs)
- [DiplomaGit/DiplomaGit.Application/Collaboration/InvitationMessageTemplates.cs](../DiplomaGit/DiplomaGit.Application/Collaboration/InvitationMessageTemplates.cs)
- [DiplomaGit/DiplomaGit.Application/Collaboration/Validation/GetGroupInvitationsRequestValidator.cs](../DiplomaGit/DiplomaGit.Application/Collaboration/Validation/GetGroupInvitationsRequestValidator.cs)
- [DiplomaGit/DiplomaGit.Application/Collaboration/Validation/GetNotificationsRequestValidator.cs](../DiplomaGit/DiplomaGit.Application/Collaboration/Validation/GetNotificationsRequestValidator.cs)
- [DiplomaGit/DiplomaGit.Application/Collaboration/Validation/ResendInvitationRequestValidator.cs](../DiplomaGit/DiplomaGit.Application/Collaboration/Validation/ResendInvitationRequestValidator.cs)
- [DiplomaGit/DiplomaGit.Application/Collaboration/Validation/SendInvitationRequestValidator.cs](../DiplomaGit/DiplomaGit.Application/Collaboration/Validation/SendInvitationRequestValidator.cs)
- [DiplomaGit/DiplomaGit.Application/Common/Errors/PersistenceErrors.cs](../DiplomaGit/DiplomaGit.Application/Common/Errors/PersistenceErrors.cs)
- [DiplomaGit/DiplomaGit.Application/Common/Interfaces/IUnitOfWork.cs](../DiplomaGit/DiplomaGit.Application/Common/Interfaces/IUnitOfWork.cs)
- DiplomaGit/DiplomaGit.Application/Contracts/Groups/Requests/AddGroupMemberRequest.cs — удалён или заменён новым компонентом.
- [DiplomaGit/DiplomaGit.Application/Contracts/Invitations/Requests/GetGroupInvitationsRequest.cs](../DiplomaGit/DiplomaGit.Application/Contracts/Invitations/Requests/GetGroupInvitationsRequest.cs)
- [DiplomaGit/DiplomaGit.Application/Contracts/Invitations/Requests/ResendInvitationRequest.cs](../DiplomaGit/DiplomaGit.Application/Contracts/Invitations/Requests/ResendInvitationRequest.cs)
- [DiplomaGit/DiplomaGit.Application/Contracts/Invitations/Requests/SendInvitationRequest.cs](../DiplomaGit/DiplomaGit.Application/Contracts/Invitations/Requests/SendInvitationRequest.cs)
- [DiplomaGit/DiplomaGit.Application/Contracts/Invitations/Responses/InvitationResponse.cs](../DiplomaGit/DiplomaGit.Application/Contracts/Invitations/Responses/InvitationResponse.cs)
- [DiplomaGit/DiplomaGit.Application/Contracts/Notifications/Requests/GetNotificationsRequest.cs](../DiplomaGit/DiplomaGit.Application/Contracts/Notifications/Requests/GetNotificationsRequest.cs)
- [DiplomaGit/DiplomaGit.Application/Contracts/Notifications/Responses/NotificationListResponse.cs](../DiplomaGit/DiplomaGit.Application/Contracts/Notifications/Responses/NotificationListResponse.cs)
- [DiplomaGit/DiplomaGit.Application/Contracts/Notifications/Responses/NotificationResponse.cs](../DiplomaGit/DiplomaGit.Application/Contracts/Notifications/Responses/NotificationResponse.cs)
- [DiplomaGit/DiplomaGit.Application/Groups/GroupService.cs](../DiplomaGit/DiplomaGit.Application/Groups/GroupService.cs)
- [DiplomaGit/DiplomaGit.Application/Groups/IGroupRepository.cs](../DiplomaGit/DiplomaGit.Application/Groups/IGroupRepository.cs)
- [DiplomaGit/DiplomaGit.Application/Groups/IGroupService.cs](../DiplomaGit/DiplomaGit.Application/Groups/IGroupService.cs)
- [DiplomaGit/DiplomaGit.Application/Groups/Validation](../DiplomaGit/DiplomaGit.Application/Groups/Validation)
- [DiplomaGit/DiplomaGit.Application/Users/Interfaces/IUserRepository.cs](../DiplomaGit/DiplomaGit.Application/Users/Interfaces/IUserRepository.cs)
- [DiplomaGit/DiplomaGit.Domain/Common/Entity.cs](../DiplomaGit/DiplomaGit.Domain/Common/Entity.cs)
- [DiplomaGit/DiplomaGit.Domain/Documents/Document.cs](../DiplomaGit/DiplomaGit.Domain/Documents/Document.cs)
- [DiplomaGit/DiplomaGit.Domain/Documents/DocumentTemplate.cs](../DiplomaGit/DiplomaGit.Domain/Documents/DocumentTemplate.cs)
- [DiplomaGit/DiplomaGit.Domain/Groups/Group.cs](../DiplomaGit/DiplomaGit.Domain/Groups/Group.cs)
- [DiplomaGit/DiplomaGit.Domain/Groups/GroupConstraints.cs](../DiplomaGit/DiplomaGit.Domain/Groups/GroupConstraints.cs)
- [DiplomaGit/DiplomaGit.Domain/Groups/GroupInvitation.cs](../DiplomaGit/DiplomaGit.Domain/Groups/GroupInvitation.cs)
- [DiplomaGit/DiplomaGit.Domain/Groups/InvitationStatus.cs](../DiplomaGit/DiplomaGit.Domain/Groups/InvitationStatus.cs)
- [DiplomaGit/DiplomaGit.Domain/Notifications/InvitationType.cs](../DiplomaGit/DiplomaGit.Domain/Notifications/InvitationType.cs)
- [DiplomaGit/DiplomaGit.Domain/Notifications/Notification.cs](../DiplomaGit/DiplomaGit.Domain/Notifications/Notification.cs)
- [DiplomaGit/DiplomaGit.Infrastructure/DependencyInjection.cs](../DiplomaGit/DiplomaGit.Infrastructure/DependencyInjection.cs)
- [DiplomaGit/DiplomaGit.Infrastructure/Invitations/InvitationLinkGenerator.cs](../DiplomaGit/DiplomaGit.Infrastructure/Invitations/InvitationLinkGenerator.cs)
- [DiplomaGit/DiplomaGit.Infrastructure/Invitations/InvitationLinkOptions.cs](../DiplomaGit/DiplomaGit.Infrastructure/Invitations/InvitationLinkOptions.cs)
- [DiplomaGit/DiplomaGit.Infrastructure/Persistence/AppDbContext.cs](../DiplomaGit/DiplomaGit.Infrastructure/Persistence/AppDbContext.cs)
- [DiplomaGit/DiplomaGit.Infrastructure/Persistence/Configurations/GroupConfiguration.cs](../DiplomaGit/DiplomaGit.Infrastructure/Persistence/Configurations/GroupConfiguration.cs)
- [DiplomaGit/DiplomaGit.Infrastructure/Persistence/Configurations/GroupInvitationConfiguration.cs](../DiplomaGit/DiplomaGit.Infrastructure/Persistence/Configurations/GroupInvitationConfiguration.cs)
- [DiplomaGit/DiplomaGit.Infrastructure/Persistence/Configurations/GroupMemberConfiguration.cs](../DiplomaGit/DiplomaGit.Infrastructure/Persistence/Configurations/GroupMemberConfiguration.cs)
- [DiplomaGit/DiplomaGit.Infrastructure/Persistence/Configurations/NotificationConfiguration.cs](../DiplomaGit/DiplomaGit.Infrastructure/Persistence/Configurations/NotificationConfiguration.cs)
- [DiplomaGit/DiplomaGit.Infrastructure/Persistence/Repositories/GroupRepository.cs](../DiplomaGit/DiplomaGit.Infrastructure/Persistence/Repositories/GroupRepository.cs)
- [DiplomaGit/DiplomaGit.Infrastructure/Persistence/Repositories/InvitationRepository.cs](../DiplomaGit/DiplomaGit.Infrastructure/Persistence/Repositories/InvitationRepository.cs)
- [DiplomaGit/DiplomaGit.Infrastructure/Persistence/Repositories/NotificationRepository.cs](../DiplomaGit/DiplomaGit.Infrastructure/Persistence/Repositories/NotificationRepository.cs)
- [DiplomaGit/DiplomaGit.Infrastructure/Persistence/Repositories/UserRepository.cs](../DiplomaGit/DiplomaGit.Infrastructure/Persistence/Repositories/UserRepository.cs)
- [DiplomaGit/DiplomaGit.Infrastructure/Persistence/UnitOfWork.cs](../DiplomaGit/DiplomaGit.Infrastructure/Persistence/UnitOfWork.cs)
- [DiplomaGit/DiplomaGit.UnitTests/Application/Groups/CollaborationServiceTests.cs](../DiplomaGit/DiplomaGit.UnitTests/Application/Groups/CollaborationServiceTests.cs)
- [DiplomaGit/DiplomaGit.UnitTests/Application/Groups/GroupServiceTests.cs](../DiplomaGit/DiplomaGit.UnitTests/Application/Groups/GroupServiceTests.cs)
- [DiplomaGit/DiplomaGit.UnitTests/Application/Groups/InvitationCleanupServiceTests.cs](../DiplomaGit/DiplomaGit.UnitTests/Application/Groups/InvitationCleanupServiceTests.cs)
- [DiplomaGit/DiplomaGit.UnitTests/Application/Groups/PaginationValidationTests.cs](../DiplomaGit/DiplomaGit.UnitTests/Application/Groups/PaginationValidationTests.cs)
- [DiplomaGit/DiplomaGit.UnitTests/Application/Users/CurrentUserProviderTests.cs](../DiplomaGit/DiplomaGit.UnitTests/Application/Users/CurrentUserProviderTests.cs)
- [DiplomaGit/DiplomaGit.UnitTests/Application/Users/UserMapperTests.cs](../DiplomaGit/DiplomaGit.UnitTests/Application/Users/UserMapperTests.cs)
- [DiplomaGit/DiplomaGit.UnitTests/Application/Users/UserServiceTests.cs](../DiplomaGit/DiplomaGit.UnitTests/Application/Users/UserServiceTests.cs)
- [DiplomaGit/DiplomaGit.UnitTests/Domain/Documents/DocumentModelTests.cs](../DiplomaGit/DiplomaGit.UnitTests/Domain/Documents/DocumentModelTests.cs)
- [DiplomaGit/DiplomaGit.UnitTests/Domain/Groups/InvitationTests.cs](../DiplomaGit/DiplomaGit.UnitTests/Domain/Groups/InvitationTests.cs)
- [DiplomaGit/DiplomaGit.UnitTests/Domain/Users/UserTests.cs](../DiplomaGit/DiplomaGit.UnitTests/Domain/Users/UserTests.cs)
- [DiplomaGit/DiplomaGit.UnitTests/Infrastructure/InvitationLinkGeneratorTests.cs](../DiplomaGit/DiplomaGit.UnitTests/Infrastructure/InvitationLinkGeneratorTests.cs)
- [DiplomaGit/DiplomaGit.UnitTests/Infrastructure/Persistence/CollaborationConfigurationTests.cs](../DiplomaGit/DiplomaGit.UnitTests/Infrastructure/Persistence/CollaborationConfigurationTests.cs)
- [DiplomaGit/DiplomaGit.UnitTests/Infrastructure/Persistence/UnitOfWorkTests.cs](../DiplomaGit/DiplomaGit.UnitTests/Infrastructure/Persistence/UnitOfWorkTests.cs)
- [DiplomaGit/DiplomaGit.UnitTests/Infrastructure/Persistence/UserConfigurationTests.cs](../DiplomaGit/DiplomaGit.UnitTests/Infrastructure/Persistence/UserConfigurationTests.cs)
- [DiplomaGit/DiplomaGit.UnitTests/Notifications/NotificationDeliveryJobTests.cs](../DiplomaGit/DiplomaGit.UnitTests/Notifications/NotificationDeliveryJobTests.cs)
- [DiplomaGit/DiplomaGit.UnitTests/OpenApi/EnumSchemaTests.cs](../DiplomaGit/DiplomaGit.UnitTests/OpenApi/EnumSchemaTests.cs)
- [DiplomaGit/DiplomaGit.UnitTests/Presentation/Authentication/ClaimsCurrentIdentityProviderTests.cs](../DiplomaGit/DiplomaGit.UnitTests/Presentation/Authentication/ClaimsCurrentIdentityProviderTests.cs)
- [DiplomaGit/DiplomaGit.UnitTests/Presentation/RequestValidationFilterTests.cs](../DiplomaGit/DiplomaGit.UnitTests/Presentation/RequestValidationFilterTests.cs)
- [DiplomaGit/DiplomaGit/appsettings.Development.json](../DiplomaGit/DiplomaGit/appsettings.Development.json)
- [DiplomaGit/DiplomaGit/appsettings.json](../DiplomaGit/DiplomaGit/appsettings.json)
- [DiplomaGit/DiplomaGit/Controllers/GroupsController.cs](../DiplomaGit/DiplomaGit/Controllers/GroupsController.cs)
- [DiplomaGit/DiplomaGit/Controllers/InvitationsController.cs](../DiplomaGit/DiplomaGit/Controllers/InvitationsController.cs)
- [DiplomaGit/DiplomaGit/Controllers/NotificationsController.cs](../DiplomaGit/DiplomaGit/Controllers/NotificationsController.cs)
- [DiplomaGit/DiplomaGit/DependencyInjection.cs](../DiplomaGit/DiplomaGit/DependencyInjection.cs)
- [DiplomaGit/DiplomaGit/DiplomaGit.csproj](../DiplomaGit/DiplomaGit/DiplomaGit.csproj)
- [DiplomaGit/DiplomaGit/Notifications/ExpiredInvitationsCleanupJob.cs](../DiplomaGit/DiplomaGit/Notifications/ExpiredInvitationsCleanupJob.cs)
- [DiplomaGit/DiplomaGit/Notifications/NotificationDeliveryJob.cs](../DiplomaGit/DiplomaGit/Notifications/NotificationDeliveryJob.cs)
- [DiplomaGit/DiplomaGit/Notifications/NotificationEndpoints.cs](../DiplomaGit/DiplomaGit/Notifications/NotificationEndpoints.cs)
- [DiplomaGit/DiplomaGit/Notifications/NotificationRegistrationExtensions.cs](../DiplomaGit/DiplomaGit/Notifications/NotificationRegistrationExtensions.cs)
- [DiplomaGit/DiplomaGit/Notifications/NotificationsHub.cs](../DiplomaGit/DiplomaGit/Notifications/NotificationsHub.cs)
- [DiplomaGit/DiplomaGit/Program.cs](../DiplomaGit/DiplomaGit/Program.cs)
- [DiplomaGit/Directory.Packages.props](../DiplomaGit/Directory.Packages.props)
- [DiplomaGit/Migrations/MigrationScripts/20261005_000521_invitations_and_notifications.sql](../DiplomaGit/Migrations/MigrationScripts/20261005_000521_invitations_and_notifications.sql)
- [docs/architecture.md](../docs/architecture.md)
- [docs/development.md](../docs/development.md)
- [docs/group-invitations-implementation.md](../docs/group-invitations-implementation.md)
- [docs/product-requirements.md](../docs/product-requirements.md)
