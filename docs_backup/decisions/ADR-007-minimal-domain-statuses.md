# ADR-007: Минимальные доменные статусы

**Статус:** Accepted  
**Дата фиксации:** 2026-11-22

## Контекст
Решение принято в ходе проектирования EventFlow.

## Решение
Не вводить EventStatus и EndpointStatus в начальной модели. Endpoint использует IsActive. Delivery: Pending, InProgress, RetryScheduled, Succeeded, DeadLetter. DeliveryAttempt: InProgress, Succeeded, Failed, TimedOut. Переходы требуют тестов.

## Последствия
Реализация и тесты должны соответствовать этому решению. Если решение меняется, создать новый ADR и пометить этот как Superseded.
