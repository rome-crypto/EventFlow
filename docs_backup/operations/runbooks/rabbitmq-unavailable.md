# Runbook: RabbitMQ unavailable

Применим только если RabbitMQ будет выбран. Проверить nodes, queue depth, unacked, consumers и publisher/consumer errors. Не очищать очереди без оценки последствий. После восстановления проверить Outbox republishing, consumer idempotency и сокращение backlog. При выборе другого broker переписать runbook.
