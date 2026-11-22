# Обработка ошибок API

Формат ошибок должен быть стабильным и машинно-читаемым, не раскрывать stack trace и секреты. Можно рассмотреть Problem Details, но решение требует утверждения. Различать authentication/authorization, validation, conflict, rate/size limits, dependency unavailable и internal errors. После выбора добавить contract tests.
