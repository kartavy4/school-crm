# Stage 5.1 — Basic Manager Tasks

28.10.2026. **Implemented / Pending Independent Code Review.** Приёмка владельцем ожидается.
Stage5 целиком не завершён;5.2/5.3 не начинались. Commit/push и основной deployment не выполнялись.

**Дополнение30.10.2026:** по новому поручению владельца основной localhost:8080/БД обновлены до5.1.
Backup/migrate/repeat/сохранность данных/keys/HTTP/assets проверены — PROJECT_STATE §27. Ниже сохранён
исходный отчёт реализации28.10.2026, включая историческое состояние окружения на ту дату.

## Реализация и инварианты

Manager создаёт поручение, выбирает активного Admin, приоритет, календарный срок и optional Equipment.
Создавший Manager и назначенный Admin читают свои списки и карточку. Сервер проверяет все права.

`WorkTask`: Id/Title/Description/CreatedById/AssignedToId/EquipmentId/Priority/Status/DueDate/
CreatedAt/UpdatedAt/CompletedAt. Private setters, контролируемый Create. Id и UTC CreatedAt генерируются
сервером, автор только из Identity, Status=New, UpdatedAt/CompletedAt=null. Клиентские поля статуса/
автора/времени игнорируются явным request allowlist. Title Trim1–200 без controls; Description optional,
Trim≤4000, blank→null, CR/LF/TAB разрешены, прочие controls запрещены. GUID ссылок непустые.
Отдельные TaskPriority Low/Normal/High/Critical и TaskStatus New/InProgress/Blocked/Completed/Cancelled.
Request принимает только canonical string priority; числа/неизвестные значения отвергаются.

