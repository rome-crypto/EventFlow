# Runbook: database unavailable

Шаблон: проверить состояние БД и сеть; ошибки подключения/connection limits/disk; не удалять persistent volume; проверить API/Worker и reconnect; после восстановления проверить migrations, backlog и Outbox consistency; зафиксировать длительность и причину. Конкретные команды добавить под фактическую инфраструктуру.
