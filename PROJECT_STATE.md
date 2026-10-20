# SchoolCRM — Project State

**Версия документа:** 1.1  
**Статус проекта:** In Progress  
**Текущий этап:** Stage 1 — Foundation: технически реализован и проверен, ожидает приёмки владельцем  
**Stage 0 — Project Preparation:** Completed — 20.10.2026  
**Следующий этап:** Stage 2 — Authentication (Not Authorized)  
**Последнее документированное состояние:** 20.10.2026

## 1. Границы проекта

SchoolCRM предназначен для IT-заявок сотрудников, учёта оборудования и поручений руководителя.
Identity, кабинеты, Dashboard и аудит — вспомогательные компоненты этих направлений.
Система не управляет учениками, оценками, посещаемостью или расписаниями.

Stage 0 завершён после полного чтения всех семи документов и проверки их согласованности.
Исправлены устаревшие чек-листы PROJECT_STATE/NEXT_STEPS и запись текущего этапа ARCHITECTURE.
Владелец разрешил Foundation 20.10.2026. AGENTS.md и REQUIREMENTS.md не изменены — SHA-256 проверен.

Все семь документов созданы и проверены:

- [x] AGENTS.md.
- [x] REQUIREMENTS.md.
- [x] ARCHITECTURE.md.
- [x] ROADMAP.md.
- [x] PROJECT_STATE.md.
- [x] NEXT_STEPS.md.
- [x] README.md.

## 2. Реализованный backend

- [x] backend/SchoolCRM.slnx, .NET 10, Nullable Reference Types.
- [x] SchoolCRM.Domain — подготовлен без бизнес-сущностей и внешних зависимостей.
- [x] SchoolCRM.Application — подготовлен, зависит только от Domain.
- [x] SchoolCRM.Infrastructure — EF Core 10, Npgsql, пустой AppDbContext и DI.
- [x] SchoolCRM.Api — composition root, Serilog, Exception Handler, ProblemDetails.
- [x] GET /api/health/live — не зависит от PostgreSQL.
- [x] GET /api/health/ready — реальная проверка подключения к PostgreSQL.
- [x] При недоступной БД live возвращает 200, ready — безопасный 503 ProblemDetails.
- [x] Неизвестные API-маршруты возвращают 404 ProblemDetails, включая Accept: text/html.
- [x] OpenAPI JSON /api/openapi/v1.json только в Development; в Compose Production возвращает 404.
- [x] Зафиксированы SDK, прямые зависимости и NuGet lockfiles; locked restore проверен.

Соблюдены зависимости Api → Application/Infrastructure, Infrastructure → Application/Domain,
Application → Domain. Domain/Application не зависят от Infrastructure или Api.
EF Core Design подключён для следующих этапов. Миграций, Identity-таблиц, Migrate/EnsureCreated нет.
Health readiness не проверяет ещё не существующую бизнес-схему.

## 3. Реализованный frontend

- [x] React + TypeScript + Vite, Ant Design с русской локалью.
- [x] Layout, Sidebar, Header и навигация.
- [x] React Router: главная, заявки, оборудование, кабинеты, поручения; отдельная страница 404.
- [x] Бизнес-страницы содержат честные заглушки без фиктивных данных.
- [x] Axios с относительным /api, TanStack Query и реальные live/ready запросы.
- [x] Отдельные состояния загрузки, успешного подключения, отказа и неизвестного состояния БД.
- [x] Обновление кнопкой и каждые 30 секунд.
- [x] Обновление вложенных маршрутов через Caddy работает.
- [x] На узком экране меню управляется кнопкой Ant Design с клавиатуры; скрытая панель inert.
- [x] npm lockfile и воспроизводимая npm ci установка.

## 4. Инфраструктура

- [x] Multi-stage Dockerfile backend: restore, build, test target, publish, runtime.
- [x] Multi-stage frontend: npm ci, build, Caddy со статическими файлами.
- [x] API работает от непривилегированного пользователя образа .NET.
- [x] Три Compose-сервиса: schoolcrm-api, schoolcrm-db, schoolcrm-web.
- [x] Постоянный PostgreSQL volume schoolcrm_postgres-data.
- [x] Две отдельные сети: web (project bridge, Caddy/API), database (internal: true, API/PostgreSQL).
- [x] Caddy доступен только на 127.0.0.1:8080; API и PostgreSQL host ports не публикуют.
- [x] Проверено отсутствие PostgreSQL DNS и прямого TCP-доступа из web-контейнера; API из него доступен.
- [x] Caddy сохраняет /api; API-ошибки не обрабатываются как SPA fallback.
- [x] Реальные container healthchecks; в конце проверки все три контейнера healthy.
- [x] .env.example и скрипт безопасного создания локального .env без перезаписи существующего.
- [x] Секреты, build outputs, сертификаты и локальные зависимости исключены из Git/build context.

Docker не публиковал localhost-порт Caddy, пока web имела internal: true. Для публикации
использована project bridge-сеть web; database сохраняет internal: true. Состав сетей,
изоляция БД и публикация только Caddy на loopback соответствуют утверждённой топологии.
Новые постоянные сервисы не добавлены.

