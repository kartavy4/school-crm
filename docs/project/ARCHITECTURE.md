# SchoolCRM — Software Architecture

**Версия:** 1.0  
**Статус:** Planned  
**Архитектурный стиль:** Modular Monolith  
**Основной стек:** .NET 10, React, TypeScript, PostgreSQL

---

## 1. Назначение системы

SchoolCRM — локальная веб-система для автоматизации работы IT-специалиста школы.

Система содержит три основных бизнес-модуля:

1. **Tickets** — приём и обработка IT-заявок учителей.
2. **Equipment** — учёт и поиск IT-оборудования.
3. **Tasks** — поручения непосредственного руководителя.

Вспомогательные компоненты: Identity, Classrooms, Dashboard, Audit.

Это не система управления образовательным процессом. Учёт учеников, успеваемости, расписания, посещаемости и учебного документооборота не планируется.

Добавление новых бизнес-модулей допускается только по решению владельца проекта.

## 2. Архитектурные принципы

- Модульный монолит вместо микросервисов.
- Один backend и одна PostgreSQL.
- Разделение ответственности между слоями.
- Простые решения вместо преждевременных абстракций.
- Проверка прав доступа на сервере.
- Явная валидация входных данных.
- Асинхронные операции ввода-вывода.
- Централизованное логирование.
- Автоматизированное тестирование.
- Возможность локального развёртывания без интернета.

Не использовать RabbitMQ, Redis, Kubernetes, MediatR, CQRS или собственные универсальные репозитории без обоснованной необходимости и согласования.

## 3. Общая архитектура

```text
            Компьютеры сотрудников
                      |
                      | HTTPS
                      v
                Caddy Reverse Proxy
                      |
             +--------+--------+
             |                 |
             v                 v
        React SPA        ASP.NET Core API
                               |
                               v
                         Application
                               |
                               v
                            Domain
                               ^
                               |
                         Infrastructure
                               |
                               v
                          PostgreSQL
```

Caddy обслуживает собранный React frontend и проксирует запросы `/api/*` на ASP.NET Core.

PostgreSQL доступен только backend-приложению по внутренней Docker-сети.

React взаимодействует с backend через HTTP API.

## 4. Структура репозитория

```text
schoolcrm/
|
+-- backend/
|   +-- SchoolCRM.slnx
|   +-- src/
|   |   +-- SchoolCRM.Api/
|   |   +-- SchoolCRM.Application/
|   |   +-- SchoolCRM.Domain/
|   |   +-- SchoolCRM.Infrastructure/
|   +-- tests/
|       +-- SchoolCRM.UnitTests/
|       +-- SchoolCRM.IntegrationTests/
|
+-- frontend/
|   +-- src/
|       +-- app/
|       +-- pages/
|       +-- features/
|       +-- components/
|       +-- api/
|       +-- types/
|
+-- docs/
|   +-- project/
|   |   +-- REQUIREMENTS.md
|   |   +-- ARCHITECTURE.md
|   |   +-- ROADMAP.md
|   |   +-- PROJECT_STATE.md
|   |   +-- NEXT_STEPS.md
|   |   +-- CHATGPT_HANDOFF.md
|   +-- reports/
|   +-- development/
+-- AGENTS.md
+-- README.md
+-- docker-compose.yml
+-- .env.example
+-- .gitignore
```

В корне остаются README.md и AGENTS.md. Проектные документы находятся в docs/project/,
отчёты и результаты review — в docs/reports/, инструкции разработки — в docs/development/.
Перемещение файлов допускается только с обновлением всех ссылок на них.

## 5. Backend

### 5.1. SchoolCRM.Api

Ответственность:

- HTTP endpoints.
- Authentication / Authorization.
- Dependency Injection composition root.
- Middleware.
- Exception handling.
- ProblemDetails.
- Health checks.
- OpenAPI.
- Настройка приложения.

Контроллеры или Minimal API endpoints должны оставаться тонкими.

Бизнес-логика не должна находиться непосредственно в HTTP-обработчиках.

### 5.2. SchoolCRM.Application

Ответственность:

- Прикладные сценарии.
- DTO.
- Валидация.
- Авторизация на уровне конкретных операций.
- Обработка бизнес-операций.
- Интерфейсы необходимых внешних зависимостей.
- Пагинация, фильтрация и сортировка.

Не добавлять отдельные сервисы без необходимости.

