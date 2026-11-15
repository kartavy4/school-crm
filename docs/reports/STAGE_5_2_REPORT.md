# Stage 5.2 — Task Execution & Overdue Tracking

> **Актуальный статус (14.11.2026): Completed — automated verification, review, local delivery
> and publication passed; manual check optional.**
> Независимый review изменений этапа (`57c9e3f..cd33138`) выполнен: блокирующих дефектов не
> обнаружено, новых функциональных code fixes не потребовалось. Новая автоматизированная
> проверка завершена: 292 unit, 231 PostgreSQL integration, 383 frontend — 0 failed / 0 skipped;
> первый полный frontend-прогон (380 passed / 3 таймаута) сохранён как неуспешный.
> Доставка в основной localhost:8080 выполнена по постоянному разрешению AGENTS.md §16.1
> (backup, успешный no-op миграции, сохранность данных, health/HTTP/assets), публикация в
> `main` выполнена — delivery commit `ce604cf69d9dae68f2a6f6480bf65a9fb9f10b9d`.
> Ручная проверка владельцем не выполнялась и по §16.1 не требуется. Завершена итерация 5.2;
> Stage 5 целиком не завершён, 5.3 не начат и не разрешён.
> Подробности review — [docs/reports/STAGE_5_2_REVIEW.md](STAGE_5_2_REVIEW.md), доставка и публикация —
> PROJECT_STATE §33.

> **Последующее изменение правила (14.11.2026).** Владелец изменил рабочий процесс: ручная
> приёмка больше не является условием доставки, публикации и завершения итерации. Поэтому
> приведённый ниже ручной checklist стал **добровольным**, а следующим шагом после review
> стала доставка и публикация по §16.1, а не ожидание ручной приёмки. Фактические проверки,
> приведённые в этом отчёте и в review, относятся к 02.11.2026 и 14.11.2026 соответственно и
> не подменяются последующим развёртыванием — доставка описана отдельно в PROJECT_STATE §33.

Дата: 02.11.2026. Статус: **Implemented / Pending Independent Code Review**.
Stage 5 целиком не завершён. Владелец подтвердил независимый статический review Stage 5.1 без
блокирующих замечаний и разрешил 5.2. Это не объявляет ручную приёмку всего Stage 5.

## Исходное состояние и границы

main, HEAD и локальный origin/main: `57c9e3f9f089c3a8c49eb3937c72bff319c95a27`.
Удалённый GitHub main фактически подтверждён GitHub connector на том же SHA/message
`feat: implement basic manager tasks`. `git ls-remote` не получил HTTPS credentials;
токены не экспортировались. Исходное дерево чистое.
Основной Development: read-only SELECT подтвердил 10 migrations, последняя
`20261028160510_WorkTasks`; API/web/PostgreSQL healthy. Его deployment не выполнялся.

Один WorkTask/один AppDbContext/прежние слои и политики. Нет отмены, повторного открытия,
редактирования полей Manager, новых ролей, комментариев, TaskHistoryEntry, аудита, уведомлений,
Dashboard, удаления и новых сервисов. Stage 5.3 не начат.

## API и права

`PUT /api/work-tasks/{id}/status`, JSON только `{"status":"InProgress","version":123}`.
Статус — каноническая строка; null/числа/числовые строки/неизвестные имена/Cancelled запрещены.
Version — required ненулевой uint32 xmin. Дополнительные JSON-поля отклоняются с 400.
Сохраняются fresh CSRF, Identity cookies, no-store, HTTPS вне Development, проверка активности,
security stamp и MustChangePassword. OpenAPI описывает endpoint и двухполевой request.

| Пользователь | Список/карточка | Смена рабочего статуса |
|---|---|---|
| Admin | Только назначенные ему | Только AssignedToId == текущий Identity userId |
| Manager | Только созданные им | 403 для Manager-only |
| Manager+Admin | Оба независимых scope | Только личные назначения, включая назначение себе |
| Teacher-only | 403 | 403 |
| Anonymous | 401 | 401 |

