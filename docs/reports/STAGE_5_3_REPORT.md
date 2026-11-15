# Stage 5.3 — Контроль руководителя, комментарии и история поручения

**14.11.2026 · Статус: Completed — Verified / Independent Review Passed / Locally Delivered / Published.**
Реализация опубликована commit `1fcdb4dbda4d553758fa1e25b0e838c60e50f13e`; основной `http://localhost:8080` обновлён до 5.3 с backup,
явной миграцией и проверкой сохранности данных. Схема — 11 миграций.

Этот документ описывает **технические контракты и правила** итерации 5.3 по фактическому коду
backend и frontend. Точные результаты проверок и статус независимого review ведутся в
[docs/reports/STAGE_5_3_REVIEW.md](STAGE_5_3_REVIEW.md) — числа здесь не дублируются, чтобы отчёт не
устарел раньше review. Область — **только Stage 5.3**: контроль руководителя, отмена поручения,
комментарии и история выполнения. Stage 6 (Dashboard & Audit) в итерацию не входит и не начат.

Исходный commit — `cfd6fc2ca614836b75b140fe37d2d104f97d062c`; реализация 5.3 опубликована
в `main` поверх него, чужие пользовательские изменения сохранены. Локальный `opencode.jsonc`
не включён в коммит. Последующее уточнение delivery report не меняет runtime-код.

## 1. Пять новых операций

Все операции — под `/api/work-tasks/{id}`. Management/cancel передают ожидаемую версию `xmin`
в поле `version`; комментарии и GET не принимают версию родителя. Все
ответы содержат `Cache-Control: no-store` (настройка API для всего префикса `/api/work-tasks`).
Тела запросов — **строгий allowlist**: неизвестное поле отклоняется с 400
(`JsonUnmappedMemberHandling.Disallow`), лишние серверные поля (`status`, `title`,
`completedAt`, `updatedAt`, `createdAt`, `createdById`, `actorId`, `taskId`, `reason`)
приводят к 400.

| Операция | Роль (policy) | Владение ресурсом | Тело запроса (allowlist) | Успех | Ошибки |
|---|---|---|---|---|---|
| `PUT /api/work-tasks/{id}/management` | Manager | `CreatedById == текущий Identity userId` | `priority`, `dueDate`, `assignedToId`, `version` | 200 `WorkTaskDetail` | 400 валидация; 401 anonymous; 403 нет роли Manager; 404 чужое поручение; 409 `work_task_invalid_assignee`, `work_task_stale_version`, конфликт |
| `POST /api/work-tasks/{id}/cancel` | Manager | `CreatedById == текущий Identity userId` | `version` | 200 `WorkTaskDetail` | 400 валидация; 401; 403; 404; 409 `work_task_stale_version`, `work_task_invalid_transition`, конфликт |
| `GET /api/work-tasks/{id}/comments` | Admin или Manager | Manager: `CreatedById == userId`; Admin: `AssignedToId == userId` | — | 200 `TaskCommentPage` | 400 валидация пагинации; 401; 403 нет ролей; 404 чужое поручение |
| `POST /api/work-tasks/{id}/comments` | Admin или Manager | то же правило видимости | `text` | 201 `TaskCommentResponse` + `Location` | 400 валидация; 401; 403; 404; 409 конфликт |
| `GET /api/work-tasks/{id}/history` | Admin или Manager | то же правило видимости | — | 200 `TaskHistoryPage` | 400 валидация пагинации; 401; 403; 404 |

### 1.1 Управление руководителем

`priority` — каноничная строка `Low|Normal|High|Critical` (регистр значим: `critical` → 400);
`dueDate` — календарная дата `yyyy-MM-dd`; `assignedToId` — непустой UUID активного
Admin-исполнителя; `version` — обязательный ненулевой uint32 (0, строка, `null`, переполнение
> uint32, отсутствующее поле → 400).

Активность и роль Admin проверяются при смене исполнителя. Неизменённый исполнитель, который
позднее стал неактивным или лишился роли, не блокирует правку остальных полей; назначения
автоматически не очищаются. Прошедший календарный срок разрешён.