### 5.3. SchoolCRM.Domain

Ответственность:

- Доменные сущности.
- Перечисления.
- Бизнес-инварианты.
- Доменные правила.

Domain не должен зависеть от ASP.NET Core, Entity Framework Core и инфраструктурных реализаций.

### 5.4. SchoolCRM.Infrastructure

Ответственность:

- EF Core.
- PostgreSQL.
- AppDbContext.
- EF Core migrations.
- ASP.NET Core Identity persistence.
- Хранение файлов.
- Инфраструктурные реализации.
- Работа с фоновыми задачами при необходимости.

### 5.5. Зависимости проектов

```text
SchoolCRM.Domain
        ^
        |
SchoolCRM.Application
        ^
        |
SchoolCRM.Infrastructure

SchoolCRM.Api
    |       |
    v       v
Application Infrastructure
```

Дополнительно Infrastructure может ссылаться на Domain.

Api выступает composition root, регистрирует инфраструктурные зависимости и подключает Application.

Domain не зависит от других проектов решения.

Application не зависит от Infrastructure или Api.

Избегать циклических зависимостей.

## 6. Бизнес-модули

### 6.1. Identity

Назначение:

- Учётные записи сотрудников.
- Вход и выход.
- Управление ролями.
- Управление разрешениями.

Начальные роли:

- Admin.
- Manager.
- Teacher.

Один пользователь в будущем может иметь несколько ролей.

Использовать ASP.NET Core Identity.

Для браузерного приложения применять cookie-based authentication с защитой от CSRF.

Не хранить access token или session token в localStorage.

Регистрация открыта только для уполномоченных администраторов. Публичной самостоятельной регистрации нет.

Первоначальный административный аккаунт создаётся безопасным способом через конфигурацию или одноразовую команду инициализации, без пароля по умолчанию в исходном коде.

### 6.2. Equipment

Назначение:

- Хранение карточек устройств.
- Поиск.
- Фильтрация.
- Привязка к кабинетам.
- История обслуживания.

Основные сущности:

- Equipment.
- Classroom.
- EquipmentMaintenanceRecord.

Основные поля Equipment:

- Id.
- Name.
- Manufacturer.
- Model.
- Type.
- SerialNumber.
- InventoryNumber.
- IpAddress.
- MacAddress.
- ClassroomId.
- LocationDescription.
- Status.
- Notes.
- CreatedAt.
- UpdatedAt.

IP-адрес необязательный, поскольку некоторые устройства, например неуправляемые коммутаторы, не имеют собственного IP.

Удаление оборудования должно учитывать наличие истории заявок и обслуживания.

Для связанных с историей устройств предпочтительно использовать вывод из эксплуатации, а не физическое удаление записи.

Реализовано на Stage 3.2–3.4: Equipment с nullable ClassroomId, один AppDbContext,
FK на Classrooms с ON DELETE RESTRICT. Domain enums хранятся каноническими строками с DB checks;
IP optional IPv4/IPv6 и MAC нормализуются Domain. Stage 3.3 добавляет серверный ILIKE-поиск,
AND-фильтры и allowlist сортировки, NULL last и Id tie-breaker. Контракты Equipment POST/PUT
сохранены. Одновременное редактирование Equipment/Classrooms использует last-write-wins.

EquipmentMaintenanceRecord реализован как append-only история через API. Поля: Id/EquipmentId
(Guid), PerformedOn (DateOnly), Description (Trim, 1–2000, CR/LF/TAB разрешены, остальные controls
запрещены), CreatedByUserId (Guid), CreatedAt (UTC DateTime). Domain не зависит от Identity/EF.
CreatedByUserId — автор регистрации, а не исполнитель; API получает его из текущей Identity-сессии.
Request содержит только performedOn/description, EquipmentId берётся из route; время задаёт сервер.
Response содержит id/equipmentId/performedOn/description/createdByDisplayName/createdAt, без Identity secrets.
Текущее DisplayName проецируется JOIN с AspNetUsers: переименование автора обновит подпись в UI.

