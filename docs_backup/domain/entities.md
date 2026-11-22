# Доменные сущности

## Event

Событие tenant. Предварительные поля: Id, TenantId, EventType, PayloadJson, OccurredAt, CreatedAt. Предполагается неизменяемость содержимого после приёма; это правило нужно подтвердить тестами.

## Endpoint

HTTP-получатель tenant. Предварительные поля: Id, TenantId, Url, IsActive, CreatedAt. HTTP/HTTPS validation сама по себе не является SSRF-защитой.

## Delivery

Отдельное обязательство доставить Event в Endpoint. Владеет статусом, retry lifecycle и агрегированными результатами.

## DeliveryAttempt

Одна фактическая попытка. Должна хранить исход и диагностику без секретов.

## OutboxMessage

Инфраструктурная запись для передачи фоновой работы; не доменная сущность.
