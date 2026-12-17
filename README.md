# EventFlow

**Webhook delivery in C# and .NET 10** · [Русская версия](#ru) · [Documentation (RU)](docs/README.md)

EventFlow explores how to deliver one event to several HTTP endpoints when each destination can fail independently.

**Status** — Early development. The [solution](EventFlow.sln) defines the project boundaries and test projects. End-to-end delivery, persistence, broker integration, API behavior and security remain under development.

## Why track deliveries separately?

Suppose an order is paid. The warehouse accepts the notification, but the accounting service times out. Retrying the whole event would notify the warehouse twice.

The design assigns one `Delivery` to each event–endpoint pair. Each HTTP attempt has its own `DeliveryAttempt` record. Only the accounting delivery needs another attempt. A timeout still leaves the remote outcome unknown, so receivers must tolerate duplicates.

## Repository guide

| Project | Responsibility |
| --- | --- |
| [Domain](src/EventFlow.Domain/) | Delivery state and business rules |
| [Application](src/EventFlow.Application/) | Use cases and interfaces |
| [Infrastructure](src/EventFlow.Infrastructure/) | Adapters for external systems |
| [API](src/EventFlow.Api/) and [Worker](src/EventFlow.Worker/) | HTTP entry point and background processing |
| [Contracts](src/EventFlow.Contracts/) | Data exchanged with callers |

## Build and test

Run from the repository root with the .NET 10 SDK.

```sh
dotnet restore EventFlow.sln
dotnet build EventFlow.sln --no-restore
dotnet test EventFlow.sln --no-build
```

See the [development guide](docs/development.md) for local containers and the [design decisions](docs/decisions/README.md) for architectural context.

---

<a id="ru"></a>

## EventFlow на русском

Платформа асинхронной доставки событий во внешние HTTP endpoints.

> Ранняя стадия разработки. Наличие проектов решения подтверждено; полноценная доставка, БД, broker, безопасность и API ещё требуют реализации.

## Проекты

- `EventFlow.Domain` — доменная модель и инварианты.
- `EventFlow.Application` — сценарии и порты.
- `EventFlow.Infrastructure` — реализации технических адаптеров.
- `EventFlow.Api` — HTTP-вход и composition root.
- `EventFlow.Worker` — фоновая обработка.
- `EventFlow.Contracts` — внешние DTO.

## Принципы

- Каждая пара Event–Endpoint имеет независимую Delivery.
- Retry lifecycle принадлежит Delivery; каждая попытка — отдельная DeliveryAttempt.
- Domain не зависит от инфраструктуры.
- Время в доменной модели представляется `DateTimeOffset` и нормализуется к UTC.
- Существенные решения фиксируются в ADR.

Подробная wiki: [docs/README.md](docs/README.md).