Управляются **только** эти три поля. Статус, `CompletedAt`, `CreatedAt`, `CreatedById`, `Title`,
`Description`, `EquipmentId` сервер не принимает и не меняет. Портрет ролей без эскалации:
Manager-only управляет своими поручениями; Admin-only получает 403 (роли Manager нет);
Manager+Admin управляет **только созданными им** поручениями, чужие — 404; Teacher — 403;
anonymous — 401. Наличие роли Admin не даёт доступа к чужим поручениям и не отменяет
проверку `CreatedById`.

Терминальное поручение **не переоткрывается**: management меняет приоритет/срок/исполнителя,
но `Status` остаётся `Completed`, а `CompletedAt` сохраняется без изменений. Повторная отмена
выполненного поручения → 409 `work_task_invalid_transition`.

### 1.2 Отмена поручения

| Текущий статус | Результат отмены |
|---|---|
| `New` | `Cancelled`, `UpdatedAt` и версия меняются, одно событие `Cancelled` |
| `InProgress` | `Cancelled`, версия и `UpdatedAt` меняются, одно событие `Cancelled` |
| `Blocked` | `Cancelled`, версия и `UpdatedAt` меняются, одно событие `Cancelled` |
| `Completed` | 409 `work_task_invalid_transition`, записи нет |
| `Cancelled` | подтверждённый no-op: 200, версия/`UpdatedAt`/история без изменений |

Повторная отмена с **актуальной** версией — no-op без новой записи; отмена с устаревшей версией —
409 `work_task_stale_version` без записи. Отмена доступна только руководителю поручения.

## 2. Комментарии

Append-only: комментарии не редактируются и не удаляются через API (изменений и удалений в
5.3 нет). Комментарий может оставить Manager-владелец или назначенный Admin — включая
**терминальное поручение** (после `Completed`/`Cancelled` комментарий принимается).

`text`: обрезание по краям, 1..4000 символов, не пустой после обрезки; управляющие символы
запрещены, кроме `CR`, `LF`, `TAB`. Автор и время задаёт сервер: `author` = текущий Identity
пользователь (id + отображаемое имя), `createdAt` — серверное время UTC. Клиент не может
подменить автора или время (такие поля отклоняются как лишние).

Комментарий **не меняет поручение**: `xmin`/версия и `UpdatedAt` родительской записи остаются
прежними, событие в истории не создаётся. После комментария инвалидируется только выборка
комментариев, не карточка и не список поручений.

## 3. История

Семь типированных событий: `Created`, `PriorityChanged`, `DueDateChanged`, `AssigneeChanged`,
`StatusChanged`, `Completed`, `Cancelled`. Событие несёт только значения своего типа
(старые/новые статус, приоритет, срок, исполнители) и общий серверный `CreatedAt` (UTC).

- **Атомарность:** событие и изменение родителя пишутся в одной транзакции; при откате не
  остаётся ни изменения, ни события.
- **Одно событие на изменённое поле:** изменение трёх полей даёт ровно три события; неизменённые
  поля событий не дают.
- **Общее время UTC** у всех событий одного изменения совпадает с `UpdatedAt` поручения;
  событие Created совпадает с `CreatedAt`.
- **No-op, stale и неудача не пишут ничего:** повтор того же запроса, устаревшая версия и
  отклонённый переход не создают событий и не меняют версию/время.
- **Завершение и отмена фиксируются один раз** — как `Completed`/`Cancelled`, а не как
  `StatusChanged` плюс отдельное событие.
- **Имена показываются в текущем виде:** подписи актора, прежнего и нового исполнителя и автора
  комментария читаются из Identity на момент запроса, в событии хранятся только стабильные UUID.
  Это не исторический снимок имён.
- **Обратного заполнения нет:** прошлые события поручений, созданных до 5.3, не восстанавливаются.
  До следующих реальных изменений история может быть пустой; новая версия пишет только
  фактически совершённые операции.

## 4. Пагинация