Аддитивная миграция 20261023065739_EquipmentMaintenanceHistory создаёт только новую таблицу:
PerformedOn=date, CreatedAt=timestamptz, required/max length/check непустого описания,
FK Equipment и AspNetUsers с RESTRICT, индексы CreatedByUserId и
(EquipmentId ASC, PerformedOn DESC, CreatedAt DESC, Id DESC). Cascade Delete нет.
Физическое удаление Equipment с историей блокируется PostgreSQL и возвращает 409 с code
`equipment_maintenance_exists`. Для списания используется Retired; устройство без истории
по-прежнему можно удалить. Остальные входящие FK дают прежний общий конфликт.

GET/POST /api/equipment/{equipmentId}/maintenance: чтение для авторизованных сотрудников,
создание только Admin + существующий CsrfValidationFilter. PUT/PATCH/DELETE истории отсутствуют.
GET: default page=1/pageSize=20, пределы page 1–1000000 / size 1–100; порядок
PerformedOn DESC → CreatedAt DESC → Id DESC, AsNoTracking, Count/DTO JOIN/Skip/Take в БД.
Отсутствие Equipment даёт 404, пустая история — 200 с items=[]; ошибки валидации — 400,
конкретные FK-гонки при INSERT — 409, остальные ошибки не маскируются. Одна SaveChanges атомарна;
создание истории не меняет Status/UpdatedAt Equipment. No-store/Production HTTPS/
MustChangePassword и проверка cookies наследуются от существующего API.

React добавляет секцию в EquipmentDetailsDrawer и отдельную Ant Form Modal с DatePicker.
Дата работ передаётся YYYY-MM-DD через format(), без JavaScript Date/UTC-конверсии;
CreatedAt отображается в часовом поясе браузера. Query key содержит EquipmentId/page/pageSize,
после POST инвалидируется только история данного устройства и выбирается первая страница.
Обычный текст/переносы строк, loading/empty/error/retry, read-only Teacher/Manager, прежние
identity/CSRF/cache cleanup/abort и synchronous submit guard сохранены. Polling/retry POST нет.
Offset-страницы не являются snapshot при конкурентном добавлении записей.


### 6.3. Tickets

Назначение:

- Приём заявок учителей.
- Обработка заявок IT-администратором.
- Контроль выполнения.
- Хранение комментариев и истории.

Целевые сущности (на Stage 4.1 реализован только Ticket):

- Ticket.
- TicketComment.
- TicketHistoryEntry.
- TicketAttachment.

Основные поля Ticket:

- Id.
- Number.
- Title.
- Description.
- CreatedById.
- AssignedToId.
- EquipmentId.
- ClassroomId.
- Category.
- Priority.
- Status.
- CreatedAt.
- UpdatedAt.
- ResolvedAt.
- ClosedAt.

Номер заявки должен формироваться на сервере.

Учитель имеет доступ только к собственным заявкам, если дополнительные разрешения не предоставлены явно.

Реализовано Stage 4.1 (Implemented / Pending Independent Code Review, 24.10.2026):
Ticket private setters/Create, Title Trim1–200 без controls, Description Trim1–4000 с CR/LF/TAB.
Семь TicketCategory: PrintersScanners/Computers/NetworkInternet/Software/ProjectorsInteractiveBoards/
Accounts/Other. TicketStatus: New/InProgress/Waiting/Resolved/Closed; TicketPriority: Low/Normal/High/Critical.
Один AppDbContext, migration20261024153519_Tickets: таблица Tickets, required/length/enum/text/number
checks, unique Number и четыре FK-индекса. FK автора/исполнителя на AspNetUsers, nullable Classroom/
Equipment — RESTRICT; даты timestamptz. Категории расширяются кодом/allowlist/check migration,
отдельного управления справочником нет. Старые таблицы и migrations не менялись.

Number: PostgreSQL bigint sequence TicketNumbers, atomic nextval и InvariantCulture D6 → IT-000001.
После999999 строка растёт, не обрезается; unique index гарантирует уникальность, пропуски допустимы.
Номер неизменяем через API. Сервер задаёт Guid/CreatedById из Identity/UTC CreatedAt/New/Normal;
AssignedToId/UpdatedAt/ResolvedAt/ClosedAt=null. Request allowlist только title/description/category/
classroomId/equipmentId. Ссылки независимы и не перемещают Equipment. Existence precheck →field400,
конкретный FK race →409, SaveChanges атомарна, другие ошибки остаются безопасным500.
Equipment DELETE использует прежний общий FK409; изменение самого Equipment при создании Ticket нет.

