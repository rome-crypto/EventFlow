# Контейнерная схема

Целевая логическая схема, не подтверждение развернутой инфраструктуры:

```mermaid
flowchart LR
 Producer[Event Producer] --> API[EventFlow.Api]
 API --> App[Application]
 App --> Domain[Domain]
 App --> Infra[Infrastructure]
 Infra --> DB[(PostgreSQL)]
 Infra --> Outbox[Outbox]
 Outbox --> Broker[(Message Broker)]
 Broker --> Worker[EventFlow.Worker]
 Worker --> Infra
 Infra --> Endpoint[Customer Endpoint]
```

После выбора broker, topology и способа публикации Outbox обновить диаграмму и соответствующие ADR.