`page` — 1..1 000 000, `pageSize` — 1..100, по умолчанию `page=1`, `pageSize=20`; значения вне
границ → 400. Порядок — `CreatedAt` DESC, затем `Id` DESC (стабильный при равных временах);
индекс `(TaskId, CreatedAt, Id)` DESC по двум последним полям. Смещение (`OFFSET`) — не
снимок данных: между страницами записи могут добавляться, поэтому страницы проверяются по
стабильному ключу сортировки, а не по «замороженной» выборке.

Успешное чтение activity видимого поручения выполняет **ровно три SQL-запроса** (константа, не N+1):
проверка видимости, `COUNT(*)` и пагинированная проекция DTO с `JOIN` пользователей,
`LIMIT`/`OFFSET`. Проверка видимости входит в счёт: её нельзя убирать ради «экономии» запроса.

## 5. Конкурентность и блокировки

- **Родитель блокируется раньше кандидата-исполнителя.** Management/cancel сначала берут
  `FOR UPDATE` на строку `WorkTasks` (с проверкой `CreatedById` в том же условии) и только потом
  проверяют кандидата-исполнителя (`FOR UPDATE` на строке пользователя и `FOR SHARE` на членстве
  в роли Admin). Порядок исключает ситуацию, когда валидный на момент проверки исполнитель
  успевает быть отключён или лишён роли до записи.
- **Комментарий** берёт `FOR SHARE` на строку поручения и затем **перепроверяет** владение:
  переназначение, зафиксированное раньше, отзывает доступ, и поздний комментарий прежнего
  исполнителя не сохраняется.
- **Статус:** родитель обновляется **первым**, событие истории вставляется **после** этого, но в
  той же транзакции (два `SaveChanges` одной транзакции). Так исключается связка
  KEY SHARE (FK-проверка вставки события) → FOR UPDATE (обновление родителя), которая могла
  образовать deadlock с `FOR UPDATE` менеджера.
- Узкие конфликты (deadlock/serialization) отображаются в 409, а не в 200/500; произвольные
  ошибки не перехватываются. Прежние оптимистичные сценарии 5.2 (один победитель, no-op под
  `FOR SHARE`) сохранены.

## 6. Миграция

`20261114055509_TaskCommentsAndHistory` — аддитивная: создаёт новые таблицы, не изменяет и не удаляет
прежние таблицы или их строки:

- `TaskComments`: `Id`, `TaskId`, `AuthorId`, `Text` (varchar 4000), `CreatedAt`
  (timestamp with time zone); CHECK `CK_TaskComments_Text_NotBlank`; FK на `WorkTasks` и
  `AspNetUsers` с `ON DELETE RESTRICT`; индексы по `AuthorId` и `(TaskId, CreatedAt, Id)`.
- `TaskHistoryEntries`: `Id`, `TaskId`, `ActorId`, `EventType` (varchar 24), `OldStatus`/
  `NewStatus` (varchar 16), `OldPriority`/`NewPriority` (varchar 16), `OldDueDate`/`NewDueDate`
  (**date**, без времени), `OldAssigneeId`/`NewAssigneeId` (uuid), `CreatedAt`
  (timestamp with time zone); FK на `WorkTasks`, `ActorId`, `OldAssigneeId`, `NewAssigneeId` с
  `ON DELETE RESTRICT`; CHECK `CK_TaskHistoryEntries_Values`.
- CHECK требует значения **своего типа** для каждого события. В ветках `Completed` и `Cancelled`
  новый статус проверяется явно (`NewStatus IS NOT NULL`), потому что PostgreSQL CHECK отвергает
  только FALSE: сравнение с NULL даёт UNKNOWN и строка без нового статуса прошла бы проверку.
- Прежние **10 миграций не изменялись**. Новая миграция применялась только к изолированным
  тестовым PostgreSQL и затем явно к основной Development БД с backup/repeat/preservation.

## 7. Frontend

- **Общий синхронный guard:** статус, изменение manager-полей, отмена и явный refresh
  используют один общий `ref`-guard, поэтому два разных parent-действия в одном тике не
  проходят одновременно (индивидуальные `active`-refs хуков остаются дополнительной защитой
  от двойного submit одной кнопки).
