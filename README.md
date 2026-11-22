# EventFlow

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
