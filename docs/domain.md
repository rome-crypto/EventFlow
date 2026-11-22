# Доменная модель

## Основные сущности

| Сущность | Назначение |
|---|---|
| Tenant | Клиент системы |
| Event | Событие, принятое системой |
| Endpoint | Получатель webhook |
| Delivery | Доставка события конкретному Endpoint |
| DeliveryAttempt | Отдельная попытка доставки |

`OutboxMessage` относится к инфраструктурному механизму надёжной передачи сообщений, а не к основной доменной модели.

## Связи

Целевая модель связей:

- Tenant 1:N Event
- Tenant 1:N Endpoint
- Event 1:N Delivery
- Endpoint 1:N Delivery
- Delivery 1:N DeliveryAttempt

## Статусы

### DeliveryStatus

- `Pending` — ожидает обработки.
- `InProgress` — обрабатывается.
- `RetryScheduled` — ожидает повторной попытки.
- `Succeeded` — успешно доставлена.
- `DeadLetter` — дальнейшие попытки прекращены.

### DeliveryAttemptStatus

- `InProgress` — попытка выполняется.
- `Succeeded` — попытка успешна.
- `Failed` — попытка завершилась ошибкой.
- `TimedOut` — истекло время ожидания.

## Текущее состояние

На текущем этапе в проекте Domain присутствуют:

- `Event`
- `Endpoint`
- `DeliveryStatus`
- `DeliveryAttemptStatus`

Остальные сущности и описанные связи являются частью целевой модели и не должны считаться реализованными до появления соответствующего кода.