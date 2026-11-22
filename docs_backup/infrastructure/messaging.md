# Messaging

Асинхронная обработка запланирована; broker и topology требуют подтверждения.

Требования: устойчивость к дубликатам, ограничение параллелизма, ack после устойчивой фиксации результата, poison-message handling, backpressure, graceful shutdown, lag metrics. Не обещать exactly-once; проектировать идемпотентную обработку повторов.
