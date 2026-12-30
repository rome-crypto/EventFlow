# Разработка

## Требования

- .NET SDK 10
- Docker Desktop
- Docker Compose
- Git

## Сборка

Восстановление зависимостей:

    dotnet restore .\EventFlow.sln

Сборка решения:

    dotnet build .\EventFlow.sln

Запуск тестов:

    dotnet test .\EventFlow.sln

## Локальная инфраструктура

Запуск локальной инфраструктуры:

    docker compose up -d --wait postgres rabbitmq

Для запуска контейнера API создайте игнорируемый Git-файл `.env.api`.
Укажите `ConnectionStrings__EventFlow` с адресом `postgres:5432` и добавьте
выданную оператором конфигурацию `ApiKeys__...`. Сначала примените миграции
с хоста по инструкции ниже, затем выполните `docker compose up -d api`.
API стартует с одним PostgreSQL. `http://127.0.0.1:8080/health/ready`
проверяет готовность локального контейнера. Для запросов с ключом используйте
HTTPS-вариант ниже или доверенный TLS-прокси.

Остановка контейнеров:

    docker compose down

Просмотр состояния:

    docker compose ps

Просмотр логов:

    docker compose logs

## Локальная публикация по HTTPS

Запустите PostgreSQL через `docker compose up -d --wait postgres`. Задайте
`ConnectionStrings__EventFlow` в окружении, используя значения из локального
`.env` и адрес `127.0.0.1:5433`. Для пустой БД примените миграции из корня
репозитория (`dotnet-ef` версии 10):

```bash
dotnet ef database update --project src/EventFlow.Infrastructure --startup-project src/EventFlow.Api
```

Создайте тестовый tenant и первый ключ через операторскую команду:

```bash
dotnet run --project src/EventFlow.Api --no-launch-profile -- provision-publisher "Local demo"
```

Добавьте выведенные три переменные `ApiKeys__...` в окружение API.
Строку `Client key (shown once)` сохраните отдельно как секрет клиента.
Запускайте команду в приватном терминале: её вывод содержит открытый ключ.
Повторный запуск создаёт нового tenant.

Для локального HTTPS настройте доверие к сертификату .NET (`dotnet dev-certs https --trust`)
и запустите API только на HTTPS:

```bash
dotnet run --project src/EventFlow.Api --launch-profile https -- --urls https://localhost:7155
```

Отправьте `POST https://localhost:7155/api/v1/events` с заголовками
`Authorization: Bearer <client-key>` и `Content-Type: application/json`.
Не передавайте ключ на HTTP-адрес даже с включённым перенаправлением:
заголовок будет отправлен до ответа сервера.
Пример тела:

```json
{"eventType":"order.created","payload":{"orderId":123}}
```

Размер тела ограничен 256 КиБ. Успех возвращает `202` и `{"id":"<event-id>"}`.
`401` означает отсутствие действующего ключа, `403` — отсутствие права на
публикацию, `400` — некорректное тело, в том числе переданный клиентом
`tenantId`. Для получения webhook настройте Worker по инструкции ниже.

Чтобы безопасно повторить публикацию после таймаута, повторите то же тело
с тем же заголовком `Idempotency-Key` (1–128 ASCII-букв, цифр или знаков `-_.:`).
Первый запрос и повторы возвращают `202` с одним и тем же `id`. При изменении
типа или текста `payload` повтор с тем же ключом возвращает `409`.
Запросы без ключа остаются отдельными публикациями.

### Управление ключами и ресурсами tenant

Оператор выпускает ключи для существующего tenant командой
`dotnet run --project src/EventFlow.Api --no-launch-profile -- <команда> <tenant-id>`.
Каждая команда выдаёт только указанное разрешение.

| Команда | Разрешение | Маршруты |
|---|---|---|
| `provision-publisher-key` | `events:publish` | `POST /api/v1/events` |
| `provision-event-reader` | `events:read` | `GET /api/v1/events/{id}`; `payload` возвращается как JSON. |
| `provision-endpoint-manager` | `endpoints:manage` | `POST /api/v1/endpoints`, `GET /api/v1/endpoints`, `GET`, `PUT` и `DELETE /api/v1/endpoints/{id}`. |

Для `POST` и `PUT` передайте `{"url":"https://receiver.example/webhook"}`.
Список endpoints поддерживает `offset` и `limit` (по умолчанию 50, максимум
100). `DELETE` скрывает endpoint и сохраняет историю доставки. Зарегистрированный
или изменённый URL становится доступен для отправки только после отдельного
одобрения оператором в конфигурации Worker. Не помещайте секреты в URL.

Для ротации добавьте конфигурацию нового ключа, перезапустите API и переведите
клиента на новый ключ. Затем удалите запись старого ключа и перезапустите
все экземпляры API; отозванный ключ получает `401`. В Development
машиночитаемый контракт доступен по `GET /openapi/v1.json`.

## Сквозная доставка webhook

После настройки публикации запустите RabbitMQ:

```bash
docker compose up -d --wait rabbitmq
```

Зарегистрируйте HTTPS-адрес контролируемого вами получателя с доверенным
TLS-сертификатом. Подставьте `TenantId` из `provision-publisher`:

```bash
dotnet run --project src/EventFlow.Api --no-launch-profile -- register-receiver <tenant-id> <https-url>
```

Задайте Worker ту же `ConnectionStrings__EventFlow` и следующие переменные:

