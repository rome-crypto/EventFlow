# Архитектура

## Назначение

EventFlow — система приёма событий и их последующей доставки получателям через HTTP webhook.

Основная задача системы — обеспечить независимую обработку доставок, отслеживание результатов и возможность повторных попыток.

## Структура решения

Решение разделено на следующие проекты:

| Проект | Ответственность |
|---|---|
| EventFlow.Api | HTTP API |
| EventFlow.Domain | Доменная модель и бизнес-правила |
| EventFlow.Application | Сценарии приложения и координация доменных операций |
| EventFlow.Infrastructure | Внешние зависимости и инфраструктурные реализации |
| EventFlow.Worker | Фоновая обработка |
| EventFlow.Contracts | Контракты взаимодействия |

## Направление зависимостей

- Application → Domain
- Infrastructure → Application, Domain
- API → Application, Infrastructure, Contracts
- Worker → Application, Infrastructure
- Domain не зависит от остальных проектов.

## Ответственность слоёв

### Domain

- Содержит сущности, агрегаты и Value Objects.
- Проверяет локальные доменные инварианты.
- Управляет переходами состояний через доменные методы.
- Генерирует доменные события.
- Не обращается к базе данных, брокеру сообщений или HTTP.

### Application

- Реализует сценарии использования.
- Загружает необходимые агрегаты через абстракции.
- Координирует операции между несколькими агрегатами.
- Проверяет межагрегатные бизнес-ограничения.
- Определяет транзакционные границы сценариев.

В частности, при создании Delivery Application должен проверить, что Event и Endpoint принадлежат одному Tenant и что операция выполняется в контексте правильного Tenant.

`AddApplication()` регистрирует 14 обработчиков команд и запросов с временем жизни scoped и `TimeProvider.System`, если часы не были заданы хостом. Реализации портов PostgreSQL регистрирует `AddInfrastructure(connectionString)`. Для обработки доставки хост дополнительно регистрирует `IWebhookSender` и вызывает `AddDeliveryProcessing(retryPolicy, leaseDuration)`. Для каждой задачи нужна отдельная область DI. Эти регистрации проверены в тестовом хосте.

Ошибки входных данных и отсутствие ресурсов возвращаются через `ApplicationResult` и `ErrorCodes`. Результат обработки доставки читается только при `IsSuccess == true`. Отмена вызывающей стороны и неожиданные ошибки инфраструктуры передаются хосту. Команды пишут в `ILogger` идентификаторы и результаты после сохранения, без исходного payload, URL и текстов транспортных исключений.

### Infrastructure

- Реализует доступ к PostgreSQL и другим внешним системам.
- Реализует репозитории и механизмы хранения.
- Обеспечивает технические детали транзакций и взаимодействия с брокером.

## Первый сквозной сценарий

1. Клиент отправляет событие в API.
2. Система проверяет входные данные и принадлежность Tenant.
3. `PublishEvent` создаёт независимые Delivery для активных неудалённых endpoints своего Tenant.
4. Event, все Delivery и по одной записи Outbox на каждую Delivery сохраняются одной транзакцией ([ADR-011](decisions/ADR-011-atomic-event-and-deliveries.md)). Outbox хранит стабильный DeliveryId, TenantId и время создания; payload остаётся в Event.
5. Worker публикует задание в `eventflow.deliveries` и отмечает Outbox только после RabbitMQ publisher confirm. Сбой между этими двумя операциями допускает повторную публикацию того же DeliveryId.
6. Обработчик резервирует попытку отдельной короткой транзакцией, отправляет подписанный HTTPS POST разрешённому оператором получателю и сохраняет исход. Worker подтверждает сообщение после обработки.
7. Отдельный цикл Worker выбирает подошедшие повторы, восстанавливает просроченные резервы и подбирает подтверждённые брокером `Pending`-доставки после защитного интервала. Неавторизованный получатель не расходует попытку.
8. После исчерпания попыток `DeadLetter` хранится в PostgreSQL вместе с историей. Получатель использует DeliveryId для дедупликации своего эффекта.

