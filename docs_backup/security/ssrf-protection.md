# SSRF protection

**Критично:** пользователь задаёт URL, по которому EventFlow выполняет исходящий запрос. Проверка только HTTP/HTTPS недостаточна.

До публичного запуска нужны: блокировка loopback/private/link-local/multicast/reserved IP; блокировка metadata endpoints; обработка IPv4/IPv6 и нестандартных IP; ограничения портов; DNS rebinding protection; контроль каждого redirect; timeout/response-size/redirect limits; контроль proxy settings; egress network policy. Учитывать TOCTOU между DNS validation и соединением. Нужны security tests. Нельзя заявлять production safety до реализации.