Недоступный/отсутствующий UUID для Admin — одинаковая 404. ActorId/AssignedToId из запроса
не определяют права. Неверные UUID/тип/enum/версия/фильтры — 400. Stale version — 409 с
`code=work_task_stale_version`, недопустимый переход — 409 с
`code=work_task_invalid_transition`. Остальные серверные ошибки безопасны, без SQL/stack trace.

## Domain и даты

| Исходный статус | Разрешённые изменения |
|---|---|
| New | InProgress, Blocked, Completed |
| InProgress | Blocked, Completed |
| Blocked | InProgress, Completed |
| Completed | Нет изменений; повтор Completed — no-op |
| Cancelled | Исполнитель не меняет; Cancelled не принимается API |

Текущий допустимый статус — no-op при актуальной версии. ChangeStatus возвращает
Changed/Unchanged/InvalidTransition; бизнес-конфликт не выбрасывает необработанное исключение.
Private setters сохранены. Реальное изменение задаёт UpdatedAt из серверного TimeProvider в UTC;
Completed также задаёт CompletedAt тем же временем. No-op не меняет timestamps. CreatedAt,
Title/Description/Priority/DueDate/AssignedTo/CreatedBy/Equipment не изменяются.

## Concurrency и сохранность схемы

EF shadow uint Version/IsRowVersion отображается на существующий PostgreSQL xmin. Реальный
UPDATE содержит concurrency predicate; проигравший DbUpdateConcurrencyException → 409.
No-op повторно проверяет xmin под FOR SHARE в короткой транзакции, без ложного UPDATE.
Оба пути возвращают актуальный DTO. Завершение и CompletedAt атомарны; автоматического повтора нет.

Новая schema migration **не нужна и не создавалась**. Snapshot дополнен только описанием shadow
xmin; исторические migrations не редактировались. HasPendingModelChanges=false подтверждён
на PostgreSQL. Прежние migrations upgrade/repeat/preservation tests проходят; новых колонок,
таблиц или индексов нет. Существующие ownership indexes ограничивают набор записей;
добавлять индексы под все сочетания фильтров на текущем объёме необоснованно.

## Просрочка, фильтры и срочность

Единое выражение WorkTaskSchedule.For используется в DTO, фильтре overdueOnly и сортировке urgency. IsOverdue означает
`DueDate < Today` для New/InProgress/Blocked; Completed/Cancelled исключены. DueDate — DateOnly,
сегодня включительно не просрочено. Вычисление не сохраняется и не меняет строку/xmin/UpdatedAt.

SchoolCalendar использует TimeProvider + явный `SchoolTimeZone`. В appsettings и Compose default
`Asia/Yekaterinburg`; Compose override — `SCHOOL_TIME_ZONE`, прямой API override — `SchoolTimeZone`.
Неверная/недоступная зона останавливает startup. Runtime Alpine содержит tzdata. Часы контейнера
и браузера не определяют школьный день; DateOnly не превращается в UTC timestamp.

`GET /api/work-tasks`: прежние scope/page/pageSize/totalCount плюс priority, dueFrom/dueTo
(строго YYYY-MM-DD, обе границы включительно), overdueOnly=true|false и sort=createdDesc|urgency.
Диапазон с началом после конца отклоняется. По умолчанию CreatedAt DESC, Id DESC сохранён.
Ownership → совместные фильтры → Count → сортировка → Skip/Take → узкая DTO projection.
AsNoTracking/async/CancellationToken, два SQL-запроса на страницу, без N+1 и сортировки в памяти.

Urgency: активные просроченные → прочие активные → терминальные; внутри группы DueDate ASC,
CASE Critical/High/Normal/Low, затем CreatedAt DESC, Id DESC. Терминальные также упорядочены
DueDate ASC/приоритет/CreatedAt DESC/Id DESC. Offset-страницы не snapshot при параллельных изменениях.