- **Версия черновика:** manager хранит версию вместе с тремя редактируемыми полями. Фоновое
  чтение не обновляет версию черновика, поэтому отправка идёт со снимком редактируемых полей и
  не затирает чужое изменение молча — сервер отвечает 409. Успешный явный refresh может сбросить
  черновик. При transient GET error ранее загруженная карточка и draft остаются в DOM,
  parent actions отключены; access errors скрывают приватные данные. Финальный прогон этой
  правки фиксируется в независимом review.
- **Неизвестный исход parent-действия** (409 или сетевая ошибка) блокирует **все** parent-действия
  до **успешного явного** refresh; неуспешный refresh блок не снимает. Диалог подтверждения отмены
  учитывает `disabled/pending`: кнопка подтверждения неактивна и отправка запрещена.
- **Комментарии:** неизвестный исход отправки запрещает повторную отправку **в пути отправки**
  (не только disabled-кнопкой) и снимается только успешной явной проверкой первой страницы;
  неудачная проверка сохраняет блок.
- **Идентичность и запросы:** каждый мутационный запрос получает свежий CSRF-токен; при смене
  сессии/идентичности late-ответ не пишет в приватный кеш и запрос прерывается; автоматического
  повтора мутаций нет.
- **Текущий неактивный исполнитель** показывается понятной подписью («Текущий исполнитель: …»)
  и не мешает сохранению остальных полей.
- Форма комментариев не перемонтируется при загрузке списка: динамический список вынесен в
  отдельный вложенный контейнер, иначе Ant Design разворачивает фрагмент в детей `Space`,
  число детей меняется, форма пересоздаётся, а введённый текст и первый клик теряются.

## 8. Файлы по каталогам

**Backend — `backend/src/SchoolCRM.Api/`**: `Tasks/WorkTaskActivityEndpoints.cs` (новый),
`Tasks/WorkTaskEndpoints.cs` (management, cancel), `Program.cs` (подключение маршрутов).

**Backend — `backend/src/SchoolCRM.Application/`**: `Tasks/WorkTaskActivityContracts.cs` (новый),
`Tasks/WorkTaskContracts.cs` (request-контракты и `IWorkTaskService`).

**Backend — `backend/src/SchoolCRM.Domain/`**: `Tasks/TaskComment.cs` (новый),
`Tasks/TaskHistoryEntry.cs` (новый), `Tasks/WorkTask.cs` (`UpdateManagement`, `Cancel`).

**Backend — `backend/src/SchoolCRM.Infrastructure/`**: `Tasks/WorkTaskManagementService.cs` (новый),
`Tasks/WorkTaskService.cs` (событие создания, порядок status→history, отображение конфликтов),
`Persistence/AppDbContext.cs`, `Persistence/Configurations/TaskCommentConfiguration.cs` (новый),
`Persistence/Configurations/TaskHistoryEntryConfiguration.cs` (новый),
`Persistence/Migrations/20261114055509_TaskCommentsAndHistory.cs` и `.Designer.cs` (новые),
`Persistence/Migrations/AppDbContextModelSnapshot.cs`.

**Backend tests — `backend/tests/`**: `SchoolCRM.UnitTests/WorkTaskManagementTests.cs` (новый),
`SchoolCRM.IntegrationTests/WorkTaskManagementEndpointTests.cs` (новый),
`SchoolCRM.IntegrationTests/WorkTaskActivityEndpointTests.cs` (новый),
`SchoolCRM.IntegrationTests/TaskHistoryConstraintTests.cs` (новый, прямой SQL по CHECK),
`SchoolCRM.IntegrationTests/WorkTaskControlConcurrencyTests.cs` и
`SchoolCRM.IntegrationTests/WorkTaskActivityMigrationTests.cs` (новые, добавлены параллельным
запуском архитектора: конкурентные сценарии cancel/complete, reassignment/comment, management/
execution и аддитивность/повторяемость миграции с сохранением прежних таблиц, строк, `xmin` и
sequence). В существующих integration-тестах обновлено ожидаемое число применённых
миграций (10 → 11).