Единственный endpoint POST /api/tickets: Teacher policy/CsrfValidationFilter/201 persisted DTO
без Location на отсутствующий GET. DTO содержит безопасные подписи classroomNumber/equipmentName.
Teacher/Teacher+Manager/Admin+Teacher разрешены, Manager/Admin-only403, anonymous401.
No-store/Production HTTPS/MustChangePassword/IsActive/stamp/cookies/logout сохранены.
GET списка/detail и обработка относятся к4.2; TicketComment/History/Attachment пока отсутствуют.

React /tickets: Teacher-only Ant Form и confirmation из201, другим ролям информационное сообщение.
ClassroomPicker и Equipment API/hooks переиспользованы для поиска350мс/page20/abort/clear/ID.
Existing Axios/fresh CSRF/mutation retry:false/sync submit guard/session/unmount guards;
confirmation только transient state, без storage/fake list cache/mutation response cache.
Plain text/русский UX; unknown outcome не повторяет POST и предлагает проверить результат у Admin.

Stage 4.1 принят владельцем в задании4.2; предыдущая запись описывает его исходный scope.
Дополнение Stage 4.2 (Implemented / Pending Independent Code Review,26.10.2026): GET list/detail
проверяют Admin либо CreatedById текущего Teacher до SQL Count/DTO projection; Manager-only403,
чужой Teacher detail404. Separate Admin+CSRF PUT status/priority/assignee принимают expected uint32
version. EF shadow uint IsRowVersion→xmin, UPDATE predicate/DbUpdateConcurrencyException→409;
no-op проверяет версию под FOR SHARE без UPDATE. Domain остаётся без EF/Identity. Назначение активного
Admin валидируется в короткой транзакции с user FOR UPDATE и membership/role FOR SHARE. Disable
не очищает прежние назначения. Migration20261026071737_TicketProcessing добавляет только два индекса;
Npgsql не создаёт системный xmin, старые Tickets/sequence/FK сохраняются. React list/detail routes,
identity+roles query scope, explicit refresh при409/unknown outcome, без auto mutation retry.
TicketHistoryEntry/инициатор изменений не реализованы до 4.3; это временный пробел требований истории.
Полные контракты/проверки — PROJECT_STATE §17 и README. Основная Development schema обновлена до4.2 по отдельному поручению26.10.2026 — PROJECT_STATE §18.

Дополнение Stage 4.3: один AppDbContext дополнен TicketComment и TicketHistoryEntry. Комментарии
append-only через GET/POST, Text Trim 1–4000, автор из Identity, время UTC; Closed допускается,
Ticket.UpdatedAt/xmin не меняются. GET history — только чтение. Три маршрута наследуют TicketReader;
Teacher ownership до чтения/сохранения, Admin все, Manager-only403, чужая404.
History хранит enum EventType и nullable типизированные old/new status/priority/assignee IDs:
Created, StatusChanged, PriorityChanged, AssigneeChanged, Closed. Закрытие даёт одно событие.
Create/processing добавляют историю в тот же SaveChanges/транзакцию. No-op и stale409 не оставляют
событий; прежние xmin/candidate locks сохранены. Public history write API нет.
Миграция20261026120215_TicketCommentsAndHistory создаёт две таблицы, шесть RESTRICT FK
(включая прежнего/нового исполнителя), checks формы события, timestamptz, длины и шесть индексов.
Страницы1/20, максимум100, page≤1000000; CreatedAt DESC,Id DESC; DTO JOIN без N+1.
Person — только id/displayName. Имена текущие, стабильные IDs сохраняются; UI это объясняет.
Старым Ticket история задним числом не создаётся. Изменение Equipment/Classroom не реализовано,
поэтому таких событий нет. React comments/history keys содержат id/page/pageSize/identity scope;
processing invalidation Tickets включает history, comment invalidation только данный Ticket/comments.
Основная Development БД обновлена до4.3 по отдельному поручению владельца27.10.2026;
backup/данные/sequence/xmin/keys/volumes и HTTP/assets проверены — PROJECT_STATE §21.

Дополнение Stage 4.4: TicketAttachment хранит Id/TicketId/UploadedById/OriginalFileName/ContentType/
SizeBytes/Content/CreatedAt UTC. Одна таблица TicketAttachments, Content=bytea в существующей PostgreSQL,
без файловых путей, public uploads или отдельного сервиса/volume. Метаданные и байты сохраняются
одной транзакцией. Миграция20261027052222_TicketAttachments аддитивна: required/varchar/timestamptz,
positive/max10MiB/octet_length/name/type/finite date/nonempty UUID checks, два RESTRICT FK,
индексы(TicketId ASC,CreatedAt DESC,Id DESC) и UploadedById. Существующие таблицы/sequence/xmin не меняются.

