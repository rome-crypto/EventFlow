# API overview

**Статус:** публичный контракт не утверждён.

API будет принимать события и предоставлять операции управления endpoints и просмотра доставок. DTO находятся в Contracts, не являются доменными сущностями. Tenant определяется проверенной аутентификацией. Валидация, лимиты, versioning и error format должны быть определены до фиксации контракта.

Открытые вопросы: credentials, idempotency key, максимальный payload, pagination, status codes и API versioning.