## React

/tasks сохраняет scopes/создание; добавлены серверные фильтры/сброс/urgency и красная метка
«Просрочено» рядом с календарным сроком. Смена фильтра возвращает первую страницу, totalCount
берётся с сервера. /tasks/:id показывает UpdatedAt/CompletedAt и только разрешённые действия
назначенного Admin. Manager читает актуальное состояние. Нет фиктивной истории/комментариев.

PUT берёт свежий CSRF, передаёт expected version, не повторяется автоматически, имеет
синхронную защиту от double submit. Только подтверждённый 200 обновляет detail и инвалидирует
task lists текущей identity; другие модули не инвалидируются. Abort/identity/unmount guards
отсекают поздний результат и приватный cache не переносится другой identity.

409 и неизвестный результат сети/5xx блокируют действия до успешного явного «Обновить данные».
Неуспешный refresh не снимает блокировку. Ни успех, ни отсутствие сохранения при потере ответа
не утверждаются. Обычный 403 не logout; 401 очищает cache; password_change_required проверяет /me.
List/detail refetch при возврате во вкладку и reconnect, без polling и локального расчёта просрочки.
Пока PUT pending/не подтверждён, автоматический detail refresh отключён до явной проверки.

## Выполненные проверки

- Locked restore и .NET build: Passed, 0 warnings/errors.
- Полные unit: **292 passed, 0 failed/skipped**. Проверены матрица переходов, школьная полночь,
  просрочка для всех статусов и сохранность исходного поручения, фильтры и порядок при равных сроках.
- Полные PostgreSQL integration: **231 passed, 0 failed/skipped**, disposable tmpfs PostgreSQL.
  Проверены все 25 сочетаний статусов, RBAC, CSRF, строгий JSON, ограничения сессии,
  гонка двух HTTP-запросов и гонки транзакций, no-op без смены xmin, CompletedAt победителя, rollback после DB ошибки, школьная
  полночь и новый день без UPDATE, все комбинации фильтров/ownership, SQL CASE и стабильные
  страницы/Id tie-breaker. Все прежние Tickets/comments/history/attachments/Equipment/Classrooms/
  Users/Auth и migration preservation tests сохранены и прошли.
- npm ci/typecheck: Passed. Полный frontend suite: **383 passed, 0 failed/skipped**, 22 files.
- Production build: Passed, прежнее Vite warning о большом chunk. Ant Design deprecation warnings
  в старых тестах и необязательный fsevents install-script notice остаются.
- npm audit: финально **0 vulnerabilities**. Исходный audit нашёл GHSA-mrwp-f3q8-3g9p в
  follow-redirects 1.16.1. Только этот транзитивный пакет обновлён lockfile → 1.16.2, без изменения
  прямых/major dependencies; повторены npm ci/full tests/build/audit.
- Compose config/build: Passed. Первый disposable CLI запуск выявил отсутствие tzdata в runtime
  Alpine; исправлено Dockerfile, повторный старт всех трёх disposable контейнеров healthy.
- HTTP через Caddy, на временных БД: прошли smoke, equipment, classrooms, tickets (в том
  числе обработка, комментарии и история), ticket-attachments, work-tasks и work-task-execution.
  Для вложений проверены PNG/JPEG, совпадение скачанных байтов и ограничения. Первый прогон
  вложений прервался из-за закрытия соединения; повторный прошёл. При последовательном запуске
  smoke штатный лимит входов вернул 429; после окончания минутного окна проверки прошли.
  Ограничитель не отключали.
- В реальном браузере Manager создал High-поручение со сроком вчера. Назначенный Admin нашёл
  его в списке, взял в работу, заблокировал, возобновил и завершил. После обновления Manager
  увидел новый статус. Просрочка видна до завершения и исчезает при заполнении CompletedAt.
  Проверены «Только просроченные», «По срочности», мобильный список/карточка (320×760)
  и карточка на 1280×800. Второй Admin получил недоступную карточку; Teacher не увидел модуль.
  Logout/login не раскрыл предыдущие данные. В карточке заявки открылись комментарии, история
  и пять вложений с кнопками скачивания. Отказ прямого PUT от Manager и второго Admin проверен
  отдельными HTTP-запросами.

