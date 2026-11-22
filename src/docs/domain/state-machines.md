# Машины состояний

Предварительные статусы Delivery: `Pending`, `InProgress`, `RetryScheduled`, `Succeeded`, `DeadLetter`.

```text
Pending → InProgress → Succeeded
                    ↘ RetryScheduled → InProgress
                    ↘ DeadLetter
```

Предварительные статусы DeliveryAttempt: `InProgress`, `Succeeded`, `Failed`, `TimedOut`.

Допустимые переходы, ручной replay, cancellation и классификация ошибок должны быть формализованы до реализации. Timeout неоднозначен: удалённая сторона могла обработать запрос, даже если клиент не получил ответ.