Отдельный ITicketAttachmentService в Application / TicketAttachmentService в Infrastructure.
GET/POST /api/tickets/{id}/attachments, GET /api/tickets/{id}/attachments/{attachmentId}/download.
TicketReader и ownership родителя до чтения/загрузки; Teacher только свои, Admin все, Manager-only403.
DTO списка выбирает только метаданные с JOIN текущего имени автора, включая отключённых.
Для upload MultipartReader с ограниченными заголовками/одной секцией, CSRF только через существующий
header до чтения формы, Kestrel и Caddy limit10551296 байт; фактическое ограниченное чтение10MiB+1.
Разрешены JPG/JPEG/PNG, соответствующий MIME, magic bytes и структура контейнера (PNG CRC/chunks/
IHDR/zlib header/IEND; JPEG frame/tables/scan/markers/EOI). Полного pixel decode, re-encoding,
санитизации и malware scanning нет. Содержимое всегда недоверенное. Имена отображаемые, до180,
без controls/format controls/path separators/двойных расширений и опасных символов.

После чтения файла короткая транзакция берёт Ticket FOR NO KEY UPDATE, повторно проверяет ownership,
считает вложения и вставляет не более пяти. Блокировка не обновляет Ticket xmin/UpdatedAt/status и
не создаёт TicketHistoryEntry. Deadlock/serialization и конкретные FK races дают409 без auto retry.
Download проверяет TicketId+AttachmentId, возвращает application/octet-stream, attachment с framework
encoding filename*, nosniff и no-store; range/static URL/inline preview отсутствуют.

React metadata query содержит ticketId и identity/roles scope, AbortSignal и общий private-cache cleanup.
File/Blob только в transient component state/локальных переменных, без query/mutation binary cache/storage.
Свежий CSRF на каждый POST, sync double-submit guard, отмена/late-response guards, retry отсутствует.
Неопределённый upload блокирует повтор до успешного явного refresh только данного attachments query.
Создание сохраняет JSON API: Ticket201, затем последовательные отдельные uploads; ошибка останавливает
последовательность и показывает сохранённый номер/результат каждого файла/переход в карточку.
Blob download использует существующий Axios и освобождает object URL. Новых зависимостей нет.

### 6.4. Tasks

Назначение:

- Создание поручений руководителем.
- Назначение исполнителя.
- Контроль сроков.
- Контроль приоритетов.
- Отслеживание выполнения.

Основные сущности:

- WorkTask.
- TaskComment.
- TaskHistoryEntry.

Название WorkTask используется для предотвращения путаницы с System.Threading.Tasks.Task.

Основные поля WorkTask:

- Id.
- Title.
- Description.
- CreatedById.
- AssignedToId.
- EquipmentId.
- Priority.
- Status.
- DueDate.
- CreatedAt.
- UpdatedAt.
- CompletedAt.

Руководитель управляет приоритетом, сроком и назначением созданного поручения.

Исполнитель может изменять рабочий статус и оставлять комментарии, но не менять приоритет или срок без разрешения.

Реализация5.1: WorkTask/private setters/Create; отдельные TaskPriority/TaskStatus; Title Trim1–200,
optional Description Trim≤4000/blank→null, server identity/UTC/New, required DateOnly DueDate без
запрета прошлых дней. Request принимает только title/description/assignedToId/priority/dueDate/equipmentId.
Один AppDbContext, migration20261028160510_WorkTasks: одна таблица,3 RESTRICT FK,2 составных
ownership indexes и EquipmentId index. Candidate user FOR UPDATE + Admin membership/role FOR SHARE
в транзакции с insert; общий узкий helper прежнего Ticket assignment. Чтение AsNoTracking/DTO JOIN/
Count+Skip+Take, CreatedAt DESC/Id DESC. DueDate=date; UTC timestamps=timestamptz. Runtime option
Npgsql.DisableDateTimeInfinityConversions=true сохраняет буквальные границы календарных дат.