Источник исправления dependency:
[GitHub reviewed advisory](https://github.com/advisories/GHSA-mrwp-f3q8-3g9p).

## Ручная приёмка владельцем

1. На временном окружении Manager создаёт High-поручение назначенному Admin со сроком/описанием.
2. Admin открывает назначение: New → InProgress; Manager после refresh видит изменение.
3. Admin: InProgress → Blocked → InProgress → Completed. Проверить CompletedAt/UpdatedAt и отсутствие просрочки.
4. Completed/Cancelled только чтение; New → Completed разрешён, Cancelled исполнителю недоступен.
5. Другое личное назначение с прошедшей датой показывает «Просрочено»; срок сегодня — без метки.
6. Проверить priority/dueFrom/dueTo/overdueOnly вместе, сброс/page=1/totalCount/urgency.
7. В двух вкладках один xmin: после первого изменения второе даёт 409; только явный refresh
   разрешает новую попытку. При unknown outcome/failed refresh повтор заблокирован.
8. Другой Admin получает 404; прямой PUT от Manager без роли Admin — 403; Teacher не видит модуль; Manager+Admin
   исполняет только собственное назначение. Logout/login не показывает прежние данные.
9. Проверить 320×760 и 1280×800, keyboard/DatePicker/горизонтальный scroll внутри таблицы.
10. Tickets/comments/history/attachments и прочие существующие модули продолжают работать.

## Основной Development, ограничения и Git

localhost:8080 остаётся Stage 5.1, 10 migrations; рабочие пользователи/данные/volumes/keys не
изменялись. Собранные image tags не заменяют работающие контейнеры. Миграции/CLI mutations и
тестовые поручения выполнялись только на disposable PostgreSQL; production deployment не выполнялся.

Независимый review 5.2/ручная приёмка владельцем ожидаются. Нет exactly-once: потерянный ответ
требует проверки через GET; автоматического повтора нет. Текущие подписи участников не snapshots.
Длительно активная вкладка обновляется при возвращении/reconnect/ручном refresh; polling нет.
Production HTTPS/certificates/firewall/network/load/full restore остаются отдельными условиями пилота.

Commit/push/reset/clean/checkout/смена ветки не выполнялись. HEAD остаётся `57c9e3f`, рабочие изменения
не staged. Предлагаемый commit после отдельного разрешения:
`feat: add task execution and overdue tracking`.
Следующее действие — независимый Code Review и ручная приёмка 5.2. Stage 5.3 — контроль руководителя,
комментарии и история — только после отдельного разрешения.

## Изменённые файлы

36 файлов рабочего дерева. Исходные AGENTS.md и REQUIREMENTS.md не менялись.

**Backend, EF и конфигурация:**

- [.env.example](../../.env.example)
- [backend/Dockerfile](../../backend/Dockerfile)
- [backend/src/SchoolCRM.Api/Program.cs](../../backend/src/SchoolCRM.Api/Program.cs)
- [backend/src/SchoolCRM.Api/Tasks/WorkTaskEndpoints.cs](../../backend/src/SchoolCRM.Api/Tasks/WorkTaskEndpoints.cs)
- [backend/src/SchoolCRM.Api/appsettings.json](../../backend/src/SchoolCRM.Api/appsettings.json)
- [backend/src/SchoolCRM.Application/Tasks/SchoolCalendar.cs](../../backend/src/SchoolCRM.Application/Tasks/SchoolCalendar.cs)
- [backend/src/SchoolCRM.Application/Tasks/WorkTaskContracts.cs](../../backend/src/SchoolCRM.Application/Tasks/WorkTaskContracts.cs)
- [backend/src/SchoolCRM.Domain/Tasks/WorkTask.cs](../../backend/src/SchoolCRM.Domain/Tasks/WorkTask.cs)
- [backend/src/SchoolCRM.Infrastructure/Persistence/Configurations/WorkTaskConfiguration.cs](../../backend/src/SchoolCRM.Infrastructure/Persistence/Configurations/WorkTaskConfiguration.cs)
- [backend/src/SchoolCRM.Infrastructure/Persistence/Migrations/AppDbContextModelSnapshot.cs](../../backend/src/SchoolCRM.Infrastructure/Persistence/Migrations/AppDbContextModelSnapshot.cs)
- [backend/src/SchoolCRM.Infrastructure/SchoolCRM.Infrastructure.csproj](../../backend/src/SchoolCRM.Infrastructure/SchoolCRM.Infrastructure.csproj)
- [backend/src/SchoolCRM.Infrastructure/Tasks/WorkTaskSchedule.cs](../../backend/src/SchoolCRM.Infrastructure/Tasks/WorkTaskSchedule.cs)
- [backend/src/SchoolCRM.Infrastructure/Tasks/WorkTaskService.cs](../../backend/src/SchoolCRM.Infrastructure/Tasks/WorkTaskService.cs)
- [docker-compose.yml](../../docker-compose.yml)

**React и зависимости:**

- [frontend/package-lock.json](../../frontend/package-lock.json)
- [frontend/src/features/tasks/api/errors.ts](../../frontend/src/features/tasks/api/errors.ts)
- [frontend/src/features/tasks/api/workTasks.ts](../../frontend/src/features/tasks/api/workTasks.ts)
- [frontend/src/features/tasks/components/WorkTaskDetails.tsx](../../frontend/src/features/tasks/components/WorkTaskDetails.tsx)
- [frontend/src/features/tasks/components/WorkTasksPage.tsx](../../frontend/src/features/tasks/components/WorkTasksPage.tsx)
- [frontend/src/features/tasks/hooks/useWorkTasks.ts](../../frontend/src/features/tasks/hooks/useWorkTasks.ts)
- [frontend/src/features/tasks/types.ts](../../frontend/src/features/tasks/types.ts)
- [frontend/src/styles.css](../../frontend/src/styles.css)

**Проверки:**

- [backend/tests/SchoolCRM.IntegrationTests/WorkTaskEndpointTests.cs](../../backend/tests/SchoolCRM.IntegrationTests/WorkTaskEndpointTests.cs)
- [backend/tests/SchoolCRM.IntegrationTests/WorkTaskExecutionEndpointTests.cs](../../backend/tests/SchoolCRM.IntegrationTests/WorkTaskExecutionEndpointTests.cs)
- [backend/tests/SchoolCRM.UnitTests/WorkTaskExecutionTests.cs](../../backend/tests/SchoolCRM.UnitTests/WorkTaskExecutionTests.cs)
- [frontend/src/features/tasks/api/workTasks.test.ts](../../frontend/src/features/tasks/api/workTasks.test.ts)
- [frontend/src/features/tasks/components/WorkTaskExecution.test.tsx](../../frontend/src/features/tasks/components/WorkTaskExecution.test.tsx)
- [frontend/src/test/workTasksServer.ts](../../frontend/src/test/workTasksServer.ts)
- [scripts/smoke-work-task-execution.mjs](../../scripts/smoke-work-task-execution.mjs)

**Документация:**

- [ARCHITECTURE.md](../project/ARCHITECTURE.md)
- [CHATGPT_HANDOFF.md](../project/CHATGPT_HANDOFF.md)
- [NEXT_STEPS.md](../project/NEXT_STEPS.md)
- [PROJECT_STATE.md](../project/PROJECT_STATE.md)
- [README.md](../../README.md)
- [ROADMAP.md](../project/ROADMAP.md)
- [docs/reports/STAGE_5_2_REPORT.md](STAGE_5_2_REPORT.md)