Для PostgreSQL-интеграции создана отдельная техническая база schoolcrm_foundation_test без
бизнес-таблиц. Комментарий этой базы использован как контрольная отметка сохранности volume.
После пересоздания контейнера с тем же volume база и отметка сохранились. Volume не удалялся.

## 5. Выполненные проверки

Все результаты ниже получены фактическим запуском 20.10.2026.

| Проверка | Результат |
|---|---|
| dotnet restore, включая --locked-mode | Passed |
| dotnet build на хосте | Passed — 0 ошибок, 0 предупреждений |
| Release build в Docker | Passed — 0 ошибок, 0 предупреждений |
| dotnet test на хосте без тестового подключения | Passed: 1 unit + 7 integration; 1 PostgreSQL test явно Skipped |
| Полный dotnet test в Docker с настоящей PostgreSQL | Passed: 1 unit + 8 integration, 0 failed, 0 skipped |
| npm ci / проверка lockfile | Passed; npm audit сообщил 0 vulnerabilities |
| TypeScript check | Passed |
| Frontend production build на хосте и в Docker | Passed; есть предупреждение размера JS chunk |
| docker compose config --quiet | Passed, секреты не выводились |
| docker compose build | Passed для обоих образов |
| docker compose up -d --wait / ps | Passed, все три сервиса healthy |
| Caddy validate | Passed |
| node scripts/smoke.mjs | Passed: live/ready, API 404/405, assets, все SPA fallback |
| Browser smoke: главная, кнопка обновления, навигация и reload страниц | Passed |
| Browser smoke: неизвестный frontend-маршрут | Passed — русская страница 404 |
| Browser smoke: остановленная БД | Passed — API работает, БД без соединения |
| Browser smoke: остановленный API | Passed — API недоступен, БД в неизвестном состоянии |
| Узкий viewport 900 px и Enter для открытия/закрытия меню | Passed, горизонтального переполнения нет |
| PostgreSQL outage/recovery через Caddy | Passed: live 200, ready 503; после восстановления ready 200 |
| Сохранность volume после пересоздания контейнера БД | Passed, контрольная отметка сохранилась |
| Сетевой состав, loopback bindings и web → DB TCP isolation | Passed |
| AGENTS/REQUIREMENTS SHA-256 и отсутствие локального пароля в Git-кандидатах | Passed |

Unit test проверяет отсутствие деталей/чувствительного сообщения исключения в публичном ответе.
Integration tests используют ASP.NET Core test host: live без БД, безопасный ready 503,
404 ProblemDetails для JSON/HTML Accept, 405, OpenAPI только в Development и настоящий PostgreSQL.
Искусственные бизнес-тесты и EF Core InMemory не использовались.

## 6. Ограничения и нерешённые вопросы

1. **Vite bundle warning:** основной JS примерно 816 kB, gzip 265 kB. Сборка проходит;
   предупреждение не скрыто. Оптимизация загрузки может быть отдельной согласованной задачей.
2. **npm/macOS:** npm ci предупреждает о необязательном install script fsevents.
   TypeScript, сборка и браузерная проверка успешны; системные инструменты не устанавливались.
3. **Foundation не принят владельцем:** технические критерии выполнены, этап остаётся In Progress.
4. Авторизации, ролей, CSRF для будущих операций, бизнес-сущностей и статистики пока нет.
5. Production HTTPS, доверенные сертификаты, Forwarded Headers для TLS proxy, firewall,
   резервирование/восстановление и полный offline-пилот ещё не реализованы и не проверены.
6. PostgreSQL health проверяет соединение, а не миграции и не будущую бизнес-схему.

Во время реализации исправлены отсутствующие короткие Alpine-теги .NET-образов
(заменены на существующие alpine3.24) и несовместимая с localhost-публикацией web internal-сеть.
Блокирующих ошибок Foundation на проверенном окружении не осталось.

## 7. Бизнес-модули

| Модуль | Статус |
|---|---|
| Identity / Authentication | Not Started — Not Authorized |
| Classrooms | Not Started |
| Equipment | Not Started |
| Tickets | Not Started |
| Tasks | Not Started |
| Dashboard со статистикой | Not Started |
| Audit бизнес-изменений | Not Started |

Наличие навигационной заглушки не означает реализацию бизнес-модуля.

## 8. Git

- Репозиторий инициализирован в main.
- .gitignore настроен, локальный .env не включается в Git.
- Коммиты не создавались; remote не настраивался; push не выполнялся.
- Предлагаемый первый коммит: chore: initialize schoolcrm foundation.

## 9. Следующее действие

Владелец проверяет локальное приложение и принимает Foundation. Коммит требует отдельного разрешения.
Stage 2 — Authentication не начинать без явной команды владельца.
Команды запуска, тестов, остановки и просмотра логов находятся в README.md.

## 10. История

- 20.10.2026: подготовлены требования, архитектура, roadmap и постоянные инструкции.
- 20.10.2026: первоначальный аудит завершён; владелец разрешил Foundation.
- 20.10.2026: реализован и проверен технический каркас; обновлена документация;
  приложение оставлено работающим на localhost для приёмки. Authentication не начат.