Фактический API префикс5.1 — `/api/work-tasks`.
POST только Manager+CSRF; GET list created/свои Manager либо assigned/личные Admin; safe default,
оба scope для Manager+Admin. Detail объединяет эти основания, чужая404. Teacher-only403/anonymous401.
Manager lookups assignees/equipment возвращают только необходимые подписи с server search/pages.
React /tasks и /tasks/:id: список/форма/карточка, Admin read-only, identity-scoped cache/abort/fresh
CSRF/no POST retry/unknown-outcome warning. Изменения/выполнение/история/комментарии Tasks остаются
планом5.2/5.3; не реализованы. Полные контракты и проверка — README и docs/reports/STAGE_5_1_REPORT.md.

**Дополнение 5.2 (02.11.2026, Implemented / Pending Independent Code Review).**
`WorkTask.ChangeStatus` контролирует рабочие переходы. Только назначенный Admin вызывает
`PUT /api/work-tasks/{id}/status` с CSRF и ожидаемым xmin. EF использует теневое свойство
Version. При повторе текущего статуса сервер проверяет xmin под блокировкой FOR SHARE, не выполняя
UPDATE. Устаревшая версия и недопустимый переход возвращают 409 с разными кодами.

SchoolCalendar получает время через TimeProvider и определяет календарную дату в SchoolTimeZone.
Список и карточка используют одно выражение просрочки. Фильтры, сортировка и пагинация выполняются
в SQL. React запрашивает данные при возврате во вкладку; при конфликте или потере ответа требуется
явное обновление карточки. Новых таблиц, миграций или слоёв нет.
[Контракты и проверка](../reports/STAGE_5_2_REPORT.md).

### 6.5. Dashboard

Dashboard — представление данных из существующих модулей.

Не создавать отдельные таблицы для показателей Dashboard без необходимости.

Данные должны агрегироваться из Tickets и Tasks.

Dashboard администратора должен показывать:

- Новые IT-заявки.
- Заявки в работе.
- Активные поручения.
- Просроченные поручения.
- Срочные задачи.

Dashboard руководителя показывает состояние его поручений.

Dashboard учителя показывает собственные заявки.

Реализовано Stage 6 (15.11.2026; проверено, доставлено и опубликовано): пять read-only endpoint-ов
`/api/dashboard/admin`, `/api/dashboard/admin/work`, `/api/dashboard/admin/history`,
`/api/dashboard/manager`, `/api/dashboard/teacher`. Новых таблиц, счётчиков и snapshot-хранилищ нет;
панель читает существующие Tickets и Tasks. Область владения не расширена: администратор видит все
заявки и только поручения, назначенные ему, руководитель — только созданные им поручения,
преподаватель — только свои заявки; дополнительная роль не расширяет свою панель. Объединение
заявок и поручений выполняется в базе (UNION ALL с ORDER BY и серверной пагинацией), без жёсткого
ограничения окна.

### 6.6. Audit

Значимые действия фиксируются в истории.

Минимальный набор:

- Создание.
- Изменение статуса.
- Изменение исполнителя.
- Изменение срока.
- Изменение приоритета.
- Закрытие заявки.
- Завершение поручения.

История должна содержать инициатора действия и дату события.

Реализовано Stage 6 (15.11.2026; проверено, доставлено и опубликовано): единая лента истории действий
Admin показывает события всех заявок и события поручений, назначенных текущему администратору сейчас
(после переназначения прежний исполнитель историю не видит). Отдельного хранилища аудита,
логирования действий всех пользователей и auth-аудита нет. Пробел: событие «изменение связанных
устройств» в истории заявки не фиксируется — такого endpoint-а у заявки не существует.

Не записывать пароли, cookie, секреты или чувствительное содержимое запросов в технические логи.

## 7. PostgreSQL и Entity Framework Core

Использовать PostgreSQL и Npgsql EF Core Provider, совместимый с .NET 10 / EF Core 10.

Начальная архитектура использует один AppDbContext.

EF Core migrations хранятся в Infrastructure.

Принципы:

- Guid для основных идентификаторов.
- UTC для временных меток.
- Уникальные индексы для логически уникальных полей.
- Внешние ключи для связанных сущностей.
- Индексы для поисковых запросов.
- Явное управление удалением связанных записей.
- AsNoTracking для read-only запросов.
- Проекции в DTO для списков.
- Пагинация на сервере.
- CancellationToken для асинхронных операций.

