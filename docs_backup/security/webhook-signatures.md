# Подписи webhook

**Статус:** не реализованы; требуется ADR.

Цель — проверка подлинности и целостности тела. Возможный подход — HMAC-SHA256 над точно определёнными байтами и timestamp. До реализации определить canonical bytes, header format, timestamp window, replay protection, key rotation, multiple active keys, constant-time MAC comparison и примеры для consumers. Нельзя подписывать одно представление JSON, а отправлять другое.
