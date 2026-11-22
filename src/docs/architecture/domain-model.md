# Модель домена

- Tenant — владелец событий и endpoints; отдельная сущность пока не подтверждена.
- Event — исходный факт, принятый от tenant.
- Endpoint — HTTP-получатель tenant.
- Delivery — задача доставки одного Event одному Endpoint.
- DeliveryAttempt — одна фактическая HTTP-попытка.
- OutboxMessage — техническая инфраструктурная запись, не Domain.

Кардинальности: Tenant 1:N Event; Tenant 1:N Endpoint; Event 1:N Delivery; Endpoint 1:N Delivery; Delivery 1:N DeliveryAttempt.

Предварительные поля Event: Id, TenantId, EventType, PayloadJson, OccurredAt, CreatedAt. Endpoint: Id, TenantId, Url, IsActive, CreatedAt. Это не окончательная схема БД.