| Переменная | Значение |
|---|---|
| `RabbitMq__Uri` | AMQP URI с учётными данными из локального `.env`, адрес `127.0.0.1:5672`. Спецсимволы в учётных данных кодируются для URI. |
| `Webhook__Receivers__Demo__TenantId` | TenantId из `provision-publisher`. |
| `Webhook__Receivers__Demo__EndpointId` | EndpointId из `register-receiver`. |
| `Webhook__Receivers__Demo__Url` | Тот же HTTPS-адрес; перенаправления не разрешены. |
| `Webhook__Receivers__Demo__SigningKey` | 32 случайных байта в Base64, например `openssl rand -base64 32`. Тот же секрет нужен получателю. |

```bash
dotnet run --project src/EventFlow.Worker --no-launch-profile
```

Для контейнерного Worker положите параметры в исключённый из Git `.env.worker`,
заменив адреса PostgreSQL и RabbitMQ на `postgres:5432` и `rabbitmq:5672`.
Адрес получателя должен быть доступен из контейнера. Используйте
`docker compose --profile delivery up -d --build worker` (Compose 2.24+).

Worker отправляет исходный JSON как `application/json`. Получатель проверяет
`X-EventFlow-Signature` (`v1=` и HMAC-SHA256 в lowercase hex) по данным
`<timestamp>.<delivery-id>.<attempt-id>.<сырые байты тела>`. Первые три поля
берутся из `X-EventFlow-Timestamp` (Unix UTC в секундах), `X-EventFlow-Delivery-Id`
и `X-EventFlow-Attempt-Id`. Получатель проверяет свежесть timestamp и
дедуплицирует эффект по DeliveryId. Для проверки повтора верните `503` на
первый POST и `204` на следующий.

Публикуйте событие обычным `POST /api/v1/events` и передайте полученный `id`
в операторскую команду:

```bash
dotnet run --project src/EventFlow.Api --no-launch-profile -- inspect-event <tenant-id> <event-id>
```

Команда показывает состояние Delivery и историю попыток без payload и секретов.
По умолчанию Worker использует максимум 5 попыток, таймаут HTTP 10 с, задержки
с экспоненциальным ростом от 2 с до 60 с и 30-секундный резерв. Параметры
`Webhook__MaxAttempts`, `Webhook__TimeoutSeconds`, `Webhook__InitialRetrySeconds`,
`Webhook__MaxRetrySeconds` и `Webhook__LeaseSeconds` должны быть согласованы
между экземплярами Worker. Неутверждённый или сменивший адрес получатель
ожидает настройки оператора без расхода попыток.

For HTTP 429 and 503, a valid `Retry-After` delay (seconds or HTTP date) may extend the configured exponential backoff up to `Webhook__MaxRetrySeconds`. The usual backoff applies if the header is missing, invalid, expired or shorter. The configured attempt limit still applies.

### Чтение истории через API

Оператор может выдать отдельный ключ для существующего tenant:

```bash
dotnet run --project src/EventFlow.Api --no-launch-profile -- provision-delivery-reader <tenant-id>
```

Добавьте выведенные три переменные в окружение API и перезапустите его.
Передавайте полученный ключ как `Authorization: Bearer <client-key>` по HTTPS.
Этот ключ даёт `deliveries:read`; публикация требует отдельного `events:publish`.

| Маршрут | Результат |
|---|---|
| `GET /api/v1/deliveries?offset=0&limit=50` | Доставки своего tenant от новых к старым; `offset ≥ 0`, `1 ≤ limit ≤ 100`. Фильтры `eventId` и `status` (например, `DeadLetter`) применяются до пагинации. |
| `GET /api/v1/deliveries/{id}` | Текущее состояние и число попыток. |
| `GET /api/v1/deliveries/{id}/attempts` | Попытки по номеру, их статус, время и HTTP-код. |

Чужой идентификатор неотличим от отсутствующего (`404`). Успешные ответы
не кешируются и не содержат payload, URL получателя или ключи.

### Ручной повтор из DeadLetter

Выдайте ключ `deliveries:replay` командой `provision-delivery-replayer <tenant-id>`
и загрузите выведенную конфигурацию API. Этот ключ не даёт прав чтения или
публикации. Перед включением replay примените миграции и обновите все Worker:
они должны учитывать бюджет попыток нового цикла.

Отправьте `POST /api/v1/deliveries/{id}/retry` с таким телом, взяв число
из последнего прочитанного `attemptCount`:

```json
{"expectedAttemptCount":5}
```

`202` означает, что повтор запланирован и аудит сохранён. История и DeliveryId
сохраняются; новые попытки получают новые AttemptId и следующий номер.
Запрос при другом состоянии, изменившемся числе попыток или отключённом
получателе возвращает `409`. Команда `inspect-event` показывает аудит запросов
на повтор: время, исходное число попыток и публичный идентификатор ключа.

## Принципы разработки

- Соблюдать направление зависимостей между проектами.
- Не размещать бизнес-логику в API и Worker.
- Доменная логика должна находиться в Domain.
- Сценарии приложения должны находиться в Application.
- Инфраструктурные реализации должны находиться в Infrastructure.
- Не добавлять зависимости без необходимости.

## Тестирование

Команда `dotnet test` запускает доступные тестовые проекты. Если тестовые проекты отсутствуют, успешное выполнение команды не означает наличие тестового покрытия.
