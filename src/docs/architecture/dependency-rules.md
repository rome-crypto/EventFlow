# Правила зависимостей

```text
Domain          → нет ссылок на проекты решения
Application     → Domain
Infrastructure  → Application, Domain
Api             → Application, Infrastructure, Contracts
Worker          → Application, Infrastructure
Contracts       → предпочтительно без ссылок на внутренние проекты
```

Domain не зависит от EF Core, ASP.NET Core или SDK брокера. Application не зависит от конкретной БД или broker. API DTO не должны становиться доменными сущностями. Изменение направления зависимостей требует ADR.
