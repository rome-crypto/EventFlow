# Runbook: delivery backlog

Проверить возраст старейшей Delivery; сравнить arrival/completion rate; разделить причины (endpoints, timeout, broker, DB, worker capacity); проверить retry storm/backoff; не увеличивать concurrency без проверки downstream limits; наблюдать recovery и фиксировать impact. Пороги добавить после измерений.
