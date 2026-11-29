# Инфраструктура

## Компоненты

| Компонент | Назначение |
|---|---|
| PostgreSQL 17 | Реляционное хранилище |
| RabbitMQ 4 Management | Брокер сообщений |
| Docker Compose | Локальный запуск инфраструктуры |

## Локальные адреса

| Сервис | Адрес |
|---|---|
| PostgreSQL | localhost:5433 |
| RabbitMQ AMQP | localhost:5672 |
| RabbitMQ Management | http://localhost:15672 |

## Конфигурация

Инфраструктура описана в корневом `docker-compose.yml`.

Переменные окружения хранятся в `.env`.

Шаблон переменных находится в `.env.example`.

Файл `.env` не должен попадать в Git.

## Надёжность обработки

В целевой архитектуре предполагается использование следующих механизмов:

- Transactional Outbox.
- Повторная доставка сообщений.
- Идемпотентная обработка.
- Ограничение числа попыток.
- Обработка недоступности брокера.

## Database Configuration and EF Core Tools

### Connection string

Строка подключения к PostgreSQL хранится в локальном .env.

Обязательные переменные:

- POSTGRES_DB
- POSTGRES_USER
- POSTGRES_PASSWORD

.env исключён из Git. Для настройки нового окружения используется .env.example.

### EF Core Design-Time Configuration

EventFlowDesignTimeDbContextFactory получает строку подключения из переменной окружения ConnectionStrings__EventFlow.

В исходном коде отсутствуют резервные учётные данные. Если переменная не задана, создание DbContext завершается с ошибкой.

### Запуск EF Core CLI

Для передачи конфигурации из .env используется scripts/Invoke-Ef.ps1.

Пример:

powershell.exe -NoProfile -ExecutionPolicy Bypass -File `
    .\scripts\Invoke-Ef.ps1 migrations list `
    --project .\src\EventFlow.Infrastructure\EventFlow.Infrastructure.csproj `
    --startup-project .\src\EventFlow.Api\EventFlow.Api.csproj

Для применения миграций используется аргумент database update вместо migrations list.

Скрипт временно устанавливает ConnectionStrings__EventFlow в текущем процессе и восстанавливает прежнее значение после выполнения команды.

## Integration Testing

Infrastructure integration tests use Testcontainers to run PostgreSQL in a Docker container.

### Requirements

- Docker Desktop or another supported Docker runtime.
- Running Docker daemon.
- .NET 10 SDK.

### Running tests

Из корня Solution:

```powershell
dotnet test
```

Для запуска только Infrastructure integration tests:

```powershell
dotnet test tests/EventFlow.Infrastructure.Tests/EventFlow.Infrastructure.Tests.csproj
```

Тестовая инфраструктура самостоятельно поднимает PostgreSQL через Testcontainers и выполняет проверки против реальной базы данных.

Для Integration Tests не требуется использовать локальную базу данных из основного Docker Compose.

### Covered scenarios

Infrastructure Integration Tests проверяют:

- Database migrations.
- Tenant persistence.
- Event persistence.
- Endpoint persistence.
- Delivery persistence.
- DeliveryAttempt persistence.
- Persistence и чтение через новый DbContext.
- Tenant-aware repository queries.
- Tenant consistency через composite foreign keys.
- Unit of Work commit.
- Unit of Work rollback.

Тесты используют PostgreSQL через Testcontainers.

Проверка сохранения данных после перезапуска PostgreSQL остаётся
отдельным критерием Persistence Layer.
