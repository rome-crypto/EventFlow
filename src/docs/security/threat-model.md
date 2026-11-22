# Модель угроз

Активы: credentials, payload, endpoint URLs, история доставок, доступность API/БД/worker/broker.

Угрозы: межтенантная утечка, подмена tenant identity, SSRF, утечка секретов в логах, replay, DoS через большие payload/много endpoints/retry storm, компрометация signing secret.

Базовые меры: authentication/authorization, tenant-scoped queries, лимиты, secret management, SSRF mitigation, webhook signatures, key rotation, audit, monitoring и security tests. Пересматривать при добавлении новых интерфейсов.