Не выполнять автоматическое применение миграций при каждом старте production-приложения без отдельного механизма контроля.

Не добавлять миграции до появления необходимых сущностей.

## 8. API

Все бизнес-endpoints должны использовать префикс `/api`.

Планируемые маршруты:

```text
/api/auth/...
/api/users/...
/api/equipment/...
/api/classrooms/...
/api/tickets/...
/api/work-tasks/...
/api/dashboard/...
```

Health endpoints:

```text
GET /api/health/live
GET /api/health/ready
```

Liveness проверяет работу приложения.

Readiness проверяет готовность зависимостей, включая PostgreSQL.

Проверки должны предоставлять минимальную информацию без раскрытия секретов.

Для ошибок использовать ProblemDetails.

Для списков использовать серверную пагинацию.

Рекомендуемые ответы:

- 200 — успешное чтение или обновление.
- 201 — создание.
- 204 — успешная операция без тела.
- 400 — некорректный запрос.
- 401 — пользователь не авторизован.
- 403 — доступ запрещён.
- 404 — запись не найдена.
- 409 — конфликт состояния.
- 500 — внутренняя ошибка.

Коды ответа определяются фактической семантикой операции, а не используются механически.

## 9. Frontend

Использовать:

- React.
- TypeScript.
- Vite.
- React Router.
- Ant Design.
- TanStack Query.
- Axios.

Применять feature-based организацию исходного кода.

```text
src/
├── app/
│   ├── providers/
│   ├── router/
│   └── layouts/
├── pages/
├── features/
│   ├── auth/
│   ├── equipment/
│   ├── tickets/
│   └── tasks/
├── components/
├── api/
├── types/
└── main.tsx
```

Каждый feature-модуль может содержать:

- components.
- hooks.
- api.
- types.
- utils.

Не создавать папки и абстракции для функциональности, которая ещё не реализуется.

Интерфейс на русском языке.

### 9.1. Навигация

Главное меню:

- Главная.
- Заявки.
- Оборудование.
- Кабинеты.
- Поручения.
- Настройки.

Пункты меню и действия отображаются в зависимости от полномочий пользователя.

### 9.2. UI

Использовать Ant Design.

Основные элементы:

- Layout.
- Menu.
- Table.
- Form.
- Modal.
- Drawer.
- Tag.
- Badge.
- DatePicker.
- Select.
- Input.

Не создавать собственную дизайн-систему на первом этапе.

### 9.3. Работа с сервером

TanStack Query отвечает за:

- Загрузку данных.
- Кеширование.
- Инвалидацию запросов.
- Состояния загрузки.
- Обработку ошибок.

Axios используется как HTTP-клиент.

Frontend не должен содержать бизнес-правила авторизации, которые не продублированы на сервере.

### 9.4. Обработка форм

Все формы должны предоставлять:

- Валидацию.
- Понятные сообщения об ошибках.
- Индикатор отправки.
- Защиту от случайных повторных отправок.

## 10. Конкурентное редактирование

Для изменяемых сущностей предусмотреть возможность оптимистического контроля конкурентных изменений.

В PostgreSQL не использовать SQL Server-specific rowversion.

При необходимости использовать подходящий concurrency token, например xmin через поддерживаемый механизм Npgsql или явно управляемую версию записи.

Конфликт изменения должен обрабатываться предсказуемо, например с HTTP 409 и предложением обновить данные.

Реализацию добавлять тогда, когда появляются сценарии конкурентного редактирования.

## 11. Развёртывание

### 11.1. Окружения

Предусмотреть два окружения:

Development — локальная разработка.

Production — размещение на выделенном или согласованном школьном компьютере.

### 11.2. Docker Compose

Сервисы:

- schoolcrm-api.
- schoolcrm-db.
- schoolcrm-web.

schoolcrm-web включает Caddy и собранные статические файлы React.

Foundation использует две отдельные проектные Docker-сети: web (bridge, Caddy ↔ API) и database (`internal: true`, API ↔ PostgreSQL). Web-контейнер не подключён к database. Режим bridge у web необходим для публикации Caddy на localhost: Docker не публикует порты контейнера, подключённого только к сетям `internal: true`.

PostgreSQL использует persistent volume.

Порт PostgreSQL не публикуется на интерфейсы хоста.

Backend не должен напрямую публиковаться в школьную сеть; доступ через reverse proxy.

