# SchoolCRM — Next Steps

**Версия:** 1.8
**Текущий этап:** Stage 3.4 — Equipment Maintenance History: Implemented / Pending Independent Code Review
**Stage 1 / 2.1 / 2.2 / 2.3.1 / 2.3.2 / 3.1 / 3.2 / 3.3:** Completed / Accepted
**Дата:** 23.10.2026

## Реализованная область

Append-only EquipmentMaintenanceRecord, DateOnly/описание/серверные author+UTC,
один AppDbContext и аддитивная migration, RESTRICT Equipment/Identity FK и индекс сортировки.
GET/POST /api/equipment/{equipmentId}/maintenance: сотрудникам чтение, Admin+CSRF создание,
server pagination1/20(max100), PerformedOn/CreatedAt/Id DESC. PUT/PATCH/DELETE истории нет.
Equipment с историей не удаляется(409); Retired и изменение карточки сохраняют записи.
React история/Ant Form в карточке, loading/empty/error/retry/pages, автор/даты/plain text,
свежий CSRF, targeted invalidation, защита submit и прежние identity/cache/session guards.
Полный отчёт и список файлов — PROJECT_STATE §14.

Stage 3.3 принят владельцем в задании 3.4: независимый статический review без блокирующих ошибок,
готовность и commit подтверждены. GitHub connector: main identical `0cd44b5`, ahead/behind0.

## Следующее действие владельца

1. Независимый Code Review3.4: DTO allowlist/current user/DateOnly/UTC/validation, EF migration/index/
   RESTRICT, ожидаемые FK races, deletion409, auth/CSRF/no-store/MustChangePassword и query isolation.
2. Открыть [основной реестр](http://localhost:8080/equipment), обновить вкладку. API/Caddy обновлены,
   migration применена явно дважды с проверенным backup; fingerprints девяти прежних таблиц совпали,
   PostgreSQL container/volumes/keys сохранены. История в основной БД не заполнялась тестовыми данными.
3. Пройти checklist README «История обслуживания — Stage 3.4» в disposable fixture:
   Admin date/description/create/order/pages/reload/DELETE409/Retired; Teacher/Manager read-only,
   разные устройства, logout/identity/required change, 320×760 и 1280×800, прежние модули.
4. Принять результат либо вернуть конкретные замечания. Затем владелец решает commit/push:
   `feat: add equipment maintenance history`. Codex Git-операции фиксации/публикации не выполнял.
5. Следующий план — **Stage 4.1 — IT Tickets**, согласно ROADMAP. Не начинать автоматически.
   Stage 3 целиком не принят до review и подтверждения владельца. Tickets/Tasks/network monitoring нет.

## Проверки / Not Verified

- Финальные 111 unit + 102 настоящих PostgreSQL integration + 202 frontend passed,0 failed/skipped.
  Restore/build/typecheck/npm ci/build/audit(0 vulnerabilities)/Compose config+build прошли.
- Disposable DB/API/Caddy healthy, общий/equipment+maintenance/classrooms HTTP smoke и настоящий
  browser smoke прошли. Первые исправленные frontend failures/timeouts — PROJECT_STATE §14.
  Vitest ограничен 2 workers без увеличения таймаутов; обычный npm test проходит весь набор.
- Основной localhost: backup pg_dump/pg_restore --list, migrate/repeat, сохранность данных,
  health/HTTP smoke и JS/CSS hashes проверены. Backup вне Git,0700/0600.
- Review/приёмка 3.4, рабочий login владельца, representative load, Production TLS/сертификаты/
  firewall/школьная сеть и полный restore Development backup — **Not Verified**.
- Ограничения: current author DisplayName, нет corrections API/immutable name snapshot;
  offset pagination без snapshot, unknown POST outcome/abort, прежнее Equipment last-write-wins.
  Vite chunk/fsevents warnings остаются. Новые зависимости/роли/бизнес-модули не добавлены.
