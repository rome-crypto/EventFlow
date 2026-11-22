# Integration tests

Проверять реальные persistence, transaction, broker, HTTP и API boundaries. Использовать изолированную тестовую БД; проверять миграции с нуля, rollback, outbox consistency, HTTP responses/timeouts, concurrent claim и tenant scoping. Не подменять все зависимости моками — это не проверяет интеграции.
