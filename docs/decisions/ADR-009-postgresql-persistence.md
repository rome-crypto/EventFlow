# ADR-009: PostgreSQL Persistence и Entity Framework Core

**Статус:** Accepted  
**Дата:** 2026-11-23

## Контекст

EventFlow должен сохранять основные доменные сущности и восстанавливать их
состояние из постоянного хранилища.

Необходимо сохранить независимость Domain от конкретной ORM и СУБД,
а также обеспечить целостность связей между сущностями.

## Решение

В качестве persistence-решения используются Entity Framework Core 10
и PostgreSQL 17 через Npgsql Provider.

Реализация размещается в EventFlow.Infrastructure.

Приняты следующие решения:

- Отдельный `EventFlowDbContext`.
- Отдельная `IEntityTypeConfiguration<T>` для каждой из пяти сущностей.
- Сильно типизированные доменные идентификаторы преобразуются в Guid.
- Payload события хранится в PostgreSQL `jsonb`.
- Длительность попытки хранится в `interval`.
- Enum-статусы сохраняются строками.
- Domain Events не сохраняются ORM.
- Миграции принадлежат Infrastructure assembly.

Для обеспечения ссылочной целостности Tenant используются составные
alternate keys и foreign keys:

- Delivery(EventId, TenantId) → Event(Id, TenantId).
- Delivery(EndpointId, TenantId) → Endpoint(Id, TenantId).

Для DeliveryAttempt установлена уникальность пары
(DeliveryId, AttemptNumber).

Удаление связанных Tenant, Event и Endpoint ограничено через
`ON DELETE RESTRICT`. Удаление Delivery удаляет его attempts через cascade.

## Рассмотренные альтернативы

- ADO.NET без ORM: больше ручного SQL и кода отображения.
- Dapper: меньше ORM-магии, но больше ручного управления схемой и mapping.
- Entity Framework Core с другой СУБД: не даёт преимуществ для текущего
  локального окружения по сравнению с PostgreSQL.

## Последствия

Положительные:

- Domain не зависит от EF Core и PostgreSQL.
- Схема БД контролируется миграциями.
- Целостность связей проверяется на уровне БД.
- Tenant consistency между Delivery, Event и Endpoint обеспечивается
  составными внешними ключами.

Компромиссы:

- Изменения схемы требуют миграций.
- Persistence-модель зависит от возможностей PostgreSQL и Npgsql.
- Необходимо контролировать производительность запросов и индексов.

## Границы решения

Составные внешние ключи обеспечивают согласованность Tenant в связанных записях, но сами по себе не обеспечивают полную изоляцию данных Tenant на уровне приложения.

В рамках Persistence Layer реализованы:

- Репозитории для основных доменных сущностей.
- Unit of Work для координации сохранения изменений.
- Инфраструктурные Integration Tests с PostgreSQL через Testcontainers.
- Проверки миграций и схемы.
- Проверки сохранения и чтения основных сущностей через разные DbContext.
- Проверки tenant-aware запросов репозиториев.
- Проверки tenant consistency через составные внешние ключи.
- Проверки commit и rollback транзакций.

Результаты текущей проверки:

- Infrastructure Integration Tests: 14/14 успешно.
- Solution Tests: 73/73 успешно.
- Release Build: успешно.
- Format Verification: успешно.

Остаются отдельными задачами:

- Проверка сохранения данных после перезапуска PostgreSQL.
- Полная Tenant Isolation на уровне Application/API.
- Дополнительные сценарии эксплуатации, конкурентности и отказоустойчивости.