[Локальная проверка сценария](development.md#сквозная-доставка-webhook).

## Persistence Implementation

Текущая реализация Persistence Layer находится в `EventFlow.Infrastructure`.

### Технологии

- Entity Framework Core 10.
- PostgreSQL 17.
- Npgsql Provider.

### DbContext

`EventFlowDbContext` предоставляет доступ к следующим сущностям:

- Tenant
- Event
- Endpoint
- Delivery
- DeliveryAttempt

Конфигурации сущностей находятся в `Persistence/Configurations` и применяются через `ApplyConfigurationsFromAssembly`.

Миграции находятся в `Persistence/Migrations`.

`EventFlowDesignTimeDbContextFactory` обеспечивает создание DbContext для EF Core Tools.

### Entity Configurations

- Сильные типизированные Domain ID преобразуются в Guid.
- Payload события хранится в PostgreSQL `jsonb`.
- Duration попытки доставки хранится в `interval`.
- Enum-значения сохраняются в виде строк.
- Domain Events не сохраняются ORM.
- Настроены индексы и ограничения целостности.
- Для связанных сущностей используются составные внешние ключи с TenantId.
- Для DeliveryAttempt настроено каскадное удаление при удалении Delivery.
- Уникальность пары DeliveryId и AttemptNumber обеспечивается ограничением БД.

### Repositories

Интерфейсы репозиториев определены в Application, реализации находятся в Infrastructure.

Реализованы:

- TenantRepository
- EventRepository
- EndpointRepository
- DeliveryRepository

DeliveryRepository обеспечивает работу с Delivery и связанными DeliveryAttempt.

### Unit of Work

Реализован `IUnitOfWork` и его инфраструктурная реализация.

Unit of Work использует общий DbContext и обеспечивает сохранение изменений в рамках одной транзакционной границы.

## Tenant Isolation

Tenant Isolation является одним из ключевых архитектурных требований EventFlow.

Каждый Tenant должен иметь доступ только к собственным данным. Изоляция обеспечивается на нескольких уровнях.

### Persistence Layer

На уровне Persistence реализованы:

- Tenant-aware запросы репозиториев.
- Проверка согласованности `TenantId` связанных записей через составные Foreign Keys.
- Ограничение доступа к данным через tenant-scoped методы репозиториев.
- Интеграционные тесты, проверяющие невозможность получения данных другого Tenant.

### Application Layer

Для полной изоляции на уровне приложения требуется:

- Tenant context для определения текущего Tenant.
- Проверка `TenantId` при выполнении сценариев Application Layer.
- Передача Tenant context в репозитории.
- Проверка принадлежности ресурсов текущему Tenant.

### API Layer

На уровне API требуется:

- Определение Tenant на основании контекста аутентификации.
- Авторизация доступа к ресурсам Tenant.
- Предотвращение доступа к данным других Tenant через API.
- Интеграционные тесты, подтверждающие корректность изоляции.

### Current Status

Изоляция на уровне Persistence Layer реализована и покрыта интеграционными тестами.

Сквозная Tenant Isolation на уровнях Application и API пока не реализована и остаётся частью последующих этапов разработки.

### Integration Tests

Для Infrastructure используется отдельный тестовый проект с PostgreSQL через Testcontainers.

Проверяются:

- Применение миграций и наличие таблиц.
- Сохранение и чтение Tenant.
- Сохранение и чтение Event.
- Сохранение и чтение Endpoint.
- Сохранение и чтение Delivery вместе с DeliveryAttempt.
- Persistence через новый DbContext.
- Tenant-aware запросы репозиториев.
- Tenant consistency между Delivery, Event и Endpoint через составные FK.
- Commit и rollback Unit of Work.

Тесты запускают изолированную PostgreSQL через Testcontainers. Локальная база из Docker Compose для их выполнения не требуется.

Проверка сохранности данных после перезапуска PostgreSQL остаётся отдельным критерием.

### Текущий статус

Реализованы DbContext, конфигурации пяти сущностей, начальная миграция, репозитории и Unit of Work.

Интеграционные тесты проверяют миграции, persistence основных сущностей, чтение через новый DbContext, tenant-aware запросы, tenant consistency через составные FK, а также commit и rollback транзакций.

Подтверждено тестами:

- Infrastructure Integration Tests: 14/14.
- Полный Solution: 73/73.
- Release Build: успешно.
- Format Verification: успешно.

Сохранение данных после перезапуска PostgreSQL ещё требует отдельной проверки.

Полная Tenant Isolation на уровне Application/API не входит в текущую реализацию Persistence Layer и будет обеспечиваться соответствующими механизмами следующих этапов.
