# Architecture Decision Records

Реестр архитектурных решений EventFlow.

ADR фиксируют существенные решения, их контекст, рассмотренные альтернативы и последствия.

## Реестр

| ADR | Решение |
|---|---|
| ADR-001 | Independent Delivery Processing |
| ADR-002 | Delivery-Owned Retry History |
| ADR-003 | Clean Architecture |
| ADR-004 | Domain Encapsulation |
| ADR-005 | GUID Identifiers |
| ADR-006 | UTC Time Handling |
| ADR-007 | Minimal Domain Statuses |
| ADR-008 | Local Infrastructure and CI |
| ADR-009 | PostgreSQL Persistence и Entity Framework Core |
| ADR-010 | External Database Configuration |
| [ADR-011](ADR-011-atomic-event-and-deliveries.md) | Создание Delivery при публикации Event и переход к Transactional Outbox |
| [ADR-012](ADR-012-delivery-processing.md) | Резервирование Delivery и восстановление попыток |
| [ADR-013](ADR-013-operator-provisioned-publisher-keys.md) | Ключи публикации выдаёт оператор |
| [ADR-014](ADR-014-publication-idempotency.md) | Идемпотентность публикации по ключу клиента |
| [ADR-015](ADR-015-manual-delivery-replay.md) | Ручной повтор сохраняет DeliveryId |

## Правила

- ADR создаётся для существенного архитектурного решения.
- Принятое решение не переписывается задним числом: при изменении подхода создаётся новый ADR.
- Каждый ADR должен содержать контекст, решение, альтернативы и последствия.
- Реестр обновляется при добавлении новых ADR.