Для первоначальной разработки публиковать web-порт только на localhost.

Доступ с других устройств включать только на согласованном сервере после проверки безопасности.

### 11.3. Reverse proxy

Caddy должен:

- Отдавать React SPA.
- Проксировать `/api/*` на backend.
- Поддерживать fallback на index.html для маршрутов frontend.
- Поддерживать HTTPS в production.
- Работать без обращения к внешним CDN во время обычной эксплуатации.

Сертификаты должны быть доверенными на рабочих станциях пользователей.

Не считать самоподписанный сертификат автоматически доверенным.

### 11.4. Локальная сеть

Адреса серверов и сетевые параметры определяются при развёртывании.

Не использовать жёстко заданные школьные IP-адреса в исходном коде.

DNS-имя и сертификат конфигурируются отдельно для конкретной сети.

Отсутствие внешнего интернет-соединения не должно препятствовать использованию основных функций.

## 12. Безопасность

- Сотрудники используют персональные учётные записи.
- Публичной регистрации нет.
- Права доступа проверяются на backend.
- Используется безопасное хранение паролей средствами Identity.
- Cookies защищаются соответствующими параметрами.
- State-changing endpoints защищаются от CSRF.
- Применяется HTTPS в рабочей сети.
- Секреты не коммитятся в Git.
- База данных изолирована.
- Вложения доступны только авторизованным пользователям с нужными разрешениями.
- Вложения проверяются по типу, размеру и допустимому содержимому.
- Не допускается раскрытие внутренних деталей исключений пользователям.
- Реальные персональные данные не используются во время разработки.

До использования с реальными данными необходимо согласование с ответственными лицами школы и выполнение применимых требований безопасности.

## 13. Логирование и наблюдаемость

Использовать Serilog.

Логировать:

- Запуск и остановку приложения.
- Ошибки.
- Неуспешные инфраструктурные операции.
- Значимые технические события.
- Время выполнения запросов при необходимости.

Не логировать пароли, токены, cookie и секреты.

Журнал действий пользователей в бизнес-сущностях отделён от технических логов.

Prometheus, Grafana и другие системы наблюдаемости не являются обязательной частью MVP.

## 14. Тестирование

### Unit Tests

Проверяют:

- Бизнес-правила.
- Допустимые переходы статусов.
- Правила назначения.
- Правила приоритетов.
- Вычисление просрочки.

### Integration Tests

Проверяют:

- HTTP endpoints.
- Доступ по ролям.
- Взаимодействие с PostgreSQL.
- Операции создания и изменения.
- Обработку ошибок.

Для database integration tests предпочтительно использовать настоящую PostgreSQL в изолированном тестовом окружении, а не подменять её EF Core InMemory Provider.

### Frontend Tests

При появлении функциональных компонентов добавить тесты критически важных пользовательских сценариев.

## 15. Резервное копирование

Перед рабочей эксплуатацией необходимо:

- Настроить резервное копирование PostgreSQL.
- Хранить копии вне основного диска сервера.
- Определить политику хранения копий.
- Проверить процедуру восстановления.
- Документировать порядок действий при сбое.

Резервное копирование Docker Volume не должно заменять корректную процедуру резервирования базы данных.

## 16. Этапы реализации

1. Foundation.
2. Authentication.
3. Equipment & Classrooms.
4. Tickets.
5. Tasks.
6. Dashboard & Audit.
7. Testing & Security.
8. Local Production Deployment.

Текущий этап: Stage 6 — Dashboard & Audit (Completed — проверено, независимо reviewed, доставлено и опубликовано, 15.11.2026). Основной архитектурный подход сохранён.

Первоначальный аудит выполнен на Stage 0 — Project Preparation. После проверки семи документов и исправления статусных неточностей Stage 0 завершён. Архитектурные решения не изменялись.

## 17. Правила изменения архитектуры

Codex должен следовать данному документу.

Codex может предлагать архитектурные улучшения, но не должен самостоятельно внедрять существенные изменения:

- Замена базы данных.
- Переход на микросервисы.
- Добавление брокера сообщений.
- Изменение способа авторизации.
- Добавление новых бизнес-модулей.
- Изменение основных зависимостей проектов.

Такие решения требуют предварительного согласования владельца проекта.

Документация должна отражать фактически реализованную систему. Планируемые компоненты нельзя описывать как уже работающие.
