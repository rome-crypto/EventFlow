# Retry policy

**Статус:** параметры не утверждены.

Retry принадлежит Delivery. Повторять только классифицированные временные ошибки; использовать backoff и jitter; ограничить число попыток и/или возраст Delivery; после исчерпания переводить в DeadLetter. Определить HTTP status classification, timeout, сетевые ошибки, Retry-After, max delay, лимиты и replay. Не придумывать численные параметры без требований.
