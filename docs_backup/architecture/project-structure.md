# Структура проектов

```text
src/
├── EventFlow.Api/
├── EventFlow.Domain/
├── EventFlow.Application/
├── EventFlow.Infrastructure/
├── EventFlow.Worker/
└── EventFlow.Contracts/
```

Рекомендуемые каталоги Domain: `Entities`, `Enums`, `ValueObjects`, `Exceptions`. Application группировать по use cases и портам. Infrastructure — по адаптерам (Persistence, Messaging, Http). Api — по endpoints, middleware и composition. Не создавать пустые универсальные папки без реальной ответственности.
