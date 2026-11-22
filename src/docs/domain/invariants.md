# Доменные инварианты

- TenantId не пустой.
- EventType обязателен и ограничен по длине.
- Payload обязателен; JSON syntax validation выполняется на входной границе.
- Endpoint принадлежит одному tenant и использует абсолютный HTTP/HTTPS URL.
- Delivery связывает один Event и один Endpoint одного tenant.
- Retry history принадлежит Delivery.
- Успешная Delivery не возвращается в обычный retry flow.
- Одна Delivery не должна одновременно выполняться несколькими worker без claim/lease.
- Все tenant-owned запросы ограничиваются проверенным tenant context.

URL scheme validation не заменяет SSRF mitigation.
