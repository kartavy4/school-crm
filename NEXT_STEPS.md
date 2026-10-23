# SchoolCRM — Next Steps

**Версия:** 1.7
**Текущий этап:** Stage 3.3 — Equipment Search & Filtering: Implemented / Pending Independent Code Review
**Stage 1 / 2.1 / 2.2 / 2.3.1 / 2.3.2 / 3.1 / 3.2:** Completed / Accepted
**Дата:** 23.10.2026

## Выполненная область

Существующий GET `/api/equipment`: search по шести полям (включая Manufacturer), AND-фильтры Type/
Status/ClassroomId/withoutClassroom, allowlist восьми сортировок asc/desc, NULL last, стабильный Id asc,
filtered totalCount и server pagination. Параметризованный ILIKE с буквальными %/_/\.
React: debounce 350 ms, фильтры, bounded classroom lookup, sort/reset, IP/serial в таблице,
query keys со всеми условиями, cancellation и прежняя mutation invalidation. Cookie/CSRF/RBAC сохранены.
Схема и Domain не менялись, миграция не нужна; Stage 3.4 не начат. Подробный отчёт — PROJECT_STATE §13.

Stage 3.2 принят по подтверждению владельца в задании 3.3: независимый статический review без
блокирующих ошибок, ручная приёмка и commit `40992da`. GitHub connector подтвердил совпадение remote
main с этим SHA (ahead/behind 0), хотя Git CLI не смог получить credentials. Это не публикация 3.3.

## Следующее действие владельца

1. Независимый Code Review 3.3: query validation/binding, ILIKE escaping, OR/AND/null semantics,
   filtered Count/SQL projection/LEFT JOIN/order-before-page/Id ties, allowlist/NULL last и безопасность.
2. Открыть [основной реестр](http://localhost:8080/equipment) и обновить вкладку. API/Caddy обновлены
   без миграции; DB container/volumes/keys и отпечатки Identity/Classrooms/Equipment сохранены.
3. Пройти checklist README «Поиск оборудования — Stage 3.3», используя вымышленные записи
   в disposable fixture. Проверить найденные характеристики, фильтры/сортировку/страницы,
   обновление после edit, Teacher/Manager read-only, reload/logout, 320×760 и 1280×800.
4. Принять результат либо вернуть конкретные замечания. Затем владелец решает commit/push:
   `feat: add equipment search and filtering`. Codex commit/push не выполнял.
5. Следующий план — **Stage 3.4 Equipment Maintenance History**. Не начинать автоматически.
   Stage 3 целиком не завершён; Tickets/Tasks/network monitoring не добавлены.

## Проверки / Not Verified

- 96 unit + 86 настоящих PostgreSQL integration + 177 frontend passed, 0 failed/skipped в финальных
  прогонах. Restore/build/typecheck/npm ci/build/audit (0 vulnerabilities)/Compose config+build прошли.
- Disposable DB/API/Caddy health, общий/equipment/classrooms HTTP smoke и настоящий browser smoke
  прошли. Сценарии и первоначальные исправленные failures/429 — PROJECT_STATE §13.
- Main localhost health/HTTP smoke и неизменность данных проверены; migrations не выполнялись.
- Независимый review/приёмка Stage 3.3, рабочий login владельца, representative load, Production TLS/
  сертификаты/proxy/firewall/школьная сеть и полный restore прежнего backup — Not Verified.
- Substring ILIKE может сканировать Equipment. EXPLAIN на 25 записях не является нагрузочным тестом;
  новые индексы/pg_trgm не добавлены без измерений. Last-write-wins/offset concurrent changes и
  неопределённый ответ mutations сохраняют прежние ограничения. Vite chunk/fsevents warnings остаются.
