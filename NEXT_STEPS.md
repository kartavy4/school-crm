# SchoolCRM — Next Steps

**Дата:** 27.10.2026
**Текущий этап:** Stage 4.3 — Implemented / Pending Independent Code Review
**Последний принятый этап:** Stage 4.2 — Completed / Accepted по подтверждению владельца в задании 4.3; опубликованный commit `ac603cb`.

## Следующее действие владельца

1. Повторно проверить точечное исправление Medium после независимого Code Review: unknown POST
   с page2 теперь требует успешной загрузки page1 перед снятием блокировки повторной отправки.
   Изменения и регрессионные проверки — PROJECT_STATE §22. Stage4.3 ещё не принят владельцем.
2. Пройти checklist README «Комментарии и история — Stage 4.3» в disposable fixture:
   Teacher create → Admin InProgress/comment → Teacher reply → Admin Closed;
   foreign Teacher404/Manager403, logout/identity, old empty history, server pages и оба viewport.
3. Принять результат либо вернуть конкретные замечания. Stage 4.3 ещё не Completed / Accepted.
4. Основная Development БД и localhost:8080 обновлены до Stage 4.3 по отдельному поручению
   владельца27.10.2026: backup, migrate/repeat, прежние данные/sequence/xmin/keys/volumes, health,
   HTTP/OpenAPI/current assets проверены — PROJECT_STATE §21. Открыть /tickets и обновить вкладку
   (⌘⇧R). Рабочие аккаунты/бизнес-записи не менялись. Deployment не заменяет review и приёмку.
   Последнее исправление Medium пока только в исходниках: основной web и прежний review ZIP
   этим заданием не обновлялись.
5. Владелец27.10.2026 отдельно разрешил commit и публикацию текущего Stage4.3 с исправлением
   Medium в kartavy4/school-crm,main: `feat: add ticket comments and change history`.
   Это не подтверждение повторного review/приёмки; подробности — PROJECT_STATE §23.
6. Следующий план ROADMAP — **Stage 4.4 — Attachments**. Он не начат и автоматически не разрешён.

## Реализовано и проверено

TicketComment: append-only plain text1–4000, текущая Identity/UTC, comments GET/POST и server pages.
TicketHistoryEntry: Created/StatusChanged/PriorityChanged/AssigneeChanged/Closed, typed old/new values,
текущие имена со стабильными IDs. Teacher только свои, Admin все; Manager-only403, foreign404.
История и Ticket атомарны; no-op/stale409 без событий. Comment не меняет Ticket UpdatedAt/xmin.
Аддитивная migration20261026120215_TicketCommentsAndHistory: две таблицы, шесть RESTRICT FK,
шесть индексов, DB checks/длины/timestamptz. Старые migrations/данные/sequence не изменяются.
React: две секции, страницы/русские события/plain text/local dates, fresh CSRF/abort/no retries,
сохранение draft при ошибке, unknown outcome требует успешного refresh до повторного submit.
Processing invalidation Tickets включает history; comment invalidation только данная comments query.

Исходные проверки Stage4.3:175 unit +168 PostgreSQL integration +283 frontend passed,
0 failed/skipped. Restore/build/model/npm ci/typecheck/build/audit0/Compose config/build passed.
Общий/Tickets/Equipment+Maintenance/Classrooms HTTP и реальный browser через disposable Caddy passed.
Первичные failures и повторные прогоны честно описаны в PROJECT_STATE §20.
После исправления Medium:22 focused /285 полных frontend tests passed,0 failed/skipped;
typecheck/production build passed — §22. Backend не перезапускался, его код не менялся.

## Ограничения

События старых Ticket задним числом не восстанавливаются. Связанное оборудование/кабинет нельзя
редактировать через Tickets API, поэтому история таких изменений пока не возникает. DisplayName —
текущее имя, не исторический снимок. Offset pages не snapshot; exactly-once не добавлен, перед
ручным повтором POST после неизвестного результата нужно проверить обновлённые комментарии.
Нет attachments/notifications/SLA/dashboard/новых ролей/редактирования исходных полей.
Приёмка4.3, рабочий login владельца, Production TLS/firewall/сеть/нагрузка/full backup restore —
Not Verified. Прежние Vite chunk и fsevents warnings сохранены.
