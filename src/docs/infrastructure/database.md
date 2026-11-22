# База данных

PostgreSQL рассматривается как целевая БД; интеграция и схема пока не подтверждены.

Предполагаемые данные: Events, Endpoints, Deliveries, DeliveryAttempts, OutboxMessages и tenant credentials. Требования: FK/constraints, индексы под реальные запросы, tenant-aware queries, транзакционные границы, concurrency control, миграции, retention, backup/restore. Финальную схему определять вместе с mapping и запросами.
