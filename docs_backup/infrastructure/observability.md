# Наблюдаемость

Прослеживать Event → Delivery → DeliveryAttempt. Структурированные логи должны содержать correlation/trace IDs и безопасные идентификаторы, но не credentials, подписи или полный payload по умолчанию.

Метрики-кандидаты: принятые события, ожидающие доставки, успешные/неуспешные попытки, retry rate, возраст старейшей Delivery, HTTP latency, queue depth и publisher/consumer lag. Стек observability пока не утверждён.
