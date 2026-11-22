# Архитектурный обзор

**Статус:** целевая архитектура; инфраструктурные механизмы ещё не реализованы.

EventFlow принимает событие от Tenant и создаёт отдельную доставку для каждого активного Endpoint этого tenant. Сбой одного получателя не должен блокировать остальных.

## Слои

| Проект | Ответственность |
|---|---|
| Domain | Сущности, value objects, инварианты |
| Application | Use cases, orchestration, порты |
| Infrastructure | БД, broker, HTTP adapters |
| Api | HTTP boundary, validation, authentication |
| Worker | Фоновое выполнение доставок |
| Contracts | Внешние DTO и контракты |

## Целевой поток

1. API аутентифицирует tenant и валидирует событие.
2. Application получает активные endpoints.
3. В согласованной транзакции сохраняются Event, Delivery и OutboxMessage.
4. Фоновый обработчик выполняет каждую Delivery независимо.
5. Каждая HTTP-попытка фиксируется как DeliveryAttempt.
6. Временные ошибки приводят к retry; исчерпание политики — к DeadLetter.

Конкретный broker, retry policy, транзакционные границы и схема БД требуют отдельного подтверждения.
