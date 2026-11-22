# Стратегия тестирования

- Unit: доменные инварианты, state transitions, retry logic.
- Application: use cases с подменёнными портами.
- Integration: БД, транзакции, outbox, broker, HTTP adapter.
- Contract: API и webhook format.
- Security: tenant isolation, SSRF, secrets, replay.
- Performance: throughput, latency, backpressure, backlog.

Ключевые сценарии: независимость доставок, устойчивость к duplicate messages, worker restart, конкурентный claim, tenant isolation.
