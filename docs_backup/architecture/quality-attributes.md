# Атрибуты качества

| Атрибут | Цель | Проверка |
|---|---|---|
| Надёжность | Сбой endpoint не блокирует другие доставки | Integration tests |
| Долговечность | Принятая работа не теряется при рестарте | Fault tests |
| Изоляция | Tenant не читает чужие данные | Negative tests |
| Безопасность | SSRF, credentials, replay защищены | Security tests |
| Масштабирование | Нет одновременного выполнения одной Delivery | Concurrency tests |
| Наблюдаемость | Прослеживается Event → Delivery → Attempt | Logs/metrics/traces |

Численные SLO, latency и throughput не утверждены; их нужно определить измерениями.
