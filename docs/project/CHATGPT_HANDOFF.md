# SchoolCRM — ChatGPT Handoff

**Последнее обновление:** 15.11.2026
**Проект:** SchoolCRM  
**Статус:** Active Development  
**Последний принятый этап:** Stage 5.3 — Контроль руководителя, отмена, комментарии и история (Completed / Accepted, 14.11.2026)
**Текущий этап:** Stage 7 — Testing & Security: техническая часть проверена, independently reviewed, delivered and published (15.11.2026); **этап не завершён** — согласование пилота со школой не получено (внешний gate).
**Основной Development:** [localhost:8080](http://localhost:8080) обслуживает техническую часть Stage 7; схема — 11 миграций, миграций Stage 7 нет (подтверждённый no-op), данные, тома и ключи сохранены.
**Следующее действие:** решение владельца и школы по согласованию пилота; Stage 8 (Local Production Deployment) не авторизован. Доставка и публикация технической части выполнены по AGENTS §16.1 (commits `06c7343`, `cf30a05`; PROJECT_STATE §42).
**Отчёт этапа:** [docs/reports/STAGE_7_REPORT.md](../reports/STAGE_7_REPORT.md)

---

## 1. Назначение этого документа

Этот документ предназначен для восстановления контекста разработки SchoolCRM при переходе в новый чат ChatGPT.

ChatGPT выступает техническим архитектором, консультантом и независимым Code Reviewer проекта.

Основную реализацию исходного кода выполняет Codex, запущенный на MacBook владельца проекта.

ChatGPT помогает:

- Планировать архитектуру.
- Определять этапы разработки.
- Составлять подробные промпты для Codex.
- Проверять результаты реализации.
- Анализировать исходный код из ZIP-архивов.
- Выявлять ошибки и архитектурные проблемы.
- Подготавливать задания на исправление ошибок.
- Контролировать соблюдение продуктовых требований.

Важно: перед рекомендациями по изменениям необходимо изучать актуальное состояние проекта.

## 2. Что представляет собой SchoolCRM

SchoolCRM — локальная веб-система для автоматизации повседневной работы IT-специалиста школы.

Система предназначена для размещения на собственном компьютере или сервере в локальной сети образовательной организации.

У проекта есть только три основных бизнес-модуля.

### 2.1. IT Tickets

Приём технических заявок от учителей.

Учитель может создать обращение о неисправности компьютера, принтера, сканера, сети или другого оборудования.

IT-специалист получает заявку, обрабатывает её, изменяет статус, добавляет комментарии и закрывает после выполнения.

### 2.2. Equipment Management

Учёт и быстрый поиск школьного IT-оборудования.

Особое внимание:

- Принтерам.
- Коммутаторам.
- Компьютерам.
- Сканерам.
- Сетевому оборудованию.

Оборудование привязывается к кабинетам.

Поддерживаются поиск, фильтрация, IP-адреса, серийные и инвентарные номера, статус и история обслуживания.

IP-адрес необязателен, поскольку неуправляемые коммутаторы могут не иметь собственного IP.

### 2.3. Manager Tasks

Система поручений непосредственного руководителя IT-специалиста.

Руководитель может:

- Создать поручение.
- Назначить исполнителя.
- Установить приоритет.
- Установить срок.
- Контролировать выполнение.

Исполнитель может изменять разрешённые рабочие статусы, добавлять комментарии и завершать задачи.

Приоритет и сроки остаются под контролем руководителя.

## 3. Строгие ограничения продукта

SchoolCRM НЕ должна превращаться в электронный дневник, школьную ERP или систему управления образовательным процессом.

Не реализовывать:

- Учёт оценок.
- Успеваемость учеников.
- Посещаемость.
- Электронные журналы.
- Расписание уроков.
- Учебные планы.
- Учёт учеников.
- Родительские кабинеты.
- Бухгалтерию.
- Другие несвязанные школьные модули.

Новые бизнес-функции добавляются исключительно по желанию владельца проекта.

ChatGPT и Codex не должны самостоятельно расширять scope проекта.

## 4. Технологический стек

### Backend

- C#.
- .NET 10.
- ASP.NET Core Web API.
- Entity Framework Core 10.
- PostgreSQL.
- ASP.NET Core Identity.
- Serilog.
- OpenAPI.
- xUnit.

### Frontend

- React.
- TypeScript.
- Vite.
- Ant Design.
- React Router.
- TanStack Query.
- Axios.

### Infrastructure

- Docker.
- Docker Compose.
- Caddy.
- Git.
- GitHub.

### Architecture

Используется модульный монолит.

Backend состоит из:

- SchoolCRM.Api.
- SchoolCRM.Application.
- SchoolCRM.Domain.
- SchoolCRM.Infrastructure.

Микросервисы не используются.

RabbitMQ, Redis, Kubernetes и дополнительные архитектурные компоненты не добавляются без реальной необходимости.

## 5. Организация разработки

Проект находится на MacBook:

`~/Documents/schoolcrm`

Разработка выполняется через приложение Codex.

Исходный код хранится в Git-репозитории, связанном с GitHub.

Рабочий процесс:

1. ChatGPT помогает определить следующую задачу.
2. ChatGPT составляет технический промпт.
3. В Codex создаётся отдельный чат для новой итерации.
4. Codex изучает Markdown-документацию проекта.
5. Codex реализует строго согласованный функционал.
6. Codex запускает сборку и тесты.
7. Владелец проекта передаёт результат в ChatGPT.
8. ChatGPT проводит независимый Code Review.
9. При необходимости исправления возвращаются в Codex.
10. После проверки владелец создаёт Git-коммит и отправляет изменения на GitHub.

Предпочтительная модель работы Codex: High для сложных этапов, Medium для небольших изменений.

Ultra использовать только при необходимости.

## 6. Документация проекта

В корне репозитория находятся:

- AGENTS.md — постоянные инструкции Codex.
- README.md — информация о проекте и запуске.

Проектные документы находятся в docs/project/:

- docs/project/REQUIREMENTS.md — требования и границы проекта.
- docs/project/ARCHITECTURE.md — техническая архитектура.
- docs/project/ROADMAP.md — этапы разработки.
- docs/project/PROJECT_STATE.md — фактическое состояние реализации.
- docs/project/NEXT_STEPS.md — ближайшие задачи.
- docs/project/CHATGPT_HANDOFF.md — передача контекста между чатами ChatGPT.

Отчёты и результаты независимых review лежат в docs/reports/, инструкции разработки — в docs/development/:

- docs/reports/STAGE_7_REPORT.md — отчёт Stage 7 (проверка ролей, доступа, миграций, резервного копирования и офлайн-работы).
- docs/development/BACKUP_RESTORE.md — резервное копирование и проверка восстановления.

Актуальный исходный код и PROJECT_STATE.md определяют фактически реализованную функциональность.

CHATGPT_HANDOFF.md содержит дополнительный контекст совместной работы с ChatGPT.

Если документы противоречат фактическому коду, необходимо выявить расхождение, а не предполагать, что документация автоматически верна.

## 7. История разработки

### Stage 0 — Project Preparation

Статус: Completed.

Подготовлены семь исходных Markdown-документов.

Утверждены:

- Три основных бизнес-модуля.
- Технологический стек.
- Модульный монолит.
- Архитектура backend.
- Общая структура frontend.
- Docker Compose.
- Правила работы с Codex.
- Порядок Code Review.

Codex провёл первоначальный аудит документации.

Выявленные небольшие несогласованности были переданы на исправление во время Foundation.

### Stage 1 — Foundation

Статус: Completed / Accepted.

Codex создал техническую основу проекта.

Реализованы:

- .NET Solution.
- Четыре backend-проекта.
- React + TypeScript frontend.
- Ant Design Layout.
- React Router.
- TanStack Query.
- Axios API Client.
- PostgreSQL.
- EF Core.
- Docker Compose.
- Caddy.
- Health Checks.
- Global Exception Handling.
- ProblemDetails.
- Serilog.
- Базовые тесты.

Приложение успешно открывалось на:

`http://127.0.0.1:8080`

Были проверены работа интерфейса и доступность API/PostgreSQL.

ChatGPT провёл независимую статическую проверку ZIP-архива проекта.

Foundation принят владельцем проекта.

Изменения загружены на GitHub.

### Stage 2.1 — Backend Authentication

Статус: Completed / Accepted.

Реализованы:

- ASP.NET Core Identity.
- ApplicationUser.
- Миграция таблиц Identity в PostgreSQL.
- Роли Admin, Manager, Teacher.
- Поддержка нескольких ролей.
- Cookie Authentication.
- CSRF-защита.
- Endpoint входа.
- Endpoint выхода.
- Endpoint текущего пользователя.
- Endpoint выдачи CSRF-токена.
- Ограничение попыток входа.
- Account Lockout.
- Data Protection key persistence.
- CLI-инициализация первого администратора.
- Интеграционные тесты.

API:

`POST /api/auth/login`

`POST /api/auth/logout`

`GET /api/auth/me`

`GET /api/auth/csrf`

По отчёту Codex:

- 9 unit tests passed.
- 40 integration tests passed.
- Backend build passed.
- Frontend build passed.
- Docker Compose passed.
- Health checks passed.

ChatGPT провёл независимый статический Code Review ZIP-архива Stage 2.1.

Критических ошибок при статическом анализе не выявлено.

Фактический повторный запуск всех .NET/Docker-тестов средой ChatGPT не подтверждался.

Владелец сообщил о создании Git-коммита после приёмки Stage 2.1.

Статус push именно этого коммита необходимо проверять по актуальному Git-репозиторию.

### Stage 2.2 — Frontend Authentication

Статус: Completed / Accepted. В задании Stage 2.3.1 от 21.10.2026 владелец подтвердил
Code Review и приёмку Stage 2.2. Следующие результаты описывают проверку Stage 2.2 от 20.10.2026.

Реализованы `/login` на Ant Design, typed Axios auth API, единый текущий пользователь через
TanStack Query `/me`, защищённые маршруты, безопасный возврат на исходный URL, Header с именем
и всеми назначенными ролями, logout с отменой запросов и удалением приватного query cache.
Есть loading/validation/error states на русском. Сетевая ошибка не выдаётся за logout;
403 отделён от 401. Admin отображается как IT-специалист и не считается Manager.

Cookie/CSRF backend и его контракты не менялись. Перед каждым POST получается новый CSRF
`{requestToken,headerName}`, токен не кешируется и после смены identity повторно не используется.
Session tokens/пароли не сохраняются в localStorage/sessionStorage. Backend не переписан.
В Stage 2.2 Sidebar сохранён, бизнес-разделы оставались заглушками; управление сотрудниками
добавлено позднее только на backend в Stage 2.3.1 (§15).

Фактически выполнены:

- `npm ci`, TypeScript и production build; npm audit — 0 vulnerabilities.
- 37 frontend tests (Vitest/Testing Library/jsdom, dev dependencies).
- Backend restore/build без ошибок/предупреждений; 9 unit + 40 integration tests на настоящей
  изолированной PostgreSQL, 0 failed / 0 skipped.
- Compose config/build/up, три сервиса healthy, HTTP smoke и React через Caddy.
- Настоящий браузер с временным вымышленным Admin + Teacher: форма, неверный пароль, вход,
  возврат на `/equipment`, имя/роли, сохранение после reload, redirect с login, logout и повторный вход.
- Сетевая ошибка при остановке только тестового Caddy и успешное повторение после запуска.
- Responsive 320×760 и 1280×800 без горизонтальной прокрутки.

Добавлен `scripts/auth-browser-environment.mjs`: отдельный временный Compose с PostgreSQL/key ring
в tmpfs и случайными реквизитами вне Git. Это окружение для браузерной проверки, не автоматический
E2E runner. Временные контейнеры/сети и реквизиты удалены; рабочие пользователи/данные не менялись.
Вход владельца рабочей учётной записью и Production HTTPS/cookies в Stage 2.2 — **Not Verified**.
Сохраняются предупреждения Vite о chunk ~881 kB / 285 kB gzip и npm/macOS о fsevents.
AGENTS/REQUIREMENTS/ARCHITECTURE не менялись; в ARCHITECTURE остаётся историческая строка статуса 2.1.
Коммит и push Stage 2.2 не выполнялись; исходный HEAD — 6d6275c.

## 8. Замечания после Code Review

### 8.1. IP-адреса за Caddy

Текущий rate limiter использует IP-адрес клиента.

Перед использованием в школьной сети необходимо проверить корректную обработку Forwarded Headers.

Прокси должен считаться доверенным только при корректно ограниченных источниках.

Нельзя допускать произвольную подмену клиентского IP.

### 8.2. CSRF для будущих API

Серверная CSRF-защита реализована для login/logout, Users API, Classrooms API, Equipment API и обязательной смены пароля.

Для будущих заявок и поручений нужно обеспечить CSRF-защиту всех state-changing endpoints.

Необходимо добавить интеграционные тесты.

### 8.3. Production Infrastructure

Перед реальным развёртыванием потребуются:

- HTTPS с доверенными сертификатами.
- Firewall.
- Разграничение сетевого доступа.
- Резервное копирование.
- Проверка восстановления.
- Настройка production secrets.
- Безопасная конфигурация reverse proxy.
- Проверка требований к защите рабочих данных.

Эти работы относятся к соответствующим будущим этапам.

## 9. Состояние перед Stage 2.3.2 (историческое)

Последняя принятая итерация — **Stage 2.3.1 — Backend User Management**.
В задании 2.3.2 владелец подтвердил независимый Code Review без блокирующих замечаний,
приёмку, выполненные commit и push. Подробности backend — §15; текущая React-итерация — §16.
Development-БД получила только новую аддитивную миграцию, прежние поля пользователей и роли
сохранены. Первоначальный Admin и его пароль не изменены.
Stage 2.3.2 реализован, ожидает независимого Code Review. Следующий этап не разрешён.

## 10. Историческая область принятого Stage 2.2

Цель: реализовать полноценную авторизацию через React.

Реализованные функции:

- Страница входа.
- Форма логина и пароля.
- Интеграция с существующим API.
- Получение CSRF-токена.
- Корректная отправка защищённых запросов.
- Получение текущего пользователя.
- Хранение состояния авторизации без хранения токенов в localStorage.
- Защищённые маршруты.
- Перенаправление неавторизованных пользователей.
- Отображение имени и ролей пользователя.
- Выход из системы.
- Обработка ошибок входа.
- Состояния загрузки.

Серверная авторизация уже реализована.

Переписывать backend без необходимости нельзя.

Stage 2.2 не должен включать:

- Реестр оборудования.
- IT-заявки.
- Поручения руководителя.
- Полноценное управление пользователями.
- Несогласованные новые функции.

Stage 2.3.1 отдельно разрешён владельцем 21.10.2026 и впоследствии принят (§15).
Stage 2.3.2 отдельно разрешён заданием владельца и реализован (§16).
Новые бизнес-модули автоматически не разрешаются.

## 11. Принципы Code Review

При получении архива проекта ChatGPT должен оценивать:

### Backend

- Архитектуру.
- Dependency Injection.
- EF Core.
- PostgreSQL.
- Обработку ошибок.
- Валидацию.
- Авторизацию.
- Безопасность.
- Тесты.

### Frontend

- React.
- TypeScript.
- Разделение ответственности.
- Маршрутизацию.
- API Client.
- Обработку ошибок.
- Управление состоянием.
- Безопасность авторизации.

### Infrastructure

- Dockerfile.
- Docker Compose.
- Caddy.
- Docker Networks.
- Переменные окружения.
- Изоляцию PostgreSQL.
- Работоспособность конфигурации.

### Отчёт

Замечания разделять по приоритетам:

- Critical — блокирует приёмку.
- High — желательно исправить до перехода.
- Medium — плановое исправление.
- Low — необязательное улучшение.

Не требовать переписывания работающей архитектуры ради субъективных предпочтений.

Не утверждать, что тесты были запущены, если выполнен только статический анализ.

## 12. Как взаимодействовать с владельцем

Владелец проекта предпочитает:

- Подробные, практически применимые промпты для Codex.
- Поэтапную разработку.
- Понятные объяснения архитектурных решений.
- Минимум ненужных абстракций.
- Проверку реализации перед следующим этапом.
- Git-коммиты после завершения итераций.
- Экономию лимитов Codex.
- Не добавлять функции без необходимости.

ChatGPT должен помогать принимать технические решения, а не просто соглашаться с каждым предложением Codex.

Если обнаружена ошибка, нужно объяснить проблему и предложить конкретное исправление.

Если решение качественное, не нужно придумывать необязательные доработки.

## 13. Правила восстановления контекста

При открытии нового чата ChatGPT:

1. Прочитать docs/project/CHATGPT_HANDOFF.md.
2. Изучить docs/project/PROJECT_STATE.md.
3. Изучить docs/project/NEXT_STEPS.md.
4. При необходимости изучить docs/project/ARCHITECTURE.md и docs/project/REQUIREMENTS.md.
5. Уточнить текущий этап по актуальным файлам.
6. Не считать предыдущие выводы Code Review доказательством состояния нового кода.
7. Продолжить планирование с последнего подтверждённого этапа.

Для глубокого Code Review владелец предоставляет актуальный ZIP-архив исходного кода.

В рамках проекта GitHub является хранилищем исходного кода, а Markdown-документы служат источником согласованных решений и состояния разработки.

## 14. Правила обновления этого файла

Обновлять docs/project/CHATGPT_HANDOFF.md после каждой принятой значимой итерации.

При обновлении:

- Указать новый завершённый этап.
- Записать ключевую реализованную функциональность.
- Зафиксировать результаты Code Review.
- Добавить обнаруженные риски.
- Зафиксировать существенные архитектурные решения.
- Указать следующий этап.

Сохранять важную историю предыдущих решений.

Не копировать сюда весь исходный код и не превращать файл в журнал каждого изменения.

**Цель документа — позволить продолжить работу над SchoolCRM в новом чате без необходимости восстанавливать всю историю переписки вручную.**


## 15. Stage 2.3.1 — Backend User Management

**Статус:** Completed / Accepted. Реализован и проверен 21.10.2026. В задании Stage 2.3.2
владелец подтвердил независимый Code Review без блокирующих замечаний и выполненные commit/push.
Принятый commit — `f707ee0`. Ниже сохранена история реализации и её первоначальных проверок.

Добавлены GET /api/users и /api/users/{id}, POST /api/users, PUT /api/users/{id},
PUT /api/users/{id}/roles, POST /api/users/{id}/disable, /enable, /reset-password.
Список поддерживает серверную пагинацию до 100 записей, поиск по логину/имени, фильтры роли/
активности и стабильный порядок. Все Users endpoints используют Admin policy и no-store,
все изменяющие — реальный CsrfValidationFilter. Teacher/Manager не управляют пользователями.
DTO не раскрывают Identity-секреты. Разрешены Teacher, Manager или обе роли. Назначение Admin
и любые изменения аккаунтов, уже имеющих Admin, через Users API запрещены.

Application содержит контракты/валидацию/IUserManagementService; Infrastructure — Identity/EF
реализацию; Api — endpoints/HTTP integration. Сохранён один DbContext и существующая архитектура.
Изменения атомарны, блокировка строки сериализует операции над аккаунтом; Identity concurrency
и уникальный индекс логина обрабатываются безопасно, включая параллельное создание.

В ApplicationUser добавлены IsActive, MustChangePassword, CreatedAt, UpdatedAt. DisplayName уже был.
Миграция 20261021052133_UserManagement добавляет только поля: активность true, обязательная смена
false для прежних аккаунтов, CreatedAt=время миграции (истории дат не было), UpdatedAt=null.
Upgrade со старым Admin и повторное применение проверены на отдельной PostgreSQL. Development
migration выполнена явной CLI-командой дважды, сравнение агрегированных отпечатков подтвердило
неизменность прежних полей Identity и ролей. Реальные персональные данные и секреты не выводились.

Сервер создаёт случайный временный пароль при create/reset, возвращает Admin один раз
{user,temporaryPassword}. В БД только хеш, пароль не попадает в логи/URL/документы/внешние сервисы.
Сотрудник получает пароль лично безопасным способом, при потере ответа нужен новый reset.
Для реальной сети необходим HTTPS. Публичной регистрации и фиксированных паролей нет.

Login/me дополнены mustChangePassword. До обязательной смены backend разрешает только
csrf/me/logout/change-password. POST /api/auth/change-password требует текущий временный и
новый пароли, CSRF, авторизацию, rate limit и прежнюю Identity password policy; новый пароль
должен отличаться от временного. Ошибочные проверки учитывают lockout. Успех — 204 и logout,
потом новый login. React добавляет только обязательную форму и очистку query cache.
Интерфейс списка/создания/редактирования сотрудников отсутствует.

Отключение запрещает login и меняет SecurityStamp; enable не восстанавливает старые cookies.
IsActive отделён от LockoutEnd, reset/enable не снимают временную блокировку. Старые cookies
отзываются также при изменении профиля/ролей и reset. Активность/stamp проверяются на КАЖДОМ
запросе с cookie; Identity validator раз в 5 минут сохранён для обновления principal. Это добавляет
одно чтение БД на запрос; уже выполняющийся запрос отзыв не прерывает.

Фактические проверки:

- dotnet restore --locked-mode/build: Passed, 0 ошибок/предупреждений.
- Docker Release: **23 unit + 54 integration, 0 failed / 0 skipped**, изолированная реальная PostgreSQL.
- npm ci/typecheck: Passed, audit 0; **41 frontend tests**, production build Passed.
- Compose config/build/up: Passed, три сервиса healthy; рабочий HTTP smoke Passed.
- Отдельный disposable Compose: HTTP через Caddy проверил весь Users lifecycle, временный пароль,
  обязательную смену, cookies, CSRF, Admin guard; в логах API нет тестовых паролей.
- В браузере проверена страница входа через Caddy; интерактивная смена пароля не выполнялась.
- Миграция с сохранением Admin, повтор, соответствие модели: Passed.

На момент отчёта 2.3.1 оставались: Code Review/приёмка, проверка владельцем входа своей рабочей
учётной записью, интерактивный браузерный парольный цикл, production HTTPS/infrastructure. Предупреждения Vite
о chunk ~884 kB / 285 kB gzip и npm/macOS fsevents не блокируют сборку. ARCHITECTURE содержит
историческую статусную строку Stage 2.1, но архитектура не менялась.
Полные результаты, файлы и ограничения — PROJECT_STATE.md; ручной сценарий/контракты — README.md.
Предлагаемый коммит: `feat: add secure backend user management and required password change`.
Это историческое следующее действие после 2.3.1; актуальный результат 2.3.2 — ниже.

## 16. Stage 2.3.2 — React User Management (исторический отчёт)

Последующий независимый review и окончательная ручная приёмка подтверждены владельцем
в задании 3.1. Commit `ff9cf9c` обнаружен в чистом репозитории перед началом 3.1;
ниже сохранены первоначальные результаты и статус на дату отчёта.

**Статус:** Implemented / Pending Independent Code Review — 21.10.2026.
Независимый Code Review и окончательная приёмка ещё ожидаются. Владелец подтвердил ручную
проверку создания пользователя и отдельно разрешил commit и публикацию в GitHub.

Добавлен `features/users`: типы DTO, API functions, безопасные сообщения ошибок, useUsers/useUser/
useUserOperation, UsersPage, UserActionDialog, UserDetailsDrawer, TemporaryPasswordDialog,
компоненты ролей/статусов/дат, API/UI-тесты. `test/usersServer.ts` подменяет только Axios transport.
Существующий Layout/Sidebar получил Admin-only «Сотрудники», Router — `/users` внутри AdminRoute
под ProtectedRoute. Проверка сессии и required change приоритетны. Источник identity — прежний `/me`;
новых контекстов, state managers, зависимостей, endpoints, миграций и бизнес-модулей нет.

Список: серверные поиск/роль/активность/пагинация, debounce 350 мс, pageSize до 100, отдельные
query keys параметров и ID, отмена старых GET, loading/empty/error/retry. Карточка читает GET по ID.
Создание, профиль логин/имя, отдельные Teacher/Manager, disable/enable/reset. Все Admin-аккаунты
защищены в UI и повторно проверяются при открытии действия; backend остаётся окончательным enforcement.
Опасные операции подтверждаются, повторный submit блокируется, automatic mutation retry отсутствует.

Переиспользованы существующие Axios, identity-bound csrfHeaders перед каждым POST/PUT и очистка
приватных query. Успех инвалидирует Users; 401 очищает кеш/открывает login, обычный 403 сохраняет
сессию, password_change_required перепроверяет `/me`. Ошибки не сохраняют Axios response/config.
Потеря ответа сообщает неопределённость результата и требует обновить данные перед новым действием.

Временный пароль потребляется непосредственно mutationFn, возвращающей void, и хранится только
в transient UI state. Он скрыт, намеренно раскрывается/копируется. Его нет в query **и mutation**
cache, URL, Router state, storage, логах и документах. Закрытие/уход/смена identity/logout удаляют
состояние; abort и проверка identity отсекают поздний ответ. Abort не гарантирует отмену действия
на сервере. Пережившая потерю ответа операция может потребовать осознанного нового reset.

Фактически выполнены:

- npm ci/typecheck/build/audit: Passed, audit 0 vulnerabilities; **82 frontend passed, 0 failed/skipped**.
- Backend restore/build: Passed, 0 ошибок/предупреждений. Хостовый test: 23 unit + 12 integration,
  31 DB case skipped; отдельный Docker harness: **23 unit + 54 PostgreSQL integration passed,
  0 failed / 0 skipped**. Backend исходники не изменены.
- Compose config/build, отдельное tmpfs PostgreSQL/API/Caddy healthy, HTTP smoke включая `/users`.
  OpenAPI и DTO сверены с TypeScript. Рабочий Compose/пользователи/volumes не изменены.
- Настоящий браузер: Admin login/list/create Teacher, masked password/reveal/close/reload, edit,
  Teacher+Manager, disable/enable/reset/logout, обязательная смена временного пароля, новый login,
  отсутствие раздела и 403 у Teacher+Manager, в том числе после reload.
- 1280×800 и 320×760: страница и форма без горизонтального переполнения документа;
  таблица прокручивается внутри области. 0 browser errors; известные тестовые пароли не найдены в API logs.
- git diff --check: Passed. Временные тестовые ресурсы и реквизиты удалены после проверки.

Ограничения: независимый review и приёмка 2.3.2, Production — Not Verified.
Ручная проверка создания пользователя подтверждена владельцем.
Production HTTPS/сертификаты/KnownProxies/firewall/backup остаются отдельными задачами. Vite chunk
~1211 kB / 386 kB gzip и fsevents warning не блокируют сборку; разделение загрузки можно обсудить
отдельно. Историческая строка 2.1 в ARCHITECTURE не менялась. Прежние решения и история сохранены.

Git: ветка main, исходный HEAD f707ee0. По отдельному прямому указанию владельца разрешены
коммит `feat: add admin employee management UI` и публикация в `kartavy4/school-crm`, ветка main.
Это разрешение не означает завершения независимого Code Review.
Следующий шаг владельца: независимый Code Review, остальные ручные проверки README и приёмка.
Stage 3.1 «Кабинеты» следует по ROADMAP, но не разрешён и не начат автоматически.


## 17. Stage 3.1 — Classrooms Management, 22.10.2026 (исторический отчёт)

**Implemented / Pending Independent Code Review.** Не объявлен принятым. В новом задании владелец
подтвердил независимый review без блокирующих замечаний и ручную приёмку Stage 2.3.2.
Перед началом 3.1: ветка `main`, HEAD `ff9cf9c2717fe6022e9f9b4c910d490189b9e7c3`, чистое дерево,
принятый Users UI находился в HEAD; локальная ссылка origin/main совпадала. Прежние документы
отставали от подтверждений; текущие статусы обновлены, исторические отчёты сохранены.
Новых commit/push не было. AGENTS/REQUIREMENTS/ARCHITECTURE и зависимости не изменены.

Реализован только вспомогательный реестр кабинетов. Domain Classroom: Guid, Number string,
nullable Name/Floor/Description, CreatedAt/UpdatedAt UTC DateTime; инварианты в Domain, Application
делегирует валидацию. Пределы 32/200/2000, Trim, пустые необязательные строки → null, этаж — любой
nullable int. Нет BaseEntity, нового DbContext, репозиториев, CQRS, audit framework или связей
с будущими Equipment/Tickets. No-op PUT не меняет UpdatedAt.

Миграция `20261022080154_Classrooms` аддитивно создаёт Classrooms, check непустого Number,
вычисляемую PostgreSQL колонку `NormalizedNumber=upper(btrim(Number))` и уникальный индекс
`IX_Classrooms_NormalizedNumber`. Нормализацию регистра выполняет БД; поиск ILIKE использует ту же
PostgreSQL locale, литеральные %/_/обратный слеш экранируются. Кириллица проверена в DB-тестах.
101А/101а/краевые пробелы конфликтуют; 101 и 0101 различны. Конкурентные POST оставляют одну запись:
201 + 409. Только unique violation конкретного индекса превращается в 409; другое нарушение — безопасный 500.

Application содержит DTO, requests/query/page/result/interface; Infrastructure выполняет async EF
запросы/DTO projection/AsNoTracking/стабильную сортировку Number→Id/пагинацию с CancellationToken.
После сохранения читается persisted DTO, чтобы ответ отражал микросекундную точность дат PostgreSQL.
API содержит ровно GET списка/GET по id/POST/PUT на /api/classrooms. Invalid UUID/поля → 400,
нет записи → 404, номер занят → 409, успешный POST → 201/Location. DELETE отсутствует.

Матрица: anonymous 401; Admin/Manager/Teacher читают; только Admin создаёт/редактирует.
Teacher+Manager не получает Admin; Admin+Teacher сохраняет управление. Переиспользованы Admin policy
и CsrfValidationFilter, без изменений модели auth/roles. Classrooms добавлен в существующий HTTPS/
no-store middleware; mustChangePassword проверяется прежним глобальным ограничением. Trusted proxy
политика не ослаблена. Cookie/session/auth services сохранены.

React `/classrooms` заменяет заглушку, существующие Sidebar/Layout/ProtectedRoute сохранены.
Feature содержит API/hooks, таблицу, Ant Form Modal и Drawer, русский UX, debounce 350 мс,
server pagination, loading/empty/no-results/error/retry. Edit читает GET по id. Query keys list/params
и detail/id, AbortSignal, invalidation всего classrooms после успеха, gcTime=0, нет polling/optimistic
updates/automatic mutation retry. Форма сохраняет ввод при ошибке, перед каждой mutation — свежий
CSRF. Синхронный guard защищает от двойного submit. 401 очищает прежний приватный кеш/ведёт на login,
обычный 403 сохраняет identity; password_change_required перепроверяет /me. Страница привязана к id
текущего пользователя; unmount отменяет mutation и игнорирует поздний ответ.

Проверки: locked restore/build (0 ошибок/предупреждений), **46 unit + 66 реальных PostgreSQL
integration passed, 0 failed/skipped** через node scripts/test-backend.mjs. Хостовый прогон: 46 unit +
12 integration passed, 38 DB cases skipped без подключения. Migration upgrade/repeat/snapshot,
все прежние поля Users/Roles/UserRoles и вход существующего тестового Admin проверены.
Frontend: npm ci/typecheck/build/audit, **114 tests passed, 0 failed/skipped**, 0 vulnerabilities.
Compose config/build и disposable PostgreSQL/API/Caddy healthy, общий smoke и новый
scripts/smoke-classrooms.mjs passed. Последний требует credential file именно browser fixture,
создаёт только вымышленные данные, проверяет весь RBAC/password-change lifecycle через Caddy.
Development OpenAPI содержит ровно четыре Classrooms-операции.

Настоящий браузер: Admin+Teacher login/create 101 и 101А/duplicate 409/edit name+floor/search/detail/
logout; Teacher/Manager/Teacher+Manager читают без кнопок изменения, reload сохраняет сессию;
320×760 и 1280×800 без document overflow, форма проверена на 320 px. Прямые POST/PUT 403
проверены HTTP; known fixture passwords не найдены в API logs. Тестовые контейнеры/сети/реквизиты
удалены, вкладка закрыта, viewport восстановлен; рабочие контейнеры/БД/volumes не изменялись.

Ограничения: независимый review/приёмка 3.1, миграция и обновление основного Development окружения,
рабочая identity владельца и Production — Not Verified. HTTPS/сертификаты/прокси/firewall/backup
остаются задачами развёртывания. Одновременное редактирование без версии записи использует последнее
успешное сохранение; гарантирована конкурентная уникальность номера. Сетевой неопределённый результат
требует обновления списка, abort не отменяет уже принятую сервером операцию. Предупреждения Vite
(~1242 kB / 394 kB gzip) и fsevents не блокируют сборку.

Следующее действие: review и checklist README, затем приёмка. Предлагаемый commit:
`feat: add classroom management`, выполняется владельцем после review. Следующий Stage 3.2 Equipment
не начат и требует отдельного разрешения. Полный список файлов/проверок — PROJECT_STATE.md §10.


## 18. Основной localhost:8080 обновлён — 22.10.2026

После отчёта Stage 3.1 владелец сообщил, что не видит изменений на localhost:8080. Основные
контейнеры продолжали обслуживать Stage 2.3.2. По этому обращению выполнены rebuild, защищённый
backup вне Git, явный `--migrate-database` и повтор, затем обновление только API/Caddy.
PostgreSQL не пересоздавался; все поля/количества строк семи Identity-таблиц совпали с исходными
агрегированными отпечатками. Data Protection keys и database volume сохранены; тестовые кабинеты
или пользователи в основной БД не создавались.

Все сервисы healthy; smoke на `http://localhost:8080` Passed, JS совпадает с текущим frontend/dist,
OpenAPI содержит четыре Classrooms операции. Адрес реестра — `http://localhost:8080/classrooms`;
при открытой прежней странице нужно обновление браузера. Backup и проверка архива описаны
в PROJECT_STATE §11. CLI показал предупреждение об optional GSSAPI library, но обе миграции
завершились кодом 0; парольное подключение и приложение работают.

Это последующее обновление отменяет прежнее ограничение «основной Development Compose не
обновлялся». Независимый review/приёмка 3.1, вход рабочей identity владельца и Production всё ещё
Not Verified. Исходники и зависимости не менялись; commit/push не выполнялись, Stage 3.2 не начат.


## Публикация Stage 3.1 — разрешение владельца

22.10.2026 владелец подтвердил проверку создания пользователя, получил архив
`~/Documents/schoolcrm-stage-3.1-review.zip` и отдельно поручил создать коммит
`feat: add classroom management` и опубликовать его в `kartavy4/school-crm`, ветка `main`.
Это прямое разрешение на commit/push текущего результата. Независимый Code Review и окончательная
приёмка всего Stage 3.1 ещё ожидаются; разрешение публикации их не заменяет. Stage 3.2 не начат.
Предыдущие строки об отсутствии commit/push относятся к моменту исходных отчётов.


## 18. Приёмка Stage 3.1 и Git перед Stage 3.2

В задании 3.2 владелец подтвердил независимый статический review без блокирующих замечаний,
успешную ручную проверку и завершённые Git-операции Stage 3.1. Его статус — **Completed / Accepted**.
Перед реализацией 3.2 проверены чистое дерево, main, HEAD
`bc088af2f3d14d52f72a8702ed1bf9e6b174496b` (`feat: add classroom management`) и та же локальная
ссылка origin/main. Незавершённых изменений предыдущей итерации не было; remote заново не опрашивался.
Предыдущая история и статусы ожидания сохранены как отчёты на момент соответствующих итераций.

## 19. Stage 3.2 — Equipment Management, 22.10.2026

**Implemented / Pending Independent Code Review.** Окончательную приёмку выполняет владелец.
Реализована только 3.2: Equipment, 8 типов, 4 статуса, согласованные поля, Create/Update с атомарной
валидацией, UTC/no-op; Application DTO/query/page/result/service и один allowlist EquipmentRequest
для POST/PUT. Domain enums, API case-sensitive names и строковое EF хранение с DB checks.
Trim/optional blank→null; номера строковые; лимиты согласованы. IP optional IPv4/IPv6 через .NET,
канонический ToString; четыре десятичных октета без ведущих нулей для IPv4, без портов/скобок/zone id.
MAC optional, шесть пар ':'/'-', нормализация uppercase ':'. Сетевых обращений нет.

Один AppDbContext; аддитивная `20261022095243_Equipment` создаёт Equipment, checks Name/Type/Status,
индексы ClassroomId и CreatedAt+Id, nullable FK на Classrooms с RESTRICT. Нет Cascade/нового
Classroom/уникальности IP или номеров. Существование кабинета проверяется в сервисе, конкретный
FK закрывает гонку и даёт ClassroomId/400. DELETE предназначен для ошибочных записей; Retired
сохраняет списанную технику. Входящий FK блокирует DELETE/409; произвольные ошибки → безопасный 500.
Тестовая FK-таблица существует только в тестах, будущие бизнес-модули не добавлены.

API: GET list/detail, POST 201 + Location, PUT 200, DELETE 204. Page 1–1000000, size 1–100, default 1/20;
стабильный CreatedAt→Id, AsNoTracking/DTO/LEFT JOIN/async/CancellationToken, без N+1 и расширенного
поиска. DTO содержит актуальные classroom number/name, persisted timestamps PostgreSQL.
Чтение — сотрудники; изменения — прежняя Admin policy, включая несколько ролей.
POST/PUT/DELETE используют CsrfValidationFilter; Equipment включён в no-store/Production HTTPS.
MustChangePassword, cookies, SecurityStamp/IsActive, proxy trust, Data Protection/lockout сохранены.

React features/equipment: список/пагинация, сгруппированная форма create/edit, Drawer всех полей,
переход в прежний Classroom Drawer, подтверждение удаления с Retired warning. Classrooms lookup
использует прежний API/hooks с search debounce 350 мс и страницами по 20, а не полный справочник.
Ошибки сохраняют draft; plain text Notes; двойной submit блокируется. Query keys list/params и
detail/id; create/update/delete invalidation, удаление detail после DELETE; AbortSignal, без retry
mutations/polling. Auth cache очищается прежним механизмом, поздние ответы проверяют identity.
Небольшая CSS-правка сжимает меню длинного имени в Header на 320 px.

Фактические результаты: locked restore/build (0 warnings/errors), **88 unit + 82 PostgreSQL
integration, 0 failed/skipped**, **163 frontend, 0 failed/skipped**, npm ci/typecheck/build/audit
(0 vulnerabilities), Compose config/build/health. Upgrade с 3.1/repeat/snapshot/сохранность всех
Identity/Classrooms, DB checks/RESTRICT/FK race, входящий FK при DELETE, authorization/CSRF/
required change/disabled/revoked/logout, стабильные страницы проверены реально в PostgreSQL.
HTTP через Caddy: smoke.mjs, smoke-equipment.mjs, регрессия smoke-classrooms.mjs прошли.
Настоящий браузер: Admin+Teacher printer/model/IP/MAC/classroom/detail→Classroom/edit/Repair/
Retired/cancel-delete/delete; Switch без IP/MAC/Classroom; Teacher/Manager/Teacher+Manager
read-only; reload/logout, 320×760 и 1280×800. Первоначальные ошибки и окончательные прогоны
разделены в PROJECT_STATE §12. Прежний migration-count test обновлён с 3 до 4; зависимости не менялись.

Основной Development localhost:8080 также обновлён: backup вне Git
`~/.local/share/schoolcrm/backups/20261022152018-before-equipment-OepfcL/schoolcrm.dump`
(0700/0600, pg_restore --list), явно применена только Equipment migration, повтор идемпотентен;
отпечатки всех семи Identity-таблиц и Classrooms до/после совпали. API/Caddy обновлены,
БД/volumes/Data Protection и рабочие пользователи/кабинеты сохранены. Тестовые записи в основной
БД не создавались. Три сервиса healthy, HTTP smoke/OpenAPI (5 операций)/JS+CSS SHA256 passed.
Полный restore backup, рабочий login владельца и Production не проверялись.

Ограничения: last-write-wins как Classrooms, нет version token; неопределённый ответ требует
проверить результат перед повтором, abort не отменяет уже принятое действие. Chunk/fsevents warnings
сохранены. Independent review/ручная приёмка 3.2 ожидаются. Поиск 3.3, обслуживание 3.4, Tickets/Tasks
не начаты. Следующий план — **Stage 3.3 Equipment Search**, только по отдельному решению владельца.
Git main/HEAD bc088af сохранён; Stage 3.2 uncommitted/untracked, commit/push не выполнялись.
Предложение после review: `feat: add equipment management`. Файлы/полные команды — PROJECT_STATE §12.


## Публикация Stage 3.2 — разрешение владельца

23.10.2026 владелец после подготовки review-архива `~/Documents/schoolcrm-stage-3.2-review.zip`
прямо поручил создать коммит `feat: add equipment management` и опубликовать текущий результат
в `kartavy4/school-crm`, ветка `main`. Проверка создания пользователя ранее подтверждена владельцем.
Разрешение на commit/push относится к Stage 3.2 и не разрешает автоматически Stage 3.3.
Отдельное подтверждение результата независимого Code Review не получено; статус ожидания review
сохранён. Предыдущие строки об отсутствии commit/push описывают состояние до этого поручения.
Перед публикацией проверено совпадение всех 161 файлов проекта с review-архивом. Исходный код
при подготовке публикации не менялся; добавлено только это документальное уточнение и указание
разрешения в NEXT_STEPS.md.


## 20. Stage 3.2 принят; Stage 3.3 реализован — 23.10.2026

В задании 3.3 владелец подтвердил: 3.2 Completed / Accepted, независимый статический Code Review
без блокирующих ошибок, ручная проверка и Git commit выполнены. Исходный чистый main/HEAD —
`40992da5a14e446ac08caf3c59231a01a5d700a3`. Локальный origin/main совпадал. Git CLI ls-remote
не получил credentials; GitHub connector compare подтвердил remote main identical (ahead/behind 0).
Stage 3.2 опубликован. Предыдущие статусы ожидания сохраняются как история.

**Stage 3.3 — Implemented / Pending Independent Code Review.** Расширен прежний GET `/api/equipment`,
нового endpoint/сервиса/слоя нет. Параметры: page/pageSize/search/type/status/classroomId/
withoutClassroom/sortBy/sortDirection. Search Trim ≤200, Name/Manufacturer/Model/IpAddress/SerialNumber/
InventoryNumber через OR ILIKE, регистронезависимость PostgreSQL/Cyrillic, буквальные %/_/\ через
параметризацию и явный ESCAPE. Type/Status/Classroom/withoutClassroom добавляются через AND.
UUID/boolean в query record — сырой string для field ValidationProblem при malformed input,
после Validate преобразуются в Guid?/bool; frontend отправляет UUID/boolean. Конфликт classroomId
+ withoutClassroom=true, invalid enums/sort дают 400. Старый page/pageSize контракт сохранён.

AsNoTracking/IQueryable filters → CountAsync → classroom LEFT JOIN → allowlisted order → Id asc →
Skip/Take → list DTO, async/CancellationToken, нет N+1. Sort: createdAt/name/manufacturer/model/type/
status/classroomNumber/inventoryNumber, asc/desc, default createdAt asc/id asc, NULL всегда last;
Type/Status лексически по English names, номер кабинета строковый. List дополнен IP/serial.
Схема/Domain/CRUD/auth/dependencies/lockfiles не изменены, migration нет. EXPLAIN реального EF SQL
на 25 fixture rows: Seq Scan + PK join + Sort + Limit, 0.328 ms; это не representative load test.
Прежние ClassroomId и CreatedAt+Id индексы сохранены, pg_trgm не добавлен.

React: прежняя /equipment, input debounce 350 ms/Trim, комбинированные Type/Status/Classroom
(20/страница, server lookup, отдельный «Без кабинета»), sort/reset, page reset с сохранением размера,
filtered total и возврат с пустой последней страницы. IP/serial видны, таблица скроллится внутри.
Все условия в equipmentKeys.list; прежние AbortSignal/Query/private cache cleanup/mutation invalidation
переиспользованы. Поздние GET не подменяют результаты; edit Printer→Switch/status/classroom обновляет
активный фильтр. Teacher/Manager read-only, no-store/HTTPS/CSRF/MustChangePassword/IsActive/stamp сохранены.

Финальные проверки: **96 unit + 86 настоящих PostgreSQL integration + 177 frontend passed,
0 failed / 0 skipped**. Locked restore/build (0 warnings/errors), npm ci/typecheck/build/audit
(0 vulnerabilities), Compose config/build прошли. Общий/equipment/classrooms HTTP smoke через Caddy,
search/filters/sort/validation/security/OpenAPI, healthy disposable DB/API/Caddy — Passed.
Browser Admin: IP/model/inventory/manufacturer, combined filters/detail/edit status→исчезновение
из Active/reset/sort/page2; Teacher/Manager/Teacher+Manager search/read-only/reload/logout; 320×760
и 1280×800 без page overflow; 0 console errors. Первые failures и их исправления описаны в PROJECT_STATE
§13, включая EF positional projection, UI test selectors/timers и ожидаемый auth 429 при частом smoke.

Основной localhost:8080 API/Caddy обновлён `up -d --no-deps --wait`, без migrate. DB container не
пересоздан; отпечатки всех Identity/Classrooms/Equipment/migration данных до/после совпали,
volumes и Data Protection сохранены. Health/HTTP smoke passed. Реальные рабочие записи не менялись.
Fixture/credentials удалены после проверки, вкладка закрыта, viewport reset. Скриншоты вне Git.

Review/ручная приёмка 3.3, рабочий login владельца, representative performance, Production TLS/
сертификаты/firewall/сеть/full backup restore — Not Verified. Прежние last-write-wins и unknown
mutation outcome сохраняются; страницы не являются snapshot при одновременном изменении данных.
Vite chunk (~1268 kB/400 kB gzip) и fsevents warning остаются.

Git main/HEAD 40992da не изменён; 18 modified + 4 untracked, staging/commit/push не выполнялись.
Полный перечень файлов и команд — PROJECT_STATE §13; инструкции и checklist — README.
Следующее действие — независимый review и принятие владельцем; затем его commit/push
`feat: add equipment search and filtering`. Следующий план — Stage 3.4 Equipment Maintenance History,
не начат и не разрешён автоматически. Stage 3 целиком не завершён.


## 21. Stage 3.3 принят; Stage 3.4 реализован — 23.10.2026

Stage 3.3 — **Completed / Accepted**. В задании 3.4 владелец подтвердил независимый статический
Code Review без блокирующих ошибок, готовность и Git commit. Исходный чистый main/HEAD —
`0cd44b55f69b2ec3009b1da336f4a5ddae9b3efa` (`feat: add equipment search and filtering`).
Локальный origin/main совпадал; GitHub connector compare HEAD→main подтвердил identical,
ahead/behind0: commit опубликован. Предыдущие статусы ожидания §20 сохранены как история.

Stage 3.4 — **Implemented / Pending Independent Code Review**. Только Equipment Maintenance,
без Tickets/Tasks/новых ролей/зависимостей. Domain Equipment не переписан. EquipmentMaintenanceRecord:
Guid Id/EquipmentId/CreatedByUserId, DateOnly PerformedOn, Description(Trim,1–2000, multiline,
без NUL/недопустимых controls), серверный UTC CreatedAt. Private setters/Create, append-only API.
Request только performedOn/description; id устройства из route, author из текущей Identity-сессии.
Response содержит автора DisplayName через JOIN без N+1, без Identity secrets. Автор — внесший
запись, не исполнитель; имя может обновиться после переименования пользователя.

Один AppDbContext. Аддитивная migration20261023065739_EquipmentMaintenanceHistory добавляет
только таблицу, date/timestamptz/required/varchar/check, FK Equipment и AspNetUsers с RESTRICT,
индексы author и EquipmentId/PerformedOn DESC/CreatedAt DESC/Id DESC. Старые migrations сохранены.
GET/POST /api/equipment/{equipmentId}/maintenance, никаких PUT/PATCH/DELETE истории.
GET для Admin/Teacher/Manager; POST только прежняя Admin policy+CsrfValidationFilter.
Teacher+Manager без Admin получает 403, Admin+Teacher может создавать. Anonymous401,
MustChangePassword403, disabled/revoked/logout cookies отклоняются. No-store/Production HTTPS
и existing auth/KnownProxies/Data Protection сохранены.

Server pagination default1/20,max100, стабильный тройной DESC, AsNoTracking/Count/DTO JOIN/Skip/Take
и CancellationToken. Missing Equipment404, empty history200, invalid400, конкретные FK races409,
остальные database failures безопасный 500. Одна SaveChanges; Equipment Status/UpdatedAt не меняются.
Equipment с историей нельзя физически удалить: PostgreSQL FK запрещает, DELETE возвращает 409
с code equipment_maintenance_exists и сообщением о Retired. Без истории DELETE204 сохранён.
Retired/name/classroom edits/author rename-disable сохраняют записи. Существующие Users API
по-прежнему защищают Admin; запрет не ослаблялся. Параллельные append и create/delete consistency
проверены настоящей PostgreSQL, включая обе границы precheck/save.

React EquipmentDetailsDrawer: секция истории и Admin-only Ant Form Modal(DatePicker/TextArea),
read-only Teacher/Manager; дата DD.MM.YYYY→YYYY-MM-DD без UTC-конверсии, author/time/plain text/
переносы. Loading/empty/error/retry/server pages, отдельные id/page/pageSize query keys,
invalidate только историю устройства, после POST page1. Existing Axios/fresh CSRF/cache cleanup/
abort/current identity checks, sync submit guard/retry:false, ввод сохраняется при ошибках.
Unknown POST outcome предлагает обновить историю перед ручным повтором.

Финальные проверки: **111 unit + 102 настоящих PostgreSQL integration + 202 frontend passed**,
0 failed/skipped. Locked restore/build(0 warnings/errors), migration generation/upgrade/repeat/
snapshot/сохранность всех старых данных/check/types/index/FK/RESTRICT, npm ci/typecheck/build/
audit(0 vulnerabilities), Compose config/build/health — Passed. Первые два полных frontend
parallel прогона имели 7 timeouts каждый; bounded202/202, maxWorkers=2 закреплён без увеличения
таймаутов, обычный npm test202/202. Первые type/selector failures и исправления — PROJECT_STATE §14.
Зависимости/lockfiles не менялись; Vite chunk1384kB и fsevents warning остаются.

Disposable fixture переиспользована: общий/equipment+maintenance/classrooms HTTP smoke прошли.
Настоящий browser/Caddy: Admin+Teacher create printer/empty/required fields/today+past append/
sort/author/plain HTML/reload/DELETE409/Retired; Teacher/Manager читают без add, independent devices,
Manager reload и logout/reload. История/форма 320×760 и 1280×800 без page overflow,0 browser errors.
Временные DB/keys — tmpfs, данные вымышленные, screenshots вне Git. Fixture containers/networks/
credentials удалены; browser tab закрыт и viewport сброшен. Известные вымышленные пароли
и полные browser descriptions отсутствуют в API logs.

Основной localhost:8080 обновлён: backup вне Git
`~/.local/share/schoolcrm/backups/20261023-121815-before-maintenance-_w_p99n5/schoolcrm.dump`,
0700/0600 и pg_restore --list. Явный --migrate-database дважды; fingerprints всех семи Identity-таблиц,
Classrooms и Equipment совпали после каждого запуска. Старая история migrations сохранена;
добавилась только Maintenance. В основной БД история пуста, вымышленные записи не создавались,
рабочие пользователи/данные/пароли не менялись. PostgreSQL container/volumes/Data Protection сохранены.
API/Caddy healthy, main HTTP smoke passed, SHA256 JS/CSS совпадают с dist.

Not Verified: review/ручная приёмка 3.4, рабочая identity владельца, Production TLS/certificates/
firewall/сеть, representative load и полный restore Development backup. Append-only только через
API, corrections API нет; авторское имя текущее, offset не snapshot, потеря ответа POST не даёт
exactly-once, abort не отменяет уже принятое действие; старое Equipment last-write-wins сохранено.

Git main/HEAD `0cd44b5` не изменён; итоговый status 22 modified + 15 untracked, index/commit/push/reset/clean не выполнялись. AGENTS/REQUIREMENTS,
прежние migrations и lockfiles сохранены. Полный список файлов/проверок — PROJECT_STATE §14,
контракты/setup/manual checklist — README. Предлагаемый commit владельцу после review:
`feat: add equipment maintenance history`. Stage 3 целиком ещё не принят. Следующий план —
**Stage 4.1 IT Tickets**, не начат и требует отдельного решения владельца.


## 22. Stage 3.4 принят; Stage 4.1 реализован — 24.10.2026

Stage 3.4 — **Completed / Accepted**. В задании 4.1 владелец подтвердил независимый статический
Code Review и ручную приёмку. Чистый main/HEAD перед работой:
`9a389da0f6c4deec59444b92f9eb1a8c4d01cf37`, `feat: add equipment maintenance history`.
Git CLI не получил HTTPS credentials, GitHub connector compare HEAD→main подтвердил identical,
ahead/behind 0: публикация проверена. Прежние отчёты §21 и далее сохранены как история.

Stage 4.1 — **Implemented / Pending Independent Code Review**, без официальной приёмки.
Domain Ticket содержит согласованные поля,7 категорий/5 статусов/4 приоритета; private setters,
Title Trim 1–200 без controls, Description Trim 1–4000 с CR/LF/TAB, без остальных controls/NUL.
Nullable Classroom/Equipment независимы, нет скрытого перемещения/изменения Equipment.

CreateTicketRequest допускает только title/description/category/classroomId/equipmentId.
Автор исключительно из текущей Identity-сессии; сервер задаёт Guid/UTC CreatedAt, New/Normal,
AssignedToId и прочие nullable timestamps=null. Клиентские server-controlled поля игнорируются.
Ответ 201 содержит persisted DTO и безопасные classroomNumber/equipmentName, без Identity secrets,
без ложного Location. API только POST /api/tickets; GET/PUT/PATCH/DELETE отсутствуют.

Номер — `IT-000001`: PostgreSQL bigint sequence TicketNumbers + InvariantCulture D6, после 999999
растёт до IT-1000000, без truncation. Unique index Number, неизменяемость через поддерживаемый API;
пропуски после rollback допустимы. Аддитивная migration20261024153519_Tickets создаёт только таблицу,
sequence/checks/PK/unique+ 4 FK индекса; author/assignee/Classroom/Equipment RESTRICT, даты timestamptz,
строковые enums, старые таблицы/migrations сохранены. Один AppDbContext, простые сервисы/DTO/endpoints.

Матрица: Teacher/Teacher+Manager/Admin+Teacher 201, Manager/Admin без Teacher403, anonymous 401.
Прежняя Teacher policy/CsrfValidationFilter/cookies/IsActive/stamp/MustChangePassword/logout/HTTPS/
no-store/KnownProxies сохранены. Несуществующие ссылки 400, FK-гонки 409, другие database errors safe 500.
EquipmentService не менялся: общий FK fallback обеспечивает DELETE → 409; прежняя Maintenance-защита работает.

React /tickets: Ant Form,7 категорий, существующий ClassroomPicker и EquipmentPicker на прежнем API,
search 350мс/page 20/abort/clear/ID payload, никакого редактирования справочников. Confirmation из 201,
номер/название/категория/описание/New/Normal/дата/ссылки, plain text, «Создать ещё заявку».
Transient state очищается при logout/identity/unmount/reload, ответ не хранится в storage/list cache/
mutation result. Existing Axios/fresh CSRF/retry:false/sync submit guard/session check сохранены.
Errors сохраняют draft,401→login/cache cleanup, ordinary403 не logout, special403→/me.
Unknown outcome предупреждает уточнить результат у IT-администратора до ручного повтора.

Финальные проверки: **142 unit + 126 настоящих PostgreSQL integration + 232 frontend passed,
0 failed/skipped**. Locked restore/build 0 warnings/errors, migration generation/upgrade3.4/repeat/
model/снимки 10 прежних таблиц/DB checks/FK/unique passed.8 параллельных Teachers →8 разных номеров,
включая 999999→1000000; обе границы precheck/save/delete и rollback без partial Ticket проверены.
npm ci/typecheck/build/audit 0, Compose config/build и healthy disposable DB/API/Caddy passed.
Общий/Equipment+Maintenance/Classrooms/новый Tickets HTTP smoke passed; Tickets дополнительно проверил
12 concurrent POST (по 6 Teacher и Teacher+Manager). Первые исправленные build/test failures описаны
в PROJECT_STATE §15; прежние chunk 1394 kB и fsevents warnings остаются, dependencies/lockfiles сохранены.

Настоящий browser через Caddy: Admin+Teacher форма/валидация/категории/create со связями IT-000015,
pure Teacher create без связей IT-000016, Manager/Admin-only без формы, reload/logout/новая identity.
PostgreSQL подтвердил 16 Ticket/16 уникальных номеров/New/Normal/null AssignedTo, оба browser records.
Network outage disposable API: draft сохранён, предупреждение/нет auto POST/число строк 15 неизменно;
после restart tmpfs keys прежняя cookie401, затем новый login и успешное создание 16-й заявки.
320×760/1280×800: установившийся scrollWidth=clientWidth, screenshot вне Git, error log пуст.
Известные пароли/полные descriptions в API logs не найдены. Временная fixture и реквизиты удалены,
вкладка закрыта, viewport reset. Только вымышленные данные.

Основной Compose был остановлен и остался остановлен; рабочие БД/volumes/keys/пользователи не менялись,
новая migration к ним не применялась. Образы собраны; безопасное обновление после review — README.
Not Verified: независимый review/приёмка 4.1, основная migration/login владельца, Production TLS/
сертификаты/firewall/школьная сеть, representative load/full restore основного backup.
Exactly-once нет, sequence допускает gaps, abort не гарантирует отмену серверного сохранения.

Git main/HEAD 9a389da сохранён, изменения Stage 4.1 не staged/committed/pushed. AGENTS/REQUIREMENTS/
старые migrations/lockfiles не менялись. Полный список — PROJECT_STATE §15. Предложение после review:
`feat: implement ticket creation`. Следующий план — **Stage 4.2 «Просмотр и обработка»**, не начат
автоматически. Comments/history/attachments относятся к 4.3/4.4, Tasks/Dashboard не реализованы.


## 23. Основной Development localhost:8080 обновлён — 24.10.2026

По обращению владельца обновлены прежние Docker images до опубликованного Stage 4.1
(commit f65ec7a). GitHub-публикация сама по себе не меняла запущенный Compose.
Source/config без изменений, `docker compose config --quiet`/build passed. Подтверждены пять
старых migrations; API остановлен кратковременно, PostgreSQL не останавливался/не пересоздавался.

Backup: `~/.local/share/schoolcrm/backups/20261024-231730-before-tickets-ad6f2efa/schoolcrm.dump`,
26 104 байта, каталог0700/файлы0600, pg_restore --list и наличие десяти таблиц проверены.
Два явных --migrate-database: добавлена только20261024153519_Tickets, повтор без новых migrations.
Count+отсортированные JSONB fingerprints семи Identity-таблиц/Classrooms/Equipment/Maintenance
после каждого запуска совпали. Tickets до запуска API пуста; вымышленных записей в рабочей БД нет.

API/Caddy обновлены `up -d --no-deps --wait`; три сервиса healthy. PostgreSQL container ID,
DB/key volumes и key ring fingerprint сохранены. Рабочие пользователи/пароли/роли не менялись.
Основной smoke прошёл, OpenAPI содержит POST /api/tickets с allowlist пяти полей; отдаваемые
JS/CSS побайтно совпали с frontend/dist. Подробнее — PROJECT_STATE §16.

Открыть http://localhost:8080/tickets, обновить вкладку. Создаёт Teacher (и комбинации с Teacher),
Admin/Manager без Teacher видят информационное состояние до Stage4.2. Роли владельца не расширялись.
Историческое Not Verified основной migration в §22 устранено; рабочий login владельца, full restore
backup, Production TLS/сертификаты/firewall/сеть/нагрузка остаются Not Verified. Исходники не менялись,
полный business test suite повторно не запускался. Документальные изменения не committed/pushed.
Stage4.2 не начат, официальная независимая приёмка автоматически не объявлена.


## 24. Stage 4.1 принят; Stage 4.2 реализован — 26.10.2026

Приёмка 4.1 после независимого Code Review подтверждена владельцем в задании 4.2. Старые Pending
в §22–23 — исторические. Исходный main/HEAD/local origin/main f65ec7a; GitHub compare подтвердил
identical/ahead0/behind0. До задачи четыре документа уже содержали незакоммиченный отчёт об обновлении
Development24.10; он сохранён. Commit/push/ветка/index и рабочие данные не менялись.

4.2 — **Implemented / Pending Independent Code Review**. Teacher (также Teacher+Manager) читает
только свои Tickets, чужая карточка404; Admin читает все и обрабатывает; Manager-only403.
Admin+Teacher сохраняет создание. GET list/detail и Admin-only paginated assignees; отдельные PUT
status/priority/assignee требуют expected uint32 version и fresh identity-bound CSRF. List filters
status/category/classroomId, Number/Title ILIKE с literal %/_/\, Count/page в SQL, CreatedAt DESC→Id DESC.
DTO Person только id/displayName; list без description, detail с полным текстом/связями/UTC датами.

Domain ChangeStatus/ChangePriority/Assign, private initial fields. Повтор — no-op без timestamp/version
update. Resolved задаёт ResolvedAt, Closed сохраняет ResolvedAt и задаёт ClosedAt, активные статусы
очищают обе даты, Closed→Resolved задаёт новое выполнение и очищает закрытие. Активный Admin —
единственный допустимый новый исполнитель; user FOR UPDATE + membership/role FOR SHARE защищают
сохранение от disable/role-removal race. Прежнее назначение после disable остаётся видимым.

EF shadow uint rowversion использует xmin; UPDATE с concurrency predicate, stale409 без retry,
no-op проверяет version под FOR SHARE без UPDATE. Аддитивная migration20261026071737_TicketProcessing
добавляет только два индекса; xmin DDL Npgsql опускает. Старый author index/Tickets/sequence/FK/данные
сохранены; upgrade4.1/repeat/model и fingerprints проверены на disposable PostgreSQL.

React /tickets list+прежняя Teacher form; /tickets/:id reloadable detail и три Admin actions.
Debounce350ms/server filters/pages, plain text/локальные даты, fresh CSRF/AbortSignal/submit guard,
query keys с identity+roles scope, invalidation после success, private cache cleanup на logout401.
409/unknown outcome сохраняют ввод, запрещают повтор до явного refresh; optimistic updates нет.
Обычный403 не logout, password_change_required использует существующую форму. Новых dependencies нет.

Финальные проверки:161 unit /152 настоящих PostgreSQL integration /261 frontend passed,0 failed/skipped;
locked restore/build, npm ci/typecheck/build/audit0, Compose config/build/fixture health,
общий/Tickets и regression Equipment+Maintenance/Classrooms/Users HTTP smoke passed.
Реальный browser: Teacher create/read, чужой404, Admin assign/status/priority, Teacher updated values,
Manager restricted, reload/logout/identity, stale409 в двух вкладках, network unknown outcome,
320×760/1280×800 без page overflow. Первые failures/исправления — PROJECT_STATE §17.

**TicketHistoryEntry/инициатор изменений отложены до 4.3; это ещё не полное требование истории.**
Комментарии4.3/вложения 4.4/Tasks/Dashboard не начаты. Основной 8080 по-прежнему4.1: его БД/volumes/
keys/учётные записи не менялись, migration к нему не применена. Реальный Production/TLS/firewall/сеть,
нагрузка/full restore/рабочий login владельца не проверялись. Independent review/приёмка 4.2 ожидаются.
Сведения API/миграции/временных ограничений/checklist/файлов — README и PROJECT_STATE §17.
Следующее действие: независимый review ZIP, затем ручная приёмка; commit/push только по новому
разрешению владельца (`feat: add secure ticket viewing and processing`). Stage 4.3 не начинать.


## 25. Основной localhost:8080 обновлён до Stage 4.2 — 26.10.2026

По прямому поручению владельца выполнено отдельное deployment. Основной адрес:
http://localhost:8080/tickets; прежнюю вкладку обновить ⌘⇧R. Исходный код не менялся.
Подтверждены шесть прежних migrations; API кратковременно остановлен, PostgreSQL не пересоздавался.
Создан защищённый backup вне Git (32 489 байт,0700/0600,pg_restore --list); путь и подробности —
PROJECT_STATE §18. Два явных migrate добавили только TicketProcessing; семь migrations, два новых
индекса, неизменные fingerprints11 таблиц/TicketNumbers. DB container/volumes/key ring сохранены.
Новые API/Caddy healthy, полный основной HTTP smoke/OpenAPI/DTO/index+JS+CSS проверки прошли.
Общая повторная сборка frontend получила сетевой отказ Docker Hub; использован уже проверенный
локальный Stage4.2 image с побайтным совпадением всех файлов frontend/dist. API rebuild прошёл.
Рабочие пользователи/пароли/роли/записи не менялись; login владельца не использовался.
Историческое «основной8080 остаётся4.1» в §24 больше не актуально. Независимый review/приёмка4.2,
Production/TLS/firewall/сеть/нагрузка/full restore backup остаются Not Verified. Commit/push нет,
Stage4.3 не начат. Review ZIP обновлён только документацией deployment, без operational data.


## 26. Публикация Stage 4.2 — разрешение владельца, 26.10.2026

Владелец прямо поручил опубликовать текущий результат в https://github.com/kartavy4/school-crm.
Разрешены commit `feat: add secure ticket viewing and processing` и fast-forward публикация main.
Начальное состояние f65ec7a; исходники совпали с проверенным ZIP, operational data исключены.
Git CLI не авторизован; используется подключённый GitHub. Локальный и удалённый результат должны
быть сверены по commit/tree, рабочее дерево оставлено чистым. Это разрешение не заменяет независимый
review/приёмку4.2; Stage4.3 не начат. Детали предшествующих тестов и deployment — PROJECT_STATE §17–19.


## 27. Stage 4.2 принят; Stage 4.3 реализован — 26.10.2026

Владелец подтвердил независимый статический review4.2 без блокирующих замечаний, приёмку и commit.
Чистый main/HEAD/local origin/main `ac603cbb8b1e20ff15bbffbe44e828c158062091`; GitHub compare→main
identical/ahead0/behind0. Старые Pending4.2 и запреты на автоматический старт4.3 выше — история.

Stage4.3 — **Implemented / Pending Independent Code Review**. Один AppDbContext дополнен
TicketComment и TicketHistoryEntry; аддитивная20261026120215_TicketCommentsAndHistory создаёт только
две таблицы/шесть индексов/шесть RESTRICT FK/typed event checks. Старые migrations/Tickets/sequence/
Identity/Data Protection сохранены. Upgrade4.2/repeat/model false проверены на disposable PostgreSQL.

GET/POST /api/tickets/{id}/comments, GET /api/tickets/{id}/history. Teacher только свои; Admin все;
Teacher+Manager только свои; Admin-комбинации все; Manager-only403, anonymous401, foreign404.
POST CSRF/серверные author/time/allowlist Text, Trim1–4000/plain HTML/multiline/append-only.
Closed разрешает comment без Ticket UpdatedAt/xmin изменения. История ограничена Created,
StatusChanged,PriorityChanged,AssigneeChanged,Closed, typed nullable old/new enums/assignee IDs.
Actor только из Identity. Ticket+event одна SaveChanges/транзакция, no-op/stale409 без событий;
прежние xmin и active-Admin candidate locks сохранены. Намеренная DB failure истории откатывает
также Ticket update/create. Имена через JOIN текущие, включая отключённых, UUID стабильные.
Никакого backfill старых событий; изменение Equipment/Classroom через Tickets API отсутствует.

React внутри карточки: две секции/русские labels/plain text/local dates/server pages/loading/
empty/error/retry. Query keys id/page/size/identity scope, existing CSRF/abort/private cache guards.
Comment success очищает форму/открывает page1/invalidates только comments заявки; processing
root invalidation Tickets обновляет history. Double submit/no automatic retries. Unknown outcome
сохраняет ввод и блокирует повтор до успешного explicit refresh.401 очищает cache, обычный403
не logout, password-change flow прежний. Logout/identity/late response проверены.

Финальные проверки: **175 unit /168 настоящих PostgreSQL integration /283 frontend passed**,
0 failed/skipped. Locked restore/build(0 warnings)/model/npm ci/typecheck/build/audit0/Compose config/
build/healthy disposable fixture passed. Общий/Tickets/Equipment+Maintenance/Classrooms HTTP passed;
Users HTTP create/password-change/login/logout и полный PostgreSQL Users regression сохранены.
Реальный browser: Teacher create→Admin status/comment→Teacher read/reply→Admin read/Closed;
foreign Teacher+Manager404/reload/no private DOM; Manager-only restricted;320×760/1280×800 без
overflow/HTML nodes. Pause только disposable API дал unknown banner/draft/disabled submit;
unpause+refresh восстановили форму без повторногоPOST. Known fixture passwords отсутствуют в API logs.
Первые исправленные failures и финальные результаты подробно перечислены в PROJECT_STATE §20:
migration count/sequence snapshot, UI selector, resource/timer delays в прежних tests; финальный
npm test под временным caffeinate-i прошёл за63.07s без изменения test timeouts/maxWorkers.

Основной localhost:8080 остаётся4.2, основная БД/volumes/users/passwords/roles/Tickets/keys не менялись.
4.3 migration к нему НЕ применялась. Временная fixture/credentials удалены после проверки,
browser tab закрыт/viewport reset выполнен. Старые Vite chunk/fsevents warnings остаются.
Не проверены Production TLS/firewall/сеть/нагрузка/full restore/login владельца/приёмка4.3.
Current names не snapshots; offset не snapshot; exactly-once нет. Stage4.4 Attachments не начат.

main/HEAD ac603cb сохранены, commit/push/index/reset/clean не выполнялись. Перечень40 файлов,
контракты/матрица/атомарность/checklist — PROJECT_STATE §20 и README4.3. Следующий шаг владельца —
ZIP на независимый review и ручная приёмка. Commit/push/обновление основной БД отдельными поручениями.
Предлагаемый commit после приёмки: `feat: add ticket comments and change history`.


## 28. Основной localhost:8080 обновлён до Stage 4.3 — 27.10.2026

По прямому поручению владельца выполнено deployment основной4.3. Основной адрес:
http://localhost:8080/tickets; прежнюю вкладку обновить ⌘⇧R. В карточках comments/history доступны
по прежним правам. Старые события не восстанавливаются; новые действия фиксируются с обновления.

Compose config/build прошли. После остановки только API создан защищённый backup вне Git
(33569 байт,0700/0600,pg_restore --list/11 прежних таблиц). Путь/подробности — PROJECT_STATE §21.
Два явных migrate добавили только TicketCommentsAndHistory, всего8 migrations. После каждого запуска
прежние11 таблиц/TicketNumbers/xmin неизменны; новые2 таблицы пусты/6 secondary indexes/6 RESTRICT FK.
Обновлены только API/Caddy,3 сервиса healthy; DB container/mounts/volumes/ключи Data Protection
сохранены. Общий основной HTTP smoke и новые comments/history OpenAPI/DTO/anonymous401/no-store
прошли; index/JS/CSS побайтно совпали с frontend/dist. Рабочая identity/бизнес-записи не использовались.

Source/dependencies не менялись, предыдущие175 unit/168 PostgreSQL integration/283 frontend не
перезапускались без изменений. Изменены только документальные сведения deployment; main/HEAD
ac603cb и прежние40 файлов/staged0 сохранены, commit/push нет. Первый общий count индексов включал
2 PK: операционная проверка уточнена, схема не исправлялась, финальная проверка успешна.
Прежнее «основная БД остаётся4.2» в §27 теперь историческое. Review/приёмка4.3 остаются ожидаемыми;
Production/full restore/рабочий login владельца отдельно не проверены. Stage4.4 не начат.


## 29. Разрешение публикации Stage 4.3 — 27.10.2026

Владелец прямо поручил опубликовать текущий Stage4.3 с исправлением Medium в kartavy4/school-crm,
ветка main. Разрешены commit `feat: add ticket comments and change history` и fast-forward push.
Начальный HEAD ac603cb, remote main identical. Все229 файлов совпали с новым review ZIP;
после сверки добавлено только документальное разрешение. Исправление unknown POST/page2→page1
и285 frontend passed описаны в PROJECT_STATE §22; основные175 unit/168 PostgreSQL integration
сохранены. Публикация не означает приёмку/повторный review, Stage4.4 не начат. Основной8080 пока
сборка до Medium fix; публикация исходников сама по себе не обновляет работающие контейнеры.
Операционные данные/секреты/backup/keys/ZIP в Git не включаются. Подробнее — PROJECT_STATE §23.


## 30. Stage 4.3 принят; Stage 4.4 — Secure Ticket Attachments, 27.10.2026

Владелец в задании4.4 подтвердил независимый review4.3, исправление Medium и повторную проверку.
Stage4.3 — Completed / Accepted. Чистый main/HEAD/local origin/main на старте:
`abfa6669b004eed44d375684f5e2432e8a40c2e3`; GitHub compare HEAD→main identical,ahead0/behind0.
Git CLI не авторизован; подключённый GitHub подтвердил актуальный remote. Старые Pending4.3 выше — история.

Stage4.4 — **Implemented / Pending Independent Code Review**. Только вложения IT-заявок.
TicketAttachment: server Guid, TicketId/UploadedById, OriginalFileName≤180, verified ContentType,
actual SizeBytes1–10MiB, Content bytea, UTC CreatedAt. Одна новая таблица и существующая PostgreSQL.
Миграция20261027052222_TicketAttachments: два RESTRICT FK, два secondary indexes, required/length/
size/octet_length/filename/type/nonempty UUID/finite date checks. Unicode controls/format controls/
leading Unicode whitespace и path/double extension constraints проверены непосредственно SQL.
Старые migrations/Tickets/sequence/xmin/comments/history/Identity/Equipment/Classrooms сохранены.
Upgrade4.3/repeat/model false/fingerprints13 прежних таблиц проверены на disposable PostgreSQL.

GET/POST /api/tickets/{id}/attachments и GET /api/tickets/{id}/attachments/{attachmentId}/download.
TicketReader+ownership родителя: Teacher/Teacher+Manager только свои; Admin-комбинации все;
foreign404/Manager-only403/anonymous401. Cookie/stamp/active/required-change/HTTPS/CSRF/no-store
сохранены. Список DTO только metadata с JOIN текущего имени uploader, включая отключённых.
POST: один multipart file, header CSRF до чтения, bounded MultipartReader без temp files,
ASP.NET/Caddy10551296-byte request limit, actual bounded10MiB+1 read. Допустимы JPEG/PNG с совпадающими
extension/MIME/magic и структурой контейнера. Нет pixel decode/re-encoding/malware scanning.
Файл всегда недоверенный. Нет static URLs/public uploads/inline rendering/Base64 JSON.

Метаданные+байты сохраняются одной транзакцией. После чтения Ticket FOR NO KEY UPDATE сериализует
count+insert≤5. Восьми concurrent POST при4 файлах соответствуют1 успех/7 конфликтов. Нет UPDATE
Ticket/xmin/UpdatedAt/history. DB failure/cancellation откатывают сохранение; конкретные FK race/
deadlock/serialization→409. Download проверяет parent+child, octet-stream/attachment/encoded filename*/
nosniff/no-store. Байты побайтно совпадают, даже после disable uploader доступ определяется Ticket.

React: новая секция в TicketDetails; metadata query ticketId+identity/roles scope, signal/cleanup,
transient File/Blob без binary cache/storage. Fresh CSRF, sync guard, нет POST retries, late responses
отсекаются. Unknown upload/5xx/409 требуют успешного явного attachments refresh; failed refresh и
несвязанный comments refresh блокировку не снимают. Blob download revokeObjectURL после клика.
JSON Ticket201 → sequential uploads; после ошибки очередь останавливается, показаны сохранённый
номер/результаты каждого файла/ссылка в карточку. Stage4.3 comments/history не переписывались.

Итоговые проверки: **210 unit /198 PostgreSQL integration /319 frontend passed,0 failed/skipped**.
Restore locked/build0warnings/EF model false/npm ci/typecheck/production build/audit0/Compose config/
build/Caddy validate/health/HTTP passed. Новые scripts/ticket-images.mjs и smoke-ticket-attachments.mjs
генерируют безопасные изображения и проверяют реальные multipart/CSRF/10MiB/413/chunked-without-length/
обрыв соединения/RBAC/concurrency/download headers/bytes/неизменный xmin/comments/history через Caddy.
Прежние Equipment/Maintenance/Classrooms/Tickets/Users regressions прошли. Реальный browser: Teacher
создал заявку с2 фотографиями, оба201/скачивания с byte compare; Admin скачал оба/status/comment;
Teacher увидел ответ/history; foreign Teacher+Manager404/reload/no filenames, Manager-only restricted,
logout clean.320×760/1280×800 без page overflow. Исходные failures и полный список файлов — PROJECT_STATE §24.

Основная Development БД и localhost:8080 остались4.3; никаких миграций/рабочих аккаунтов/паролей/
заявок/volumes/keys не меняли. Собраны новые образы4.4, но основной up не выполнялся. Для будущего
основного deployment отдельно нужны разрешение, backup/data snapshots, явная миграция и smoke.
Не запускать up с новым API против основной схемы4.3. Disposable окружение использовало только tmpfs
и отдельные names/networks/fictional accounts; после проверок оно удалено своим fixture cleanup.
Commit/push/reset/clean/checkout/index не выполнялись; main/HEAD abfa666 сохранены.

Ограничения: container validation не является полным decode или malware scan; нет idempotency/
exactly-once (перед ручным повтором проверить обновлённый список), public links/удаления/замены/
preview/thumbnails/OCR/новых modules/services. Backup включает bytea, до50MiB на заявку+overhead;
перед реальными данными отдельно проверить full restore и целостность вложений. Production TLS/
certificates/firewall/network/load/full restore рабочего backup/рабочий login владельца и review/
ручная приёмка4.4 — Not Verified. Vite chunk/fsevents warnings прежние, зависимости не добавлялись.

Следующий шаг: независимый review ZIP и ручная приёмка по README. Stage4 целиком не принят;
Stage5.1 — следующий план ROADMAP, не начат/не разрешён. Commit/push/основная миграция отдельными
поручениями. Предлагаемый commit: `feat: add secure ticket attachments`.


## 31. Основной8080 обновлён до4.4, commit и публикация разрешены — 28.10.2026

Владелец прямо поручил применить миграции к основной БД, обновить8080 и опубликовать текущий Stage4.4
в kartavy4/school-crm. Разрешены commit `feat: add secure ticket attachments` и fast-forward main.
Это не подтверждение независимого review/приёмки4.4. Stage5 не разрешён.

Старт: main/HEAD/local origin/main abfa666; GitHub main identical,ahead0/behind0; все248 файлов
совпали с review ZIP. Docker Desktop запущен штатным CLI; Compose config/build прошли.
Основной API кратковременно остановлен, сделан защищённый pg_dump -Fc вне Git (43295байт,
0700/0600,pg_restore --list/13 прежних TABLE DATA entries). Путь и детали — PROJECT_STATE §25.
Два явных migrate добавили только20261027052222_TicketAttachments, всего9 migrations.
После каждого запуска13 прежних таблиц/sequence/xmin неизменны. TicketAttachments пустая,
bytea/2 RESTRICT FK/2 secondary indexes/6 checks проверены. Обновлены только API/web,3 healthy;
DB container/mounts и API key-ring mount/hash сохранены. Общий основной HTTP smoke,
attachments OpenAPI/file schema/anonymous401/no-store и точное совпадение frontend assets прошли.
Рабочие пользователи/пароли/роли/Tickets/comments/history не менялись, login владельца не использован.

Бизнес-код/миграции/зависимости остались как в проверенном ZIP:210 unit/198 PostgreSQL integration/
319 frontend Passed относятся к прежней полной проверке этой реализации; повторный suite без
изменений кода не запускался. Разрешена публикация source/docs, без operational data/secrets/backup/
keys/logs/ZIP. Старое «основной8080 остаётся4.3» выше теперь историческое. Открыть8080/tickets,⌘⇧R.
Независимый review/ручная приёмка4.4,Production security/full restore остаются ожидаемыми.


## 32. Stage 5.1 — базовые поручения, 28.10.2026

**Implemented / Pending Independent Code Review.** Последнее поручение владельца подтверждает
статический review4.4 без блокирующих замечаний и явно разрешает5.1. GitHub main/local main/origin/main
на старте =1ae643c; основная схема4.4 (9 migrations) проверена read-only. В5.1 она не обновлялась.
Результаты прежних разделов — история; актуальный полный отчёт:
[docs/reports/STAGE_5_1_REPORT.md](../reports/STAGE_5_1_REPORT.md), PROJECT_STATE §26 и README.

WorkTask/private setters/Create, отдельные TaskPriority/TaskStatus; New/серверные автор/Guid/UTC,
Title Trim1–200 без controls, optional Description Trim≤4000/CRLF TAB/blank→null, required DateOnly
без запрета прошлых дней. Активный Admin блокируется user FOR UPDATE + membership/role FOR SHARE
в одной транзакции с insert. Узкий общий helper из существующего Ticket assignment. Equipment optional,
только FK/lookup, состояние оборудования не меняется.20261028160510_WorkTasks добавляет одну таблицу
и3 индекса,3 RESTRICT FK; прежние14 таблиц/sequence/xmin/bytea сохранены на disposable upgrade/repeat.

/api/work-tasks: Manager POST; Manager created scope/свои, Admin assigned scope/личные; safe default,
Manager+Admin оба; detail объединяет основания до SQL, чужая404, Teacher-only403, anonymous401.
Manager GET assignees/equipment: только узкие DTO/search/pages. Нет новых прав на Tickets/Users/
Equipment mutations, не ослаблены auth/cookie/CSRF/no-store/HTTPS/required-change/stamp/IsActive.
GET abort/identity-scoped keys/logout cleanup, fresh CSRF/no POST retry/sync guard/unknown warning,
только соответствующие task lists invalidation. /tasks и /tasks/:id, русский Ant Design, календарная
строка format(YYYY-MM-DD), Admin read-only. Никаких APIs смены статуса/редактирования/удаления.

Backend финально239 unit/219 PostgreSQL integration, frontend353 passed,0 failed/skipped.
Builds/audit0/EF model/Compose/HTTP/browser прошли; подробности и ограничения — в отчёте. Основной localhost:8080 продолжает Stage4.4; новое можно развернуть туда
только отдельным поручением с backup и migration. Commit/push не выполнялись.5.2/5.3 не начинались.


## 33. Основной8080 обновлён до Stage5.1 —30.10.2026

Владелец отдельно поручил применить миграцию БД для работы на8080. Основной Development теперь5.1:
ровно10 migrations, новая20261028160510_WorkTasks. Исходники273/273 побайтно совпали с review ZIP
28.10.2026; код/зависимости/миграции этой операцией не менялись. Commit/push не разрешались и не
выполнялись, HEAD/main1ae643c. Review/приёмка5.1 ожидаются,5.2 не начат.

Compose config/build Passed. После краткой остановки API сделан защищённый pg_dump -Fc вне Git
(338806 байт,0700/0600; archive index14 прежних TABLE DATA entries проверен), затем migrate и repeat.
Данные14 прежних таблиц,включая Identity/Attachments bytea,TicketNumbers и Ticket xmin совпали до/после.
Обновлены только API/web;3 healthy. DB container/mounts,API key mount и fingerprint key ring сохранены.
Users/passwords/roles/рабочие Tickets/attachments не менялись; WorkTasks пуста. Общий HTTP smoke,
WorkTasks401/no-store/OpenAPI/six-field create schema и точное совпадение index/JS/CSS прошли.
Рабочий login владельца не выполнялся;239 unit/219 PostgreSQL integration/353 frontend — исторические
успешные tests этой же реализации28.10.2026, повторный full suite без изменения кода не запускался.
Путь backup/диагностика/полные факты — PROJECT_STATE §27. Полное восстановление backup не проверялось.

Открыть http://localhost:8080/tasks, обновить ⌘⇧R. Предыдущие записи «основная схема4.4/не обновлялась»
относятся к первоначальному заданию5.1. Следующие migrations/deployment требуют нового разрешения;
review/приёмка/Production security/full restore остаются отдельными действиями.


## 34. Публикация5.1 разрешена —30.10.2026

Владелец прямо поручил отправить текущий результат в kartavy4/school-crm. Разрешены commit
`feat: implement basic manager tasks` и fast-forward main; review/ручная приёмка5.1 ещё ожидаются,
5.2 не разрешён. Старт1ae643c и GitHub main совпали. Источник прежнего проверенного ZIP сохранён;
добавлена только документация основного deployment30.10.2026. Публикация через GitHub connector
без экспорта credentials; git tree сверяется с локальным index, remote ref обновляется с expected head.
Backup/.env/keys/credentials/runtime data не публикуются. Подробности — PROJECT_STATE §28.

## 35. Передача на независимый review Stage 5.2 — 02.11.2026

Владелец подтвердил независимый статический review 5.1 без блокирующих замечаний и разрешил
5.2. Исходная точка опубликована: `57c9e3f`. Stage 5.2 реализован в рабочем дереве main.
[Отчёт и полный список файлов](../reports/STAGE_5_2_REPORT.md) включают контракт PUT, переходы,
роли, xmin/no-op, школьную дату, сортировку, сценарии проверки и ограничения.

Для review: сопоставить проверку AssignedToId с Identity на PUT, проверить, что при гонке
побеждает только один update, а неудачный refresh после 409 не разблокирует повторный PUT.
Отдельно сверить UTC-время завершения с календарной датой срока и проверить границу суток.
Пройдены 292 unit, 231 PostgreSQL integration и 383 frontend теста. Новых миграций нет.
Основной localhost:8080 не обновлялся; commit/push не выполнялись. Приёмка владельцем
и независимый review 5.2 ожидаются; Stage 5.3 не начат.

## 36. Обновление основного Development и разрешение публикации 5.2 — 02.11.2026

После передачи review-архива владелец поручил обновить localhost:8080 и опубликовать результат в
`kartavy4/school-crm`. PostgreSQL уже содержал все 10 миграций. После резервного копирования
явная команда миграции подтвердила отсутствие изменений; обновлены API и веб-интерфейс.
Сохранность данных, ключи, доступность 5.2 и HTTP-проверки — PROJECT_STATE §30.
Для ревью по-прежнему актуален отчёт docs/reports/STAGE_5_2_REPORT.md; запись §35 описывает состояние до развёртывания.