DueDate — обязательный DateOnly/JSON YYYY-MM-DD/PostgreSQL date; прошлые дни разрешены. Нет UTC/
timezone-конверсии календарного дня. Npgsql infinity mapping отключён через runtime config до
инициализации провайдера: даже0001-01-01/9999-12-31 хранятся буквальными датами. Это настройка общего
провайдера; прежние suites прошли. Read-only aggregate основной Maintenance подтвердил0 infinite dates.
Поведение Npgsql описано в [официальной документации](https://www.npgsql.org/doc/types/datetime.html).

## API и права

| Endpoint | Разрешение |
|---|---|
| POST /api/work-tasks | Manager + existing CSRF;201 persisted detail/Location реального GET |
| GET /api/work-tasks | scope=created: Manager/CreatedById=self; assigned: Admin/AssignedToId=self |
| GET /api/work-tasks/{id} | создавший Manager OR назначенный Admin; отсутствие основания404 |
| GET /api/work-tasks/assignees | Manager; активные Admin, только id/displayName |
| GET /api/work-tasks/equipment | Manager; только id/name/classroomNumber для выбора |

| Роли | Создание | created | assigned | Карточка |
|---|---|---|---|---|
| Manager | Да | Свои |403| Свои созданные |
| Admin |403|403| Личные | Назначенные себе |
| Manager+Admin | Да | Свои | Личные | Объединение оснований |
| Manager+Teacher | Да | Свои |403| Свои созданные |
| Admin+Teacher |403|403| Личные | Назначенные себе |
| Teacher-only |403|403|403|403|
| Anonymous |401|401|401|401|

Без scope: created для Manager, assigned для Admin-only. Page1/pageSize20; page1–1000000/size1–100;
totalCount только разрешённых записей, CreatedAt DESC/Id DESC. AsNoTracking, DTO JOINs, серверные
Count/Skip/Take. На список ровно2 SELECT независимо от числа записей; no N+1 проверен interceptor.
Lookup search≤200, ILIKE с экранированными wildcards, стабильная сортировка имени/Id, серверные страницы.
List DTO: id/title/priority/status/dueDate/createdAt/createdBy/assignedTo/equipment. Detail добавляет
только description/updatedAt/completedAt. Identity secrets/email/userName отсутствуют.

400 — поля/UUID/enum/date/pagination;401 — сессия;403 — endpoint/scope;404 — чужая/отсутствующая карточка;
409 — недопустимый исполнитель, пропавшее оборудование или подтверждённая FK/transaction гонка;
500 — безопасный ProblemDetails. Новых PUT/PATCH/DELETE/status endpoints нет.
Прежние cookie/CSRF/IsActive/stamp/required-password/no-store/HTTPS/trusted-proxy guards сохранены.
Manager не получает дополнительных прав на Tickets/Users/Equipment mutations.

## Исполнитель, ссылки и миграция

При create проверяется существующий IsActive Admin (любые дополнительные роли допустимы).
Проверка user FOR UPDATE + фактическая membership и role FOR SHARE и insert выполняются одной
короткой транзакцией. Если disable/removal уже завершились —409; конкурентный write ждёт commit
назначения. Последующее отключение не уничтожает прежнюю работу. Код блокировок Ticket assignment
вынесен без изменения поведения в общий узкий AdminAssignmentLock; Ticket regression проходит.

Equipment optional; существование + FK, исчезновение даёт409 без частичного поручения. Оборудование
не меняет Status/UpdatedAt. Узкий task lookup проецирует существующие Equipment/Classrooms, не
создаёт второго каталога и не расширяет административные разрешения. Общий прежний EquipmentPicker
читает более богатый Equipment DTO; новая форма использует только нужные подписи.

Аддитивная `20261028160510_WorkTasks`: только новая WorkTasks в прежнем AppDbContext.3 RESTRICT FK
(CreatedBy/AssignedTo→AspNetUsers;Equipment→Equipment), required/nullable/varchar200/4000/16, enum/text/
UUID/finite-date checks, DueDate=date, timestamps=timestamptz.3 secondary indexes:
(CreatedById,CreatedAt DESC,Id DESC), (AssignedToId,CreatedAt DESC,Id DESC), EquipmentId.
DueDate/global CreatedAt index не добавлен: в5.1 нет таких запросов без ownership predicate.
Нет нового DbContext/sequence/номера поручения. Старые9 migrations не редактировались.

Upgrade4.4→5.1/repeat/HasPendingModelChanges=false проверены на disposable PostgreSQL. Fingerprints
14 прежних таблиц (7 Identity,Classrooms,Equipment,Maintenance,Tickets,Comments,History,Attachments),
Content bytea,TicketNumbers last_value/is_called и Ticket Id+xmin совпали. FK RESTRICT/required/length/
checks/direct SQL и создание после upgrade проверены. Финально10 applied migrations только в тестах.

## React

/tasks и /tasks/:id, role navigation, русский Ant Design. Manager: список «Мои поручения», форма,
подтверждение и переход в persisted detail. Admin: «Назначенные мне», только чтение. Manager+Admin:
два scope. Teacher-only: нет пункта/запросов, прямой URL объясняет отсутствие доступа.

Server selectors, priority labels, DatePicker format(YYYY-MM-DD), optional equipment. Enter в picker
подтверждает день и не отправляет форму. При ошибке ввод сохраняется. Неопределённый POST/5xx:
warning о возможном сохранении, повтор блокирован, предложено закрыть форму и проверить список.
Нет exactly-once/idempotency/optimistic creation/POST retry/storage формы. Synchronous submit guard,
fresh CSRF, AbortSignal GETs, cancellation, keys с identity/roles/scope/page/pageSize, logout cleanup,
late-response guards. Обычный403 сохраняет сессию;401 очищает приватный cache, required-password
перепроверяет текущую сессию. Создание инвалидирует только соответствующие task lists текущей identity.

Мобильный заголовок с кнопкой складывается вертикально; документ320px/320scroll и1280px/1280scroll.
Форма304px на320px, длинные текстовые значения переносятся; таблица прокручивается внутри контейнера.

## Фактические проверки

| Проверка | Результат |
|---|---|
| dotnet restore --locked-mode | Passed |
| dotnet build --no-restore | Passed,0 warnings/errors |
| Unit suite | **239 passed**,0 failed/skipped (+29) |
| Disposable PostgreSQL full suite | **219 passed**,0 failed/skipped (+21); Docker Release |
| EF has-pending-model-changes | No changes |
| npm ci | Passed; прежний optional fsevents warning |
| npm run typecheck | Passed |
| Полный frontend suite | **353 passed**,0 failed/skipped (+34:24 UI/10 API) |
| npm run build | Passed; прежний Vite large chunk warning |
| npm audit |0 vulnerabilities |
| docker compose config --quiet/build | Passed; основной up не выполнялся |
| Disposable Caddy validate/health | Passed |
| Общий HTTP smoke | Passed |
| Equipment/Maintenance/Classrooms HTTP | Passed |
| Tickets/Comments/History HTTP | Passed |
| Attachments HTTP | Passed; CSRF/RBAC/multipart/10MiB/413/byte comparison/concurrency/xmin/history |
| WorkTasks HTTP | Passed; create/list/detail/scopes/multi-role/lookups/CSRF/409/RESTRICT/OpenAPI/logout |
| Реальный браузер | Passed; сценарии перечислены ниже |
| git diff --check | Passed |

Браузер использовал только localhost:18080 с tmpfs PostgreSQL и синтетическими аккаунтами.
Manager создал «Браузер5.1: проверка принтера»: active Admin,High,04.11.2026,Equipment; подтверждение,
карточка и created list показали persisted значения. Назначенный Admin+Teacher увидел работу в assigned
и открыл read-only карточку. Второй Admin/Manager не увидели карточку; после reload чужой Manager
по-прежнему видел безопасную ошибку, старый title отсутствовал. Teacher-only не имел меню и доступа.
Manager+Admin переключил created/assigned с собственной записью. Logout/login не переносил прежние
данные. Проверены320×760 и1280×800: список, форма, карточка и переносы. Регрессия Tickets: Teacher
увидел статус, комментарий, историю и пять синтетических attachments; JPEG download из браузера
побайтно совпал с исходным тестовым JPEG. Browser viewport сброшен, тестовая вкладка закрыта.

Первоначальные неуспешные прогоны не выданы за Passed: EF record projection/sorting lookup500,
ошибочное ожидание trailing slash OpenAPI, крайние DateOnly→infinity и Enter submit исправлены.
В первом frontend full run6 failures:4 старых auth assertions ожидали заглушку «Поручения»;
2 прежних тяжёлых UI tests превысили timeout во время параллельных Docker builds/tests. После
обновления auth fixture/heading и отдельного полного прогона353/353 passed; timeouts/worker limit
не ослаблялись. Первые HTTP серии получили штатный429 после предыдущих auth-heavy suites; финальные
полные серии в новых минутных окнах успешны. Попытка создать тестового Admin через Users API дала400:
запрет сохранён; fixture создаёт дополнительных вымышленных Admin только в собственном tmpfs.
Одна read-only SQL проверка получила ошибку shell quoting; повтор через stdin успешен, DML основной
БД не выполнялся. Ошибочные npm/python вызовы из корня/другого cwd повторены с правильным каталогом.

## Основной Development, Git и ограничения

До начала чистый main/HEAD/local origin/main `1ae643c7f7ef1697476862bd26de806fa944ffca`.
GitHub connector compare HEAD→main identical,ahead0/behind0; git ls-remote не получил credentials.
Stage4.4 static review без блокирующих замечаний и разрешение5.1 подтверждены владельцем в задании.
Отдельной окончательной приёмки всего Stage4/5 не объявляем.

Основной localhost:8080 остаётся на4.4: read-only SQL подтвердил9 migrations, последняя
20261027052222_TicketAttachments, отсутствие WorkTasks;3 исходных контейнера healthy, без recreation.
Рабочие пользователи/пароли/роли/Tickets/bytea/volumes/Data Protection keys не менялись. Новые образы
собраны, основной up/migrate не выполнялись. Проверки5.1 — только disposable среды.
Commit/push/reset/clean/checkout/index mutations не выполнялись. HEAD остаётся1ae643c, изменения
ниже не закоммичены. Предлагаемый commit после разрешения: `feat: implement basic manager tasks`.

Изменение статуса/завершение/отмена/переназначение/редактирование срока или приоритета, комментарии,
история, уведомления, просрочка, срочная сортировка, Dashboard, deletion/attachments Tasks отсутствуют.
Offset pages не snapshot при конкурентном добавлении; подписи участников текущие. Exactly-once нет.
Независимый review/ручная приёмка владельцем/основной deployment5.1 ожидаются. Production TLS/
certificates/firewall/network/load/full backup restore остаются отдельными условиями пилота.

## Ручная приёмка и следующий шаг

1. На новой disposable fixture запустить scripts/smoke-work-tasks.mjs; credentials вне Git.
2. Manager: создать с активным Admin,High,сроком,Equipment; проверить сохранение/список/карточку/reload.
   Создать вариант без Equipment и описания. Неверные поля/исполнитель не создают записи.
3. Назначенный Admin: assigned list/detail, нет write controls. Другие Admin/Manager: нет чужой записи,
   detail404; Teacher: нет меню, API403. Anonymous401.
4. Проверить Manager+Admin оба scope; Manager+Teacher свои created; Admin+Teacher личные assigned.
5. Logout/login, disabled/revoked/required-password;400/401/403/404/409/5xx, безопасный retry GET,
   потеря POST: сначала проверить список, затем решать о ручном повторе. Нет автоматического POST retry.
6. Проверить320×760/1280×800/keyboard/DatePicker Enter и прежние Users/Classrooms/Equipment/
   Maintenance/Tickets/comments/history/attachments. Передать ZIP на review и принять либо вернуть замечания.

Следующий план — Stage5.2, только по отдельному разрешению. Основную БД не мигрировать автоматически.

Новая версия самого scripts/auth-browser-environment.mjs дополнительно проверена с нуля на18081:
новые tmpfs PostgreSQL/keys, все10 migrations, auto-provision тестовых Admin и полный WorkTasks HTTP
smoke прошли. Оба disposable проекта завершены штатным SIGTERM cleanup скрипта; временные БД,
сети и credentials удалены. В Docker остались только3 прежних healthy контейнера основного проекта.
Снимки browser verification сохранены отдельно от Git в Codex visualizations; ZIP содержит только
source/docs/tests без .env, ключей, дампов, credentials, node_modules, bin/obj/dist и runtime logs.

## Изменённые и новые файлы

Полный рабочий status (M — изменён,?? — новый), staged0:

```text
 M ARCHITECTURE.md
 M CHATGPT_HANDOFF.md
 M NEXT_STEPS.md
 M PROJECT_STATE.md
 M README.md
 M ROADMAP.md
 M backend/Directory.Build.props
 M backend/src/SchoolCRM.Api/Authentication/AuthenticationConfiguration.cs
 M backend/src/SchoolCRM.Api/Authentication/AuthorizationPolicies.cs
 M backend/src/SchoolCRM.Api/Program.cs
 M backend/src/SchoolCRM.Infrastructure/DependencyInjection.cs
 M backend/src/SchoolCRM.Infrastructure/Persistence/AppDbContext.cs
 M backend/src/SchoolCRM.Infrastructure/Persistence/Migrations/AppDbContextModelSnapshot.cs
 M backend/src/SchoolCRM.Infrastructure/Tickets/TicketProcessingService.cs
 M backend/tests/SchoolCRM.IntegrationTests/MaintenanceEndpointTests.cs
 M backend/tests/SchoolCRM.IntegrationTests/TicketActivityEndpointTests.cs
 M backend/tests/SchoolCRM.IntegrationTests/TicketAttachmentEndpointTests.cs
 M backend/tests/SchoolCRM.IntegrationTests/TicketEndpointTests.cs
 M backend/tests/SchoolCRM.IntegrationTests/TicketProcessingEndpointTests.cs
 M backend/tests/SchoolCRM.IntegrationTests/UserManagementEndpointTests.cs
 M frontend/src/app/layouts/AppLayout.tsx
 M frontend/src/app/router/AppRouter.tsx
 M frontend/src/features/auth/components/Authentication.test.tsx
 M frontend/src/styles.css
 M frontend/src/test/authServer.ts
 M scripts/auth-browser-environment.mjs
?? backend/src/SchoolCRM.Api/Tasks/WorkTaskEndpoints.cs
?? backend/src/SchoolCRM.Application/Tasks/WorkTaskContracts.cs
?? backend/src/SchoolCRM.Domain/Tasks/TaskPriority.cs
?? backend/src/SchoolCRM.Domain/Tasks/TaskStatus.cs
?? backend/src/SchoolCRM.Domain/Tasks/WorkTask.cs
?? backend/src/SchoolCRM.Infrastructure/Persistence/Configurations/WorkTaskConfiguration.cs
?? backend/src/SchoolCRM.Infrastructure/Persistence/Migrations/20261028160510_WorkTasks.Designer.cs
?? backend/src/SchoolCRM.Infrastructure/Persistence/Migrations/20261028160510_WorkTasks.cs
?? backend/src/SchoolCRM.Infrastructure/Tasks/WorkTaskService.cs
?? backend/src/SchoolCRM.Infrastructure/Users/AdminAssignmentLock.cs
?? backend/tests/SchoolCRM.IntegrationTests/WorkTaskEndpointTests.cs
?? backend/tests/SchoolCRM.UnitTests/WorkTaskTests.cs
?? docs/STAGE_5_1_REPORT.md
?? frontend/src/features/tasks/api/errors.ts
?? frontend/src/features/tasks/api/workTasks.test.ts
?? frontend/src/features/tasks/api/workTasks.ts
?? frontend/src/features/tasks/components/TaskLookupPicker.tsx
?? frontend/src/features/tasks/components/WorkTaskCreateForm.tsx
?? frontend/src/features/tasks/components/WorkTaskDetails.tsx
?? frontend/src/features/tasks/components/WorkTasks.test.tsx
?? frontend/src/features/tasks/components/WorkTasksPage.tsx
?? frontend/src/features/tasks/hooks/useWorkTasks.ts
?? frontend/src/features/tasks/types.ts
?? frontend/src/test/workTasksServer.ts
?? scripts/smoke-work-tasks.mjs
```
