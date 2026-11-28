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

## Правила

- ADR создаётся для существенного архитектурного решения.
- Принятое решение не переписывается задним числом: при изменении подхода создаётся новый ADR.
- Каждый ADR должен содержать контекст, решение, альтернативы и последствия.
- Реестр обновляется при добавлении новых ADR.