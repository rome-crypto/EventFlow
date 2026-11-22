# Transactional Outbox

**Статус:** целевой паттерн, ещё не реализован.

Проблема dual write: процесс может завершиться между commit БД и публикацией в broker. Целевой подход — сохранить бизнес-данные и OutboxMessage в одной транзакции; отдельный publisher публикует запись. Публикация может повторяться, поэтому consumer выдерживает дубликаты.

До реализации выбрать polling/CDC, locking/lease, retry publisher, retention, schema version и поведение при повторной публикации.
