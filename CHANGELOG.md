# Changelog

## Unreleased

- The Compose API service can start with PostgreSQL while RabbitMQ is offline. The delivery worker still waits for both services.
- Compose can load local API configuration from the ignored `.env.api` file.
- HTTP 429 and 503 webhook responses can extend retry delays through `Retry-After` within the configured maximum delay and attempt limit.