**Frontend — `frontend/src/features/tasks/`**: `api/errors.ts`, `api/workTasks.ts`,
`api/workTasks.test.ts`, `types.ts`, `hooks/useWorkTasks.ts`, `components/WorkTaskDetails.tsx`,
`components/TaskLookupPicker.tsx`,
`components/WorkTaskManagementPanel.tsx` (новый), `components/WorkTaskComments.tsx` (новый),
`components/WorkTaskHistory.tsx` (новый), `components/WorkTaskManagement.test.tsx` (новый).

**Frontend — `frontend/src/test/`**: `workTasksServer.ts` (mock сервера; в нём же перенесено
правило backend: неизменённый исполнитель не валидируется).

**Скрипты — `scripts/`**: `smoke-work-task-control.mjs` (новый, disposable HTTP smoke 5.3).

## 9. Фактические проверки на момент отчёта

Точные значения и их актуальность ведутся в [docs/reports/STAGE_5_3_REVIEW.md](STAGE_5_3_REVIEW.md).
Здесь — только принципиальные границы:

- Backend: первый build дал 9 ошибок (исправлены), после исправлений архитектор независимо
  получил build без ошибок и предупреждений; unit-набор разработчика — 309 passed.
- Frontend: после последней правки target-набор Tasks — 100 passed у разработчика. Архитектор
  независимо получил **419 passed / 0 failed / skipped** на актуальной версии, включая сохранение
  draft при ошибке фонового GET. Ранний полный прогон 417/417 относится к предыдущей версии;
  build и audit (0 vulnerabilities) прошли, прежний chunk warning сохраняется.
- Финальный независимый PostgreSQL harness: **309 unit + 264 integration passed, 0 failed /
  skipped**, включая исправленные SQL assertions, concurrency и усиленный migration snapshot.
  Ранние failed runs и skipped cases без подключения сохранены в review, не выдаются за успех.
- Настоящие HTTP suites 5.1/5.2/5.3 и общий smoke прошли через отдельный Caddy/API/PostgreSQL
  на localhost:18083 с вымышленными данными; временный проект удалён. Safety-проверки и
  `node --check` также прошли; известные тестовые пароли в логах API не обнаружены.
- Основной 8080 обновлён до 5.3: 11 миграций, проверенный backup, repeat no-op, старые
  данные/xmin/sequence/volumes/keys сохранены, health/HTTP/assets passed. Публикация `1fcdb4d`
  подтверждена `git ls-remote` и GitHub API; обычный fast-forward, без force push.
- Browser-инструменты подключены, но фактическая проверка в браузере **не выполнялась**.
- Ручная проверка владельцем не выполнялась и не является gate (AGENTS §16.1).

## 10. Доставка и публикация

Независимый review пройден без блокирующих замечаний; полные suites и disposable HTTP прошли.
Доставка по AGENTS §16.1 выполнена: защищённый backup с проверкой архива, явная безопасная
миграция/repeat, обновление API/web на 8080, health/HTTP/assets и сохранность данных/volumes/keys.
Факты — PROJECT_STATE §35. Focused commit и обычный push в `main` выполнены и подтверждены:
`1fcdb4dbda4d553758fa1e25b0e838c60e50f13e`. Stage 5 завершён; Stage 6 автоматически не начинается.

Stage 6 начинается только по отдельному заданию владельца.

## 11. Опциональный ручной checklist (не gate)

1. Manager открывает своё поручение, меняет приоритет/срок/исполнителя — карточка и история
   показывают одно событие на каждое изменённое поле, `UpdatedAt` совпадает.
2. Manager меняет приоритет и сразу жмёт «Сохранить» дважды — уходит один запрос.
3. Назначенный Admin видит комментарии и историю, но не manager-панель; комментарий оставляет
   и он, автор и время — серверные.
4. После переназначения прежний исполнитель получает 404 на карточку/комментарии/историю,
   новый — 200.
5. Выполненное поручение: комментарий принимается, отмена даёт понятный конфликт, management не
   переоткрывает и сохраняет дату завершения.
6. Две вкладки с общей версией дают 409 и требуют явного обновления данных.
