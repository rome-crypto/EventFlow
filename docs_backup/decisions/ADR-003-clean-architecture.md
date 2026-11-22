# ADR-003: Clean Architecture

**Статус:** Accepted  
**Дата фиксации:** 2026-11-22

## Контекст
Решение принято в ходе проектирования EventFlow.

## Решение
Решение разделено на Domain, Application, Infrastructure, Api, Worker и Contracts. Domain независим; Application зависит от Domain; Infrastructure реализует порты; Api и Worker являются точками входа.

## Последствия
Реализация и тесты должны соответствовать этому решению. Если решение меняется, создать новый ADR и пометить этот как Superseded.
