# SchoolCRM — Project State

**Версия:** 2.0
**Статус проекта:** In Progress
**Текущий этап:** Stage 7 — Testing & Security: техническая часть проверена, independently reviewed, delivered and published (15.11.2026); **этап не завершён** — согласование пилота со школой не получено. Stage 6 — панель работы и история значимых действий: Completed — verified, independently reviewed, delivered and published; manual check optional (15.11.2026)
**Foundation / Stage 2.1 / Stage 2.2 / Stage 2.3.1:** Completed / Accepted
**Stage 2.3.1:** Code Review, commit и push подтверждены владельцем в задании 2.3.2
**Дата:** 15.11.2026 (AGENTS §16.1: доставка и публикация технической части Stage 7 выполнены; ручная проверка необязательна)
**Stage 2.3.2:** Completed / Accepted — независимый review и ручная приёмка подтверждены владельцем в задании 3.1; commit `ff9cf9c`

**Stage 3.1:** Completed / Accepted — независимый review и ручная приёмка подтверждены владельцем в задании 3.2; commit `bc088af`.

**Stage 3.2:** Completed / Accepted — независимый статический review без блокирующих ошибок, ручная приёмка и commit подтверждены владельцем в задании 3.3. Commit `40992da`; удалённый `main` проверен через GitHub connector и совпадает.

**Stage 3.3:** Completed / Accepted — независимый статический review без блокирующих ошибок, готовность и commit подтверждены владельцем в задании 3.4. GitHub main = `0cd44b5`, ahead/behind 0.

**Stage 3.4:** Completed / Accepted — в задании 4.1 владелец подтвердил независимый статический Code Review и ручную приёмку. Commit `9a389da` опубликован: GitHub compare HEAD→main identical, ahead/behind 0. Старые отчёты ниже сохраняют статус на момент их написания; актуальный результат Stage 4.1 — §15.

**Stage 4.1:** Completed / Accepted — независимый Code Review и окончательная приёмка подтверждены
владельцем в задании 4.2. Опубликованный commit `f65ec7a`. Старые Pending/Not Verified в §15–16
описывают историю; актуальный результат 4.2 — §17. Stage 4 целиком не принят.

**Stage 4.2:** Completed / Accepted — независимый статический Code Review без блокирующих замечаний, приёмка и commit подтверждены владельцем в задании 4.3. Commit `ac603cb` опубликован; GitHub compare с main identical, ahead/behind 0. Старые Pending ниже — история.

**Stage 4.3:** Completed / Accepted — независимый review, исправление Medium и повторная проверка подтверждены владельцем в задании 4.4. Commit `abfa666` проверен на локальном и удалённом main.

**Основной Development:** Stage 5.3 доступен на [localhost:8080/tasks](http://localhost:8080/tasks).
Обновлены API и Caddy; схема — 11 миграций. Проверки развёртывания 5.3 — §35; §30 и §33 — история 5.2.
Владелец подтвердил статический review 5.1 без блокирующих замечаний и разрешил 5.2.
Независимый review 5.2 пройден 14.11.2026 без блокирующих замечаний (§32); доставка в основной
Development и публикация в `main` выполнены по постоянному разрешению §16.1 (§33). Ручная проверка
владельцем не обязательна и не выполнялась. **Stage 5.3 разрешён новым заданием владельца,
реализован, проверен, доставлен и опубликован commit `1fcdb4d`; Stage 5 завершён.**
Первичные дефекты устранены, независимый review пройден; 309 unit / 264 PostgreSQL integration /
419 frontend tests и disposable HTTP suites прошли без пропусков. Ошибки первых прогонов и таймауты
MiniMax сохранены в [docs/reports/STAGE_5_3_REVIEW.md](../reports/STAGE_5_3_REVIEW.md), доставка и публикация — §35.
Основной localhost и БД обновлены до 6 с проверкой сохранности данных; Stage 6 реализована,
независимо reviewed, доставлена и опубликована (§38–§39). **Stage 7 (техническая часть):
реализована, проверена, независимо reviewed, доставлена на localhost и опубликована**
(commits `06c7343`, `cf30a05`; §41–§42); этап не завершён — согласование пилота со школой открыто.

**UI-итерация 15.11.2026 (не этап):** на `/tasks` переключатель «Только просроченные» сделан компактным
(стандартные 44 px вместо растянутой полосы ~150 px). Поведение фильтра, API, подписи и зависимости
не менялись; backend, схема БД и AGENTS/REQUIREMENTS/ARCHITECTURE не затронуты. Независимый review
архитектора пройден без блокирующих замечаний; реализация, проверки и доставка — §37.

**UI-итерация 15.11.2026 (не этап, дефект макета `/`):** устранён реальный дефект панели работы —
таблица «Критические и срочные» выходила за карточку и за правый край страницы, документ
прокручивался по горизонтали; счётчики имели разную высоту, седьмой переносился один. Изменён
только frontend (стили, счётчики, доступная с клавиатуры область прокрутки таблиц); backend, API,
схема БД, cookie-сессия, права доступа и зависимости не затронуты. Проверено в реальном Chrome:
`document.scrollWidth === clientWidth` на 1440/1280/1024/768/390/320 (до правки +147…+441 px),
454 frontend-теста (443 прежних + 11 новых), typecheck, build, `docker compose config --quiet`.
Независимый review архитектора пройден: приняты containment CSS, локальная обёртка, сетка счётчиков
и обёртки таблиц; замечание по клавиатурной обработке исправлено (клавиши прокрутки только при
фокусе самой области и без модификаторов) и перепроверено. **Доставлено на основной localhost:8080
(обновлён только веб-сервис; API, БД, тома, ключи и данные не менялись) и опубликовано в
`kartavy4/school-crm:main` — commit `194fb01` плюс отдельный коммит документации, §43.**

## 1. Область и история

SchoolCRM остаётся системой IT-заявок, оборудования и поручений руководителя.
Foundation и Backend Authentication приняты ранее; приёмка Stage 2.2 подтверждена владельцем
в задании Stage 2.3.1. В этом задании также подтверждён существующий Admin в Development-БД.
Прежние документы отставали от этих подтверждений. ARCHITECTURE.md содержит историческую
статусную строку 2.1; архитектура не изменена. AGENTS.md и REQUIREMENTS.md не менялись.

Stage 2.3.1 реализует только backend управления сотрудниками и минимальную совместимость
React с обязательной сменой пароля. Интерфейс управления сотрудниками, бизнес-модули,
ученики и учебные данные не добавлены. В §2–7 сохранён исторический отчёт этой итерации.
Stage 2.3.1 теперь принят владельцем, commit/push подтверждены в задании Stage 2.3.2.
Результат новой frontend-итерации приведён в §8.

История проверок: Stage 2.1 — 9 unit + 40 integration; Stage 2.2 — те же backend tests,
37 frontend tests, builds/Compose и браузерный login/logout на изолированной PostgreSQL.
Текущие результаты приведены в §5; прежние проверки не выдаются за новые.

## 2. Users API и модель

- Общий AppDbContext и существующий ApplicationUser/Identity сохранены.
- DisplayName уже существовал (обязательный, до 200 символов). Добавлены IsActive,
  MustChangePassword, CreatedAt (UTC) и nullable UpdatedAt (UTC). Email остаётся необязательным.
- Application содержит DTO, валидацию и IUserManagementService; Infrastructure реализует
  запросы, транзакции и Identity-операции; Api содержит тонкие endpoints и HTTP-маппинг ошибок.
- GET /api/users: page=1/pageSize=20 по умолчанию, pageSize 1–100, page 1–1000000;
  search по логину/имени без учёта регистра, role и isActive; стабильный порядок
  NormalizedUserName → Id. Поиск обрабатывает %/_ как обычные символы. Read-only queries
  используют AsNoTracking и DTO; роли запрашиваются только для страницы, без N+1.
- GET /api/users/{id}, POST /api/users, PUT /api/users/{id}, PUT /api/users/{id}/roles,
  POST /api/users/{id}/disable, /enable, /reset-password.
- Все Users endpoints требуют существующую Admin policy. Teacher и Manager получают 403,
  анонимный клиент — 401. Все изменяющие запросы проходят CsrfValidationFilter.
- Назначаются Teacher, Manager или обе роли средствами UserManager. Admin нельзя назначить
  или удалить через API. Любой аккаунт с Admin (включая несколько ролей и текущего Admin)
  защищён от изменения логина/имени, ролей, активности и сброса пароля через Users API.
- Валидация UUID, логина, имени, ролей, границ пагинации и состояний. Занятый логин
  и конфликт изменения дают 409; нет записи — 404; неверные данные — ValidationProblem.
  Уникальность логина проверяется Identity и уникальным индексом PostgreSQL, включая гонку создания.
- Изменения атомарны: EF transaction, блокировка строки пользователя FOR UPDATE;
  Identity concurrency failures/конкурентное занятие логина обрабатываются как 409.
- DTO явно разрешают поля; password hash, stamps и внутренние поля Identity не выдаются
  и не принимаются через массовое присваивание. Все Users/auth ответы — no-store.

## 3. Пароли, отключение и сессии

POST создания и reset-password возвращают {user,temporaryPassword}. Сервер генерирует пароль
из 32 криптографически случайных байтов с символами, удовлетворяющими текущей Identity policy.
Пароль выдаётся только в этом ответе Admin. В БД сохраняется только хеш; пароли/токены не
попадают в URL, документацию, технические логи или внешние сервисы. При потере ответа нужен
новый reset; повторное чтение временного пароля отсутствует. Передача сотруднику — лично
безопасным способом; для реальной сети требуется HTTPS.

Новый сотрудник и пользователь после reset получают MustChangePassword=true. Login сохраняет
cookie-контракт и добавляет mustChangePassword в login/me DTO. До смены backend допускает
только csrf/me/logout/change-password; остальные /api запросы возвращают 403 с code
password_change_required. React показывает только форму обязательной смены вместо защищённых
страниц, включая восстановление сессии. Полноценный Users UI не реализован.

POST /api/auth/change-password требует авторизацию, свежий CSRF, текущий временный и новый
пароли, общую auth rate limit policy и соблюдение Identity password policy. Новый пароль должен
отличаться от временного. Ошибочные проверки сохраняют Account Lockout. Изменение пароля и
снятие флага выполняются в транзакции под блокировкой пользователя. Операция разрешена только
при установленном флаге. После успеха — 204, logout, очистка приватного query cache и повторный
вход с новым паролем. Все прежние cookies, включая другие временные сессии, отозваны.

IsActive не является LockoutEnd: disable запрещает вход с общей ошибкой 401 и меняет stamp.
Enable не восстанавливает старые cookies и не сбрасывает lockout. Повторный enable/disable
и reset отключённого аккаунта дают 409. Сброс пароля использует штатные Identity reset token
providers; токен остаётся внутри сервера. Установка пароля обновляет SecurityStamp.

При КАЖДОМ запросе с cookie проверяются IsActive и SecurityStamp отдельной read-only проекцией.
При отключении, изменении профиля/ролей или reset старые cookies отклоняются уже на следующем
запросе. Identity validator с периодом 5 минут сохранён для обновления principal. Цена — одно
дополнительное чтение пользователя на запрос; уже начавшийся запрос отзыв не прерывает.

## 4. Сохранённая защита и миграция

Сохранены HttpOnly/Strict cookies (Secure вне Development), сессия 8 часов без sliding/remember-me,
CSRF с identity-bound токеном, 5 ошибок → lockout на 15 минут, лимит 20 auth-попыток/минуту/IP,
самостоятельные Admin/Manager/Teacher policies, no public registration, no JWT/localStorage.
Production HTTPS-требование распространено и на Users API. Reverse proxy доверяется только
явным KnownProxies на один переход; отсутствие peer не разрешает forwarded scheme.

Data Protection: постоянный key ring, фиксированное имя SchoolCRM, Unix 0700, безопасный путь;
Production требует отдельный key ring и RSA-сертификат с закрытым ключом. Plaintext Development
keys в Production отклоняются. Сертификат/PFX password читаются из внешних файлов.
CLI --initialize-auth не менялась; настоящий первоначальный Admin через API не управляется.

Миграция 20261021052133_UserManagement добавляет только четыре поля. IsActive=true,
MustChangePassword=false для прежних пользователей; CreatedAt получает время миграции,
поскольку исторической даты в схеме не было; UpdatedAt=null. Данные, пароли и роли сохраняются.
Миграция проверена на изолированной PostgreSQL, включая upgrade с существующим Admin и повтор.
В Development выполнена явная --migrate-database дважды; сравнение агрегированных отпечатков
подтвердило неизменность ВСЕХ прежних полей Identity и связей ролей, без вывода их содержимого.
Рабочие пользователи не создавались, не удалялись, пароли/stamps не изменялись. БД/volumes не сбрасывались.

## 5. Проверки Stage 2.3.1 — фактически выполнены 21.10.2026

| Проверка | Результат |
|---|---|
| dotnet restore --locked-mode | Passed |
| dotnet build --no-restore на хосте | Passed — 0 ошибок, 0 предупреждений |
| dotnet test --no-build без тестового подключения | 23 unit + 12 доступных integration Passed; 31 PostgreSQL case Skipped (не считается DB-проверкой) |
| node scripts/test-backend.mjs, Release/Docker/реальная изолированная PostgreSQL | **23 unit + 54 integration Passed, 0 failed / 0 skipped** |
| Migration upgrade со старой схемы/Admin, повторное применение, HasPendingModelChanges | Passed в PostgreSQL integration test |
| Development CLI migration и повтор, прежние поля Identity/роли | Passed — сохранены |
| npm ci | Passed, audit: 0 vulnerabilities; прежнее macOS fsevents warning |
| TypeScript, npm test, production build | **41 frontend tests Passed**, build Passed |
| docker compose config --quiet / build / up -d --wait | Passed — PostgreSQL/API/Caddy healthy |
| node scripts/smoke.mjs на обновлённом рабочем Compose | Passed — health/auth/Users 401/CSRF/404/405/OpenAPI/assets/SPA |
| Полный HTTP smoke через Caddy в disposable fixture | Passed — create/list/update/roles/disable/enable/reset/change-password, cookies, CSRF, Admin guard |
| Логи API во временном окружении | Проверено отсутствие bootstrap, временных и новых тестовых паролей |
| Браузер страницы входа через тестовый Caddy | Passed — русский login, защищённый Layout скрыт |
| git diff --check, AGENTS/REQUIREMENTS/ARCHITECTURE | Passed — постоянные инструкции/требования/архитектура не изменены |

14 новых integration cases группируют все 16 запрошенных сценариев, включая матрицу всех
Users endpoints для anonymous/Manager/Teacher, CSRF отсутствующий/неверный/чужого браузера,
несколько ролей, отзыв cookies, lockout, массовое присваивание, гонку одинаковых логинов,
пагинацию/фильтры и миграцию. Добавлены 14 unit cases правил ролей/валидации/границ пагинации.
4 frontend cases проверяют обязательную форму после login/reload, ошибки/подтверждение пароля,
очистку query cache, свежий CSRF и logout ограниченной сессии.

Первый прогон выявил устаревший тест отсутствия /api/users; ожидание обновлено, публичная
регистрация по-прежнему отсутствует. Frontend-тест выявил потерю необязательного success-banner
при закрытии формы: завершение упрощено до штатного logout/возврата к login, без лишнего
состояния маршрута. Финальные прогоны успешны. Первоначальные ошибки не засчитываются как Passed.

## 6. Ограничения и следующий шаг — исторический отчёт Stage 2.3.1

- Ожидается независимый Code Review и приёмка владельца Stage 2.3.1.
- Вход с рабочей учётной записью владельца и интерактивная браузерная смена пароля — Not Verified.
  Полный парольный цикл проверен через реальные HTTP и frontend component tests.
- Production HTTPS/Caddy, сертификаты рабочих станций, KnownProxies, firewall, backup/restore,
  Windows ACL и ротация сертификата остаются отдельной областью. Это localhost Development.
- Vite chunk ~884 kB / 285 kB gzip и npm/macOS fsevents warning не блокируют сборку.
- Readiness подтверждает соединение с БД, а не актуальность миграций. Logout отзывает только
  текущую браузерную cookie; отключение/reset/изменение профиля или ролей отзывают все сессии.
- Временное HTTP/browser-окружение использовало только вымышленные данные и отдельную PostgreSQL
  в tmpfs. Его ресурсы и реквизиты удалены после проверки; рабочий Compose продолжает работать.

## 7. Изменённые файлы и Git — исторический отчёт Stage 2.3.1

Изменены/добавлены 33 файла. Production dependencies и lockfiles не менялись.

```text
CHATGPT_HANDOFF.md
NEXT_STEPS.md
PROJECT_STATE.md
README.md
ROADMAP.md
backend/src/SchoolCRM.Api/Authentication/AccountCookieValidation.cs
backend/src/SchoolCRM.Api/Authentication/AuthEndpoints.cs
backend/src/SchoolCRM.Api/Authentication/AuthSessionService.cs
backend/src/SchoolCRM.Api/Authentication/AuthenticationConfiguration.cs
backend/src/SchoolCRM.Api/Program.cs
backend/src/SchoolCRM.Api/Users/UserEndpoints.cs
backend/src/SchoolCRM.Application/Authentication/CurrentUserResponse.cs
backend/src/SchoolCRM.Application/Users/IUserManagementService.cs
backend/src/SchoolCRM.Application/Users/UserContracts.cs
backend/src/SchoolCRM.Infrastructure/DependencyInjection.cs
backend/src/SchoolCRM.Infrastructure/Identity/ApplicationUser.cs
backend/src/SchoolCRM.Infrastructure/Persistence/AppDbContext.cs
backend/src/SchoolCRM.Infrastructure/Persistence/Migrations/20261021052133_UserManagement.Designer.cs
backend/src/SchoolCRM.Infrastructure/Persistence/Migrations/20261021052133_UserManagement.cs
backend/src/SchoolCRM.Infrastructure/Persistence/Migrations/AppDbContextModelSnapshot.cs
backend/src/SchoolCRM.Infrastructure/Users/UserManagementService.cs
backend/tests/SchoolCRM.IntegrationTests/AuthenticationEndpointTests.cs
backend/tests/SchoolCRM.IntegrationTests/UserManagementEndpointTests.cs
backend/tests/SchoolCRM.UnitTests/UserInputValidationTests.cs
frontend/src/features/auth/api/auth.ts
frontend/src/features/auth/api/errors.ts
frontend/src/features/auth/components/AuthRoutes.tsx
frontend/src/features/auth/components/Authentication.test.tsx
frontend/src/features/auth/components/RequiredPasswordChangePage.tsx
frontend/src/features/auth/hooks/useAuthMutations.ts
frontend/src/features/auth/types.ts
frontend/src/test/authServer.ts
scripts/smoke.mjs
```

Коммит и push не выполнялись. Предлагаемый коммит:
`feat: add secure backend user management and required password change`.
Следующее действие — Code Review владельца по README; Stage 2.3.2 не начинать автоматически.

## 8. Stage 2.3.2 — React User Management, 21.10.2026 (исторический отчёт)

Последующее принятие Stage 2.3.2 подтверждено владельцем в задании 3.1. Статусы ожидания ниже относятся к моменту исходного отчёта; актуальный результат — §10.

**Implemented / Pending Independent Code Review.** Окончательная приёмка владельцем не выполнена.
Прежние статусы 2.3.1/2.3.2 в документации отставали от подтверждения владельца и актуализированы.
Историческая строка 2.1 в ARCHITECTURE.md сохранена; архитектура и требования не менялись.
Backend, миграции, зависимости и рабочая БД не изменены.

### Реализация и безопасность

- `/users` и пункт Sidebar доступны только Admin из единого `/me`. AdminRoute вложен
  в ProtectedRoute: проверка сессии и обязательная смена пароля приоритетны. Teacher, Manager
  и Teacher+Manager видят 403 без запроса Users; Admin с дополнительной ролью допущен.
- `features/users`: DTO/API/hooks, UsersPage, UserDetailsDrawer, UserActionDialog,
  TemporaryPasswordDialog, компоненты ролей/статусов/дат, API и UI-тесты.
- Серверные поиск (debounce 350 мс), фильтры роли/активности и пагинация 10/20/50/100.
  Параметры входят в query key, прежние GET отменяются. Поиск/фильтры/размер страницы
  сбрасывают страницу; опустевшая последняя страница корректируется. Есть loading/empty/
  no-results/error/retry. Горизонтальная прокрутка ограничена таблицей.
- Карточка через GET по ID, обновление и 404. UTC-даты показаны в зоне браузера;
  для прежних аккаунтов объясняется дата миграции вместо исторической регистрации.
- Создание, отдельные формы логина/имени и Teacher/Manager, disable/enable/reset.
  Опасные действия подтверждаются. Перед действием существующий аккаунт читается по ID;
  Admin защищён от любых изменений, включая несколько ролей. Reset выключенного недоступен.
- Существующие Axios, cookie auth, csrfHeaders и очистка приватных query переиспользованы.
  Перед каждым POST/PUT — свежий identity-bound CSRF с серверным headerName и AbortSignal.
  Нового auth store/CSRF-клиента/permission engine нет.
- Keys: `['users','list',params]`, `['users','detail',id]`. Успех инвалидирует только Users.
  Нет optimistic updates, polling и automatic mutation retry; синхронный guard блокирует
  двойной submit. Сеть/5xx объясняют неопределённый результат и предлагают обновить данные.
- 400/401/403/404/409/429/5xx дают безопасные русские сообщения без тела ответа. 401 очищает
  приватные query и возвращает login. Обычный 403 сохраняет сессию. Специальный код
  password_change_required перепроверяет `/me` для прежней обязательной формы.
- Create/reset потребляют ответ внутри mutationFn, возвращающей **void**: пароль отсутствует
  в query и mutation cache. Он живёт только в состоянии открытого UI, скрыт по умолчанию;
  просмотр/clipboard требуют отдельного нажатия. Ошибка clipboard обработана.
- Закрытие, уход, смена identity и logout удаляют компонент/состояние. Незавершённая операция
  получает abort; поздний ответ игнорируется. Abort не гарантирует отмену уже принятой сервером
  операции. Секрет не пишется в storage, URL, Router state, логи или документацию.

### Проверки — фактически выполнены

| Проверка | Результат |
|---|---|
| `cd frontend && npm ci` | Passed, lockfile сохранён, прежнее предупреждение fsevents |
| `npm run typecheck` | Passed |
| `npm test` | **82 passed, 0 failed / 0 skipped**, 41 прежний + 41 новый сценарий |
| `npm run build` | Passed; JS ~1211 kB / 386 kB gzip, chunk warning |
| `npm audit` | 0 vulnerabilities |
| `dotnet restore backend/SchoolCRM.slnx --locked-mode` | Passed |
| `dotnet build backend/SchoolCRM.slnx --no-restore` | Passed, 0 ошибок / предупреждений |
| `dotnet test backend/SchoolCRM.slnx --no-build` | 23 unit + 12 integration passed, 31 DB case skipped без подключения |
| `node scripts/test-backend.mjs` | **23 unit + 54 PostgreSQL integration passed, 0 failed / 0 skipped** |
| `docker compose config --quiet` / `docker compose build` | Passed |
| `node scripts/auth-browser-environment.mjs` | Отдельные PostgreSQL/API/Caddy healthy; БД и keys в tmpfs |
| `SCHOOLCRM_URL=http://localhost:18080 node scripts/smoke.mjs` | Passed, включая `/users`, health/auth/CSRF/OpenAPI/local assets/SPA |
| Development OpenAPI | Восемь Users операций и DTO сверены с TypeScript и исходным C# |
| Реальный браузер/Caddy | Admin login/list/create Teacher/edit/Teacher+Manager/disable/enable/reset, masked/reveal password, close/reload/logout, обязательная смена, новый login, 403 и отсутствие Sidebar у Teacher+Manager после reload |
| Responsive | 1280×800 и 320×760, scrollWidth=clientWidth; форма на 320 px без переполнения |
| Логи | 0 browser errors; известные bootstrap/временный/новый тестовые пароли отсутствуют в логах API |
| `git diff --check` | Passed |

Тесты используют реальные Ant Form/Modal/Drawer, Router, Query, hooks и Axios, подменён только
транспорт. Проверяются роли, пагинация/фильтры/debounce/поздний поиск, валидация, payload/CSRF,
конфликты, подтверждения, двойной submit, отсутствие retry, оба кеша/clipboard, настоящий logout
и поздний reset после navigation/logout. Первые прогоны выявили ошибки TypeScript и тестовых
обращений к Ant Design; они исправлены. Финальные прогоны успешны, первоначальные — не Passed.

### Ограничения, изменённые файлы и Git

Независимый Code Review/приёмка 2.3.2, рабочий аккаунт владельца и Production — **Not Verified**.
Проверки использовали только вымышленных сотрудников в отдельной БД. Рабочие БД/пользователи/
volumes не изменены. Временное окружение и реквизиты удалены после проверки.
Chunk вырос из-за административных Ant Design компонентов; разделение загрузки можно согласовать
отдельно. Stage 3, новые бизнес-модули и зависимости не добавлены.

Изменены: AppRouter, AppLayout, AuthRoutes, auth/api/auth.ts (экспорт/abort прежнего CSRF),
auth/hooks/useAuthMutations.ts (экспорт прежней очистки), styles.css, scripts/smoke.mjs и пять
документов PROJECT_STATE/NEXT_STEPS/CHATGPT_HANDOFF/ROADMAP/README.
Добавлены: features/users/{types.ts,api/{users.ts,errors.ts,users.test.ts},hooks/useUsers.ts,
components/{UsersPage.tsx,UserActionDialog.tsx,UserDetailsDrawer.tsx,TemporaryPasswordDialog.tsx,
UserDisplay.tsx,Users.test.tsx}} и test/usersServer.ts.

Ветка `main`, исходный HEAD `f707ee0` — принятый Stage 2.3.1. Владелец отдельно разрешил
фиксацию и публикацию Stage 2.3.2 в `kartavy4/school-crm`, ветка `main`, с сообщением
`feat: add admin employee management UI`. Независимый Code Review и приёмка ещё ожидаются.

## 9. Основной локальный адрес после Stage 2.3.2

По обращению владельца проверено: основной Compose оставался healthy на `http://127.0.0.1:8080`,
но web-контейнер обслуживал предыдущую сборку. `18080` использовался только для временного
fixture и после его удаления недоступен; основной порт не менялся.

Выполнено `docker compose up -d --no-deps --build --wait schoolcrm-web`: обновлён только
frontend/Caddy. API и PostgreSQL не пересоздавались, пользователи и volumes не изменялись.
`node scripts/smoke.mjs` на основном `8080` — Passed, включая health и `/users`.
Проверено точное совпадение обслуживаемого JS с текущей frontend/dist и наличие Users UI.
README поясняет разницу портов и команду обновления только frontend.
Владелец подтвердил успешную ручную проверку создания пользователя. После подготовки архива
он отдельно разрешил commit и публикацию в GitHub; это не подтверждение независимого Code Review.


## 10. Stage 3.1 — Classrooms Management, 22.10.2026 (исторический отчёт)

**Implemented / Pending Independent Code Review.** Реализована только область кабинетов;
приёмка владельцем ещё не выполнена. Stage 2.3.2 принят после независимого review и ручной
проверки согласно новому заданию владельца. Начальное дерево чистое, `main`, HEAD
`ff9cf9c2717fe6022e9f9b4c910d490189b9e7c3` (принятый Users UI), совпадал с локальной `origin/main`.
Предыдущую итерацию фиксировать не требовалось. Документы отставали от подтверждений владельца;
статусы актуализированы, прежние отчёты сохранены как исторические.

### Реализация

- Domain Classroom: Id/Number/nullable Name/Floor/Description/CreatedAt/UpdatedAt. Number строковый,
  с Trim и ведущими нулями; лимиты 32/200/2000. Optional blank → null, Floor nullable int, UTC DateTime.
  Domain validation переиспользована Application. Невалидное обновление не меняет объект;
  no-op не меняет дату. Framework/base entity/новые business modules не добавлены.
- Один AppDbContext, отдельный mapping. Миграция `20261022080154_Classrooms` создаёт только
  Classrooms, varchar limits, timestamp with time zone, check непустого номера, generated
  `NormalizedNumber=upper(btrim(Number))`, unique index `IX_Classrooms_NormalizedNumber`.
  Прежние миграции не редактировались, Identity модель не менялась.
- Backend validation + DB uniqueness: регистр/краевые пробелы игнорируются, 101/0101 различны.
  Нет зависимости от .NET uppercase: регистр нормализуется PostgreSQL, поиск ILIKE использует
  PostgreSQL locale. Экранированы %, _ и обратный слеш. Cyrillic/race/direct SQL constraints проверены.
  Только unique violation этого индекса даёт 409; другой unique violation остаётся безопасным 500.
- Application DTO/requests/query/page/result/IClassroomService; Infrastructure async EF,
  AsNoTracking, DTO projection, server pagination и стабильный Number→Id. После Save читается
  persisted DTO с точностью timestamps PostgreSQL. Api — четыре тонких endpoints:
  GET list/detail, POST 201/Location, PUT 200; validation 400, absent 404, duplicate 409; DELETE нет.
- Чтение — authenticated; mutations — прежняя Admin policy + CsrfValidationFilter. Проверены
  Teacher/Manager/Teacher+Manager 403, Admin+Teacher разрешён. Все Classrooms ответы no-store,
  HTTPS в Production; прежний global mustChangePassword и trusted proxy enforcement сохранены.
- React features/classrooms: API/hooks/types, таблица, Ant Form Modal, Drawer. Русский UX,
  number/name search debounce 350 мс, server pagination, separate empty/no-results, retry/loading.
  Актуальный GET для edit, plain text Description, формы не теряют ввод при ошибке, двойной submit
  блокируется синхронно; automatic retry mutations/optimistic updates/polling отсутствуют.
- Существующие Axios/cookie auth/csrfHeaders/current-user/private cache cleanup сохранены.
  Query keys list/params и detail/id, отмена старых GET, invalidation после save, gcTime=0.
  401 → очистка и login; обычный 403 сохраняет session; password_change_required → /me.
  Страница key по identity, mutation abort при unmount и игнорирование поздних ответов.
- Рабочие Compose/БД/пользователи/volumes не изменялись. Disposable PostgreSQL/key ring — tmpfs.
  Не добавлены Equipment/Tickets/Tasks, фиктивные counts, удаление или архивация кабинетов.

### Фактически выполненные проверки

| Команда / проверка | Результат |
|---|---|
| `dotnet restore backend/SchoolCRM.slnx --locked-mode` | Passed |
| `dotnet tool restore`, `dotnet ef migrations add Classrooms --project backend/src/SchoolCRM.Infrastructure` с фиктивным design-time подключением | Passed, без подключения к рабочей БД |
| `dotnet build backend/SchoolCRM.slnx --no-restore` | Passed, 0 ошибок/предупреждений |
| `dotnet test backend/SchoolCRM.slnx --no-build` | 46 unit + 12 integration passed, 38 DB cases skipped без подключения |
| `node scripts/test-backend.mjs` | **46 unit + 66 PostgreSQL integration passed, 0 failed/skipped**, Release/Docker |
| Migration upgrade со схемы 2.3.2, repeat, HasPendingModelChanges, все поля Users/Roles/UserRoles, прежний Admin login | Passed, отдельная PostgreSQL |
| Number direct SQL uniqueness/check, concurrent POST, update conflict | Passed, одна запись и 201+409 |
| `cd frontend && npm ci` | Passed, lockfile сохранён, прежний fsevents warning |
| `npm run typecheck`, `npm test` | Passed, **114 frontend tests, 0 failed/skipped** (82 прежних + 32 новых) |
| `npm run build`, `npm audit` | Passed, 0 vulnerabilities; JS 1242.33 kB / 394.41 kB gzip, прежний chunk warning |
| `docker compose config --quiet`, `docker compose build` | Passed |
| `node scripts/auth-browser-environment.mjs` | Disposable PostgreSQL/API/Caddy healthy, рабочая БД не используется |
| `SCHOOLCRM_URL=http://localhost:18080 node scripts/smoke.mjs` | Passed: health/auth/Users+Classrooms 401/CSRF/OpenAPI/404/405/assets/SPA |
| `SCHOOLCRM_URL=http://localhost:18080 SCHOOLCRM_TEST_CREDENTIALS=<fixture/credentials.json> node scripts/smoke-classrooms.mjs` | Passed: Admin lifecycle/409/CSRF, Teacher/Manager/Teacher+Manager read+POST/PUT403/required change/logout |
| Development OpenAPI | Ровно четыре Classrooms-операции, DTO сверены с TypeScript |
| Настоящий браузер через Caddy | Admin+Teacher login/create101+101А/duplicate409/edit name+floor/search/detail/logout; Teacher/Manager/Teacher+Manager read-only; reload сохраняет session |
| Responsive | 320×760 и 1280×800: document scrollWidth=clientWidth, форма на 320 px без overflow |
| Known fixture passwords в API logs | Не обнаружены; реальные пароли не использовались |
| `git diff --check` | Passed |

Первый PostgreSQL-прогон обнаружил различие точности даты между POST и GET (DateTime ticks против
микросекунд PostgreSQL). Исправлено возвратом сохранённой DTO-проекции. Первые frontend-прогоны
выявили ошибки тестовых обращений к многострочному тексту/Ant Drawer; исправлены. Design-time
генерация сначала потребовала обязательную строку подключения; повторена с фиктивным адресом.
Финальные прогоны успешны; первоначальные ошибки не выдаются за Passed.

### Ограничения / Not Verified

Независимый review и приёмка 3.1, применение миграции/обновление основного Development Compose,
рабочая identity владельца, Production HTTPS/сертификаты/proxy/firewall/backup/restore и реальная
школьная сеть — **Not Verified**. Автоматизированная проверка сохранения данных относится к
изолированной PostgreSQL. Исходные рабочие БД/volumes не менялись. Тестовые ресурсы/реквизиты
удалены после проверки; browser tab закрыт, viewport override снят.

Одновременное редактирование не имеет версии записи: последнее успешное сохранение побеждает.
Это ограничение явно сохранено без добавления concurrency framework; уникальность номера при
конкурентных writes гарантирована. Неопределённый ответ mutation требует проверить список;
abort не отменяет уже принятую сервером операцию. Формы edit не перезаписывают ввод фоновым GET.
Нет оборудования/связанных заявок/счётчиков; эти части REQUIREMENTS относятся к будущим этапам.
Прежний chunk/fsevents warning сохранён. Архитектура и зависимости не изменены.

### Изменённые файлы и Git

```text
CHATGPT_HANDOFF.md
NEXT_STEPS.md
PROJECT_STATE.md
README.md
ROADMAP.md
backend/src/SchoolCRM.Api/Classrooms/ClassroomEndpoints.cs
backend/src/SchoolCRM.Api/Program.cs
backend/src/SchoolCRM.Application/Classrooms/ClassroomContracts.cs
backend/src/SchoolCRM.Domain/Classrooms/Classroom.cs
backend/src/SchoolCRM.Infrastructure/Classrooms/ClassroomService.cs
backend/src/SchoolCRM.Infrastructure/DependencyInjection.cs
backend/src/SchoolCRM.Infrastructure/Persistence/AppDbContext.cs
backend/src/SchoolCRM.Infrastructure/Persistence/Configurations/ClassroomConfiguration.cs
backend/src/SchoolCRM.Infrastructure/Persistence/Migrations/20261022080154_Classrooms.Designer.cs
backend/src/SchoolCRM.Infrastructure/Persistence/Migrations/20261022080154_Classrooms.cs
backend/src/SchoolCRM.Infrastructure/Persistence/Migrations/AppDbContextModelSnapshot.cs
backend/tests/SchoolCRM.IntegrationTests/ClassroomEndpointTests.cs
backend/tests/SchoolCRM.IntegrationTests/UserManagementEndpointTests.cs
backend/tests/SchoolCRM.UnitTests/ClassroomTests.cs
frontend/src/app/router/AppRouter.tsx
frontend/src/features/classrooms/api/classrooms.test.ts
frontend/src/features/classrooms/api/classrooms.ts
frontend/src/features/classrooms/api/errors.ts
frontend/src/features/classrooms/components/ClassroomDetailsDrawer.tsx
frontend/src/features/classrooms/components/ClassroomFormDialog.tsx
frontend/src/features/classrooms/components/Classrooms.test.tsx
frontend/src/features/classrooms/components/ClassroomsPage.tsx
frontend/src/features/classrooms/hooks/useClassrooms.ts
frontend/src/features/classrooms/types.ts
frontend/src/styles.css
frontend/src/test/classroomsServer.ts
scripts/smoke-classrooms.mjs
scripts/smoke.mjs
```

Ветка `main`, HEAD остаётся `ff9cf9c`; изменения Stage 3.1 не закоммичены. Commit/push,
reset/clean/rebase не выполнялись. AGENTS.md, REQUIREMENTS.md, ARCHITECTURE.md сохранены.
Следующее действие — независимый Code Review и checklist README, затем приёмка владельцем.
Предлагаемый commit после review: `feat: add classroom management`. Stage 3.2 Equipment не начат.


## 11. Обновление основного localhost:8080 после Stage 3.1

22.10.2026 по обращению владельца «изменений не вижу, localhost:8080» обновлено основное
Development окружение. Причина: Stage 3.1 первоначально проверялся в disposable fixture,
а основной Compose продолжал отдавать прежний backend/frontend Stage 2.3.2.

- Выполнены `docker compose config --quiet` и `docker compose build`.
- API кратковременно остановлен командой `docker compose stop schoolcrm-api` для согласованной
  проверки сохранности данных. PostgreSQL не останавливался и не пересоздавался.
- До миграции создана резервная копия `pg_dump -Fc` вне репозитория в
  `~/.local/share/schoolcrm/backups/20261022-135021-before-classrooms-d7ecd175/schoolcrm.dump`.
  Каталог 0700, файл 0600; архив проверен через `pg_restore --list` без вывода содержимого.
- Сохранены агрегированные отпечатки всех полей и количества строк семи Identity-таблиц;
  содержимое пользователей, паролей и связей не выводилось в инструменты/отчёт.
- `docker compose run --rm --no-deps schoolcrm-api --migrate-database` выполнен дважды:
  первый запуск применил только `20261022080154_Classrooms`, повтор подтвердил отсутствие
  ожидающих миграций. Обе команды завершились с кодом 0.
- Сравнение после миграции подтвердило полную неизменность всех семи Identity-таблиц, включая
  Users, Roles, UserRoles, хеши паролей и stamps. Вымышленные кабинеты/пользователи в рабочей
  Development-БД не создавались. Database volume и Data Protection key ring сохранены.
- `docker compose up -d --no-deps --wait schoolcrm-api schoolcrm-web`: обновлены только API/Caddy,
  все три сервиса healthy. `SCHOOLCRM_URL=http://localhost:8080 node scripts/smoke.mjs` — Passed.
- Побайтовое сравнение JS, отдаваемого Caddy, с `frontend/dist` подтвердило текущую сборку
  Classrooms UI. OpenAPI содержит четыре Classrooms операции; anonymous Classrooms GET даёт 401.
- CLI Npgsql напечатал предупреждение об отсутствующей `libgssapi_krb5.so.2`; оно не помешало
  парольному подключению, миграции, повторной миграции или health/smoke. Образ не менялся ради
  необязательной Kerberos-библиотеки.

Актуальный адрес: `http://localhost:8080/classrooms` (также `127.0.0.1:8080/classrooms`).
Пользователю достаточно обновить страницу; при необходимости выполнить жёсткое обновление.
Вход рабочей identity владельца, review/приёмка 3.1 и Production остаются Not Verified.
Статусы §10 «основной Compose/БД не изменялись» описывают первоначальную итерацию до этого
отдельного обращения; обновление основного Development окружения теперь проверено.
Изменения исходного кода/зависимостей, commit/push и Stage 3.2 не выполнялись.


## Публикация Stage 3.1 — разрешение владельца

22.10.2026 владелец подтвердил проверку создания пользователя, получил архив
`~/Documents/schoolcrm-stage-3.1-review.zip` и отдельно поручил создать коммит
`feat: add classroom management` и опубликовать его в `kartavy4/school-crm`, ветка `main`.
Это прямое разрешение на commit/push текущего результата. Независимый Code Review и окончательная
приёмка всего Stage 3.1 ещё ожидаются; разрешение публикации их не заменяет. Stage 3.2 не начат.
Предыдущие строки об отсутствии commit/push относятся к моменту исходных отчётов.


## 12. Stage 3.2 — Equipment Management, 22.10.2026 (исторический отчёт)

**Implemented / Pending Independent Code Review.** Технические проверки выполнены; независимый
review и приёмка владельцем ещё ожидаются. Stage 3.1 принят владельцем согласно заданию 3.2:
review без блокирующих замечаний, ручная проверка и Git-операции подтверждены. При старте:
чистый `main`, HEAD `bc088af2f3d14d52f72a8702ed1bf9e6b174496b`, тот же локальный `origin/main`.
Удалённый сервер заново не опрашивался. Статусные строки предыдущих отчётов — исторические.

### Реализация и архитектура

- Domain Equipment: Id, Name, Manufacturer, Model, Type, SerialNumber, InventoryNumber, IpAddress,
  MacAddress, nullable ClassroomId, LocationDescription, Status, Notes, CreatedAt, UpdatedAt.
  Закрытые setters, Create/Update, валидация до изменения, UTC, no-op сохраняет UpdatedAt.
- 8 типов: Printer/Switch/Computer/Scanner/Projector/Router/AccessPoint/Other; 4 статуса:
  Active/Repair/Reserve/Retired. Domain использует enums; явные Application DTO передают
  канонические строки, включая регистр, и отклоняют числа/неизвестные/отсутствующие значения.
  Один EquipmentRequest для POST/PUT — явный allowlist 12 редактируемых полей.
- Trim; optional blank → null. Лимиты Name 200, Manufacturer 120, Model 200, Serial/Inventory 100,
  IP 45, MAC 17, Location 200, Notes 2000. Однострочные поля отклоняют controls; Notes допускает
  CR/LF/TAB, остальные controls/NUL запрещены. Номера остаются строками с ведущими нулями.
- IP необязателен для любого типа, проверяется IPAddress.TryParse и нормализуется ToString.
  IPv4 — четыре десятичных октета без ведущих нулей (нет неоднозначной octal-записи); IPv6 поддерживается; порты, скобки и zone id не принимаются.
  MAC — шесть hex-пар с одинаковым разделителем ':' или '-', хранится uppercase с ':'.
  IP/serial/inventory не уникальны. Сетевых запросов, ping/SNMP/сканирования нет.
- Один AppDbContext; отдельный EquipmentConfiguration. Аддитивная миграция
  `20261022095243_Equipment` создаёт только Equipment, varchar limits, UTC timestamptz,
  checks Name/Type/Status, индексы ClassroomId и (CreatedAt, Id), FK на существующие Classrooms
  с ON DELETE RESTRICT. Старые миграции не менялись. Snapshot соответствует модели.
- Application DTO/list item/page/query/result/IEquipmentService; Infrastructure выполняет async EF,
  AsNoTracking, DTO-проекции, LEFT JOIN кабинета без N+1, серверную пагинацию 1/20, page 1–1000000,
  pageSize 1–100, фиксированную сортировку CreatedAt→Id. Detail возвращает текущий номер/название
  кабинета. После save возвращаются persisted значения с точностью PostgreSQL.
- GET list/detail, POST 201 + Location, PUT 200, DELETE 204 на /api/equipment. Invalid UUID/поля →
  400, отсутствующая запись → 404. Кабинет проверяется заранее и FK повторно защищает гонку:
  только конкретный classroom-FK при save переводится в поле ClassroomId/400. Конкурентное
  исчезновение записи/блокировка DELETE связанными данными → 409; произвольные ошибки БД →
  безопасный 500. SaveChanges атомарен. Дополнительных транзакционных абстракций нет.
- DELETE физически удаляет ошибочную запись, не затрагивая кабинет. При будущих входящих FK
  связанные данные блокируют удаление; это проверено тестовой FK-таблицей, бизнес-таблицы будущих
  этапов не добавлены. Для обычного списания используется Retired, а не удаление.
- React /equipment: таблица, серверные страницы, loading/empty/error/retry, карточка Drawer,
  сгруппированная Ant Form для create/edit, отдельное подтверждение удаления с предупреждением
  о Retired. Редактирование загружает свежий detail; ошибки сохраняют ввод. Карточка переиспользует
  прежний ClassroomDetailsDrawer для просмотра кабинета. HTML в Notes показывается текстом.
- Выбор кабинета переиспользует Classrooms API/hooks: search 350 мс, страницы по 20, Назад/Далее,
  снятие привязки, актуальная подпись выбранного кабинета. Полный справочник не загружается.
- Query keys equipment/list/params и equipment/detail/id; create инвалидирует список, update —
  список/detail, delete удаляет detail и инвалидирует список. Синхронный guard двойного submit,
  без mutation retry/polling/optimistic updates. AbortSignal для GET/mutations; logout отменяет
  запросы и очищает прежний private cache; поздний успех проверяет текущую identity.
- Небольшое сопутствующее исправление styles.css ограничивает ширину меню пользователя на узком
  Header: длинное вымышленное имя и две роли ранее расширяли страницу до 333 px. После исправления
  документ и viewport равны 320 px. Новых зависимостей/major upgrades нет.

### Безопасность

Чтение — авторизованные сотрудники, изменения — только прежняя Admin policy, включая Admin+Teacher.
Teacher/Manager/Teacher+Manager получают 403 на POST/PUT/DELETE. Анонимные запросы → 401.
Все mutations используют прежний CsrfValidationFilter и свежий identity-bound CSRF из React.
Equipment включён в no-store и Production HTTPS middleware. Сохранены MustChangePassword,
SecurityStamp/IsActive validation, cookies, KnownProxies, Data Protection, login/logout/lockout.
Обычный 403 не завершает сессию; специальный password_change_required перепроверяет /me.

### Фактически выполненные проверки

| Команда / проверка | Результат |
|---|---|
| `dotnet restore backend/SchoolCRM.slnx --locked-mode` | Passed |
| `dotnet tool restore`; `dotnet ef migrations add Equipment --project backend/src/SchoolCRM.Infrastructure` с фиктивным design-time подключением | Passed, рабочая БД не использовалась при генерации |
| `dotnet build backend/SchoolCRM.slnx --no-restore` | Passed, 0 ошибок/предупреждений |
| `dotnet test backend/tests/SchoolCRM.UnitTests --no-restore` | **88 passed, 0 failed/skipped** |
| `node scripts/test-backend.mjs` | **88 unit + 82 integration passed, 0 failed/skipped**, Release/Docker, настоящая disposable PostgreSQL |
| Upgrade с 3.1, повтор, HasPendingModelChanges, снимки всех семи Identity-таблиц и Classrooms | Passed на изолированной PostgreSQL |
| DB checks enum/name, строковое хранение, FK/RESTRICT, FK-гонка после precheck, DELETE с входящим FK, безопасный 500 | Passed |
| Все 5 endpoints: матрица ролей, malformed JSON/UUID, validation, mass assignment, пагинация с одинаковыми датами | Passed |
| CSRF отсутствующий/неверный/чужой identity/анонимный на всех 3 mutations; required password change, disabled/revoked cookies/logout | Passed |
| `cd frontend && npm ci` | Passed, lockfile сохранён; прежний fsevents warning |
| `npm run typecheck`; `npm test` | Passed, **163 frontend tests, 0 failed/skipped**: 114 прежних + 49 новых |
| `npm run build`; `npm audit` | Passed, 0 vulnerabilities; прежний chunk warning (~1264 kB / 399 kB gzip) |
| `docker compose config --quiet`; `docker compose build` | Passed |
| `node scripts/auth-browser-environment.mjs` | Отдельные tmpfs PostgreSQL/key ring, API/Caddy healthy |
| `SCHOOLCRM_URL=http://localhost:18080 node scripts/smoke.mjs` | Passed: health/auth/Users/Classrooms/Equipment401/CSRF/OpenAPI/SPA/assets |
| `SCHOOLCRM_URL=http://localhost:18080 SCHOOLCRM_TEST_CREDENTIALS=<fixture/credentials.json> node scripts/smoke-equipment.mjs` | Passed: CRUD/Repair/Retired/CSRF/validation/роли/required change/logout/OpenAPI |
| Та же fixture + `node scripts/smoke-classrooms.mjs` | Passed, регрессия принятого API кабинетов |
| Настоящий браузер через Caddy | Admin+Teacher login/create Printer/model/IPv4/MAC/Classroom/detail→Classroom/edit IP/Repair/Retired/cancel-delete/delete; Switch без IP/MAC/Classroom; logout; Teacher/Manager/Teacher+Manager read-only, Manager reload |
| Responsive 320×760 / 1280×800 | Passed, список/форма/карточка; после исправления длинного имени scrollWidth=clientWidth |
| Основной localhost:8080: backup, явная миграция дважды, неизменность 8 старых таблиц, health/HTTP/OpenAPI/сверка JS+CSS с dist | Passed, подробнее ниже |
| Browser console / API logs | 0 console errors; известные вымышленные пароли fixture в API logs не найдены |
| `git diff --check` | Passed |

Первые сборки выявили ошибки имён namespace/import при добавлении модуля; исправлены до проверок.
Первый DB-прогон: 87 unit passed, 81/82 integration passed; прежний test ждал ровно 3 migrations.
Ожидание актуализировано до 4. Первый frontend-прогон: 47/48 новых tests passed; исправлен
селектор меню пользователя в logout test. При одном повторном прогоне одновременно с backend-проверкой прежний Users pagination test
превысил 5-секундный таймаут; повторный полный frontend-прогон после завершения backend прошёл
без изменения теста или таймаута. Финальные полные прогоны успешны. Первоначальные
ошибки не выдаются за Passed. Browser проверка дополнительно обнаружила и подтвердила исправление
узкого Header для длинного имени. Зависимости и auth-архитектура не менялись.

### Основное Development окружение

Применён прежний безопасный workflow: API кратковременно остановлен, БД не останавливалась
и не пересоздавалась. До миграции проверены ровно три принятые migrations. Создана резервная копия
`~/.local/share/schoolcrm/backups/20261022152018-before-equipment-OepfcL/schoolcrm.dump`
(каталог 0700, файл 0600), проверенная `pg_restore --list`. Содержимое пользователей и секреты
не выводились. Backup остаётся вне репозитория; полный restore этого backup отдельно не выполнялся.

`docker compose run --rm --no-deps schoolcrm-api --migrate-database` применил только
`20261022095243_Equipment`; повтор не изменил схему. Сравнение count + отсортированных JSONB
отпечатков до/после обоих запусков подтвердило полную неизменность всех семи Identity-таблиц
и Classrooms, включая пароли, stamps, роли и связи. В рабочую Equipment не добавлялись тестовые
записи, исходные пользователи/кабинеты не менялись. Volumes БД/Data Protection сохранены.
`docker compose up -d --no-deps --wait schoolcrm-api schoolcrm-web` обновил API/Caddy.
Все три сервиса healthy. Основной URL: http://localhost:8080/equipment. HTTP smoke passed,
Caddy отдаёт текущие JS/CSS (проверены SHA256), OpenAPI содержит ровно 5 Equipment operations
и EquipmentRequest только с 12 согласованными полями. Рабочая identity владельца не использовалась.

Временные контейнеры/сети/tmpfs и реквизиты fixture удалены после проверки; browser tab закрыт,
viewport override снят. Защищённый backup основной БД сохранён.

### Ограничения / следующий шаг

- Ожидаются независимый Code Review и ручная приёмка владельцем Stage 3.2.
- Одновременное редактирование использует last-write-wins, как Classrooms; версии записи нет.
  409 обрабатывается, но не является гарантированным обнаружением всех одновременных edits.
- После потери ответа mutation результат неизвестен: проверить список/карточку перед повтором.
  Abort не отменяет уже принятую сервером операцию; автоматических retries нет.
- Production HTTPS/Caddy/сертификаты/KnownProxies/firewall, full backup restore и эксплуатация
  в школьной сети не проверены этой итерацией. Production HTTP rejection проверен интеграционно.
- Vite chunk/fsevents warnings сохранены. Расширенный поиск/фильтры/пользовательская сортировка
  Stage 3.3, история обслуживания Stage 3.4, Tickets/Tasks/мониторинг не реализованы.
- Следующее действие — независимый review, checklist README, решение владельца. Stage 3.3
  Equipment Search не начинать автоматически.

### Изменённые файлы и Git

Ветка `main`, HEAD `bc088af2f3d14d52f72a8702ed1bf9e6b174496b` сохранён. Только изменения Stage 3.2;
Git status: 14 modified + 26 untracked файлов; новые файлы не добавлялись в index. Commit/push/reset/clean/rebase не выполнялись.
AGENTS.md и REQUIREMENTS.md не изменены; ARCHITECTURE уточнён минимально по реализованным решениям.
Предлагаемый будущий commit: `feat: add equipment management`.

```text
ARCHITECTURE.md
CHATGPT_HANDOFF.md
NEXT_STEPS.md
PROJECT_STATE.md
README.md
ROADMAP.md
backend/src/SchoolCRM.Api/Equipment/EquipmentEndpoints.cs
backend/src/SchoolCRM.Api/Program.cs
backend/src/SchoolCRM.Application/Equipment/EquipmentContracts.cs
backend/src/SchoolCRM.Domain/Equipment/Equipment.cs
backend/src/SchoolCRM.Domain/Equipment/EquipmentStatus.cs
backend/src/SchoolCRM.Domain/Equipment/EquipmentType.cs
backend/src/SchoolCRM.Infrastructure/DependencyInjection.cs
backend/src/SchoolCRM.Infrastructure/Equipment/EquipmentService.cs
backend/src/SchoolCRM.Infrastructure/Persistence/AppDbContext.cs
backend/src/SchoolCRM.Infrastructure/Persistence/Configurations/EquipmentConfiguration.cs
backend/src/SchoolCRM.Infrastructure/Persistence/Migrations/20261022095243_Equipment.Designer.cs
backend/src/SchoolCRM.Infrastructure/Persistence/Migrations/20261022095243_Equipment.cs
backend/src/SchoolCRM.Infrastructure/Persistence/Migrations/AppDbContextModelSnapshot.cs
backend/tests/SchoolCRM.IntegrationTests/EquipmentEndpointTests.cs
backend/tests/SchoolCRM.IntegrationTests/UserManagementEndpointTests.cs
backend/tests/SchoolCRM.UnitTests/EquipmentTests.cs
frontend/src/app/router/AppRouter.tsx
frontend/src/features/equipment/api/equipment.test.ts
frontend/src/features/equipment/api/equipment.ts
frontend/src/features/equipment/api/errors.ts
frontend/src/features/equipment/components/ClassroomPicker.tsx
frontend/src/features/equipment/components/Equipment.test.tsx
frontend/src/features/equipment/components/EquipmentDeleteDialog.tsx
frontend/src/features/equipment/components/EquipmentDetailsDrawer.tsx
frontend/src/features/equipment/components/EquipmentFormDialog.tsx
frontend/src/features/equipment/components/EquipmentPage.tsx
frontend/src/features/equipment/components/EquipmentStatusTag.tsx
frontend/src/features/equipment/components/validation.ts
frontend/src/features/equipment/hooks/useEquipment.ts
frontend/src/features/equipment/types.ts
frontend/src/styles.css
frontend/src/test/equipmentServer.ts
scripts/smoke-equipment.mjs
scripts/smoke.mjs
```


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


## 13. Stage 3.3 — Equipment Search & Filtering, 23.10.2026 (исторический отчёт)

**Implemented / Pending Independent Code Review.** Владелец ещё не принял Stage 3.3.
В задании подтверждено принятие 3.2; прежние статусы ожидания в §12 и разделе публикации — история.
Начальное дерево чистое, ветка `main`, HEAD `40992da5a14e446ac08caf3c59231a01a5d700a3`.
Локальный origin/main совпадал. `git ls-remote origin refs/heads/main` не смог получить Git credentials;
затем GitHub connector compare `40992da…main` подтвердил identical, ahead/behind 0: Stage 3.2 опубликован.

### Backend / PostgreSQL

- Расширен только GET `/api/equipment`: page/pageSize/search/type/status/classroomId/withoutClassroom/
  sortBy/sortDirection. Старый запрос page=1&pageSize=20 сохраняет поведение. Domain, CRUD,
  DbContext, схема, enums, migrations/snapshot, auth и зависимости не изменены.
- Application EquipmentListQuery валидирует канонические enum names, search после Trim до 200,
  controls, UUID != empty, boolean, конфликт classroomId + withoutClassroom=true и allowlist sort.
  ClassroomId/WithoutClassroom в query DTO принимают сырой string, чтобы malformed UUID/boolean
  возвращали ValidationProblem с полем, а не стандартную ошибку Minimal API binding. После Validate
  используются ClassroomKey (Guid?) / OnlyWithoutClassroom (bool); frontend отправляет UUID/boolean.
  page/pageSize остаются int с прежними ограничениями 1–1000000 / 1–100.
- Общий поиск: Name OR Manufacturer OR Model OR IpAddress OR SerialNumber OR InventoryNumber.
  Частичный PostgreSQL ILIKE, регистр/кириллица по locale БД, NULL-safe. Шаблон параметризован;
  сначала экранируются обратный слеш, затем % и _, явно указан ESCAPE '\'. Ввод не становится SQL
  или wildcard; ведущие нули и исходные значения не меняются.
- Type AND Status AND ClassroomId/withoutClassroom AND search. Неизвестный UUID кабинета возвращает
  пустую страницу. Исходный IQueryable AsNoTracking → filters → CountAsync → LEFT JOIN Classroom →
  OrderBy → Id asc → Skip/Take → DTO → ToListAsync; CancellationToken сохранён. Count без лишнего join.
  Один count + одна страница, нет N+1/выгрузки таблицы в память.
- SortBy: createdAt/name/manufacturer/model/type/status/classroomNumber/inventoryNumber; asc/desc.
  По умолчанию CreatedAt asc, Id asc. NULL всегда в конце, Id всегда asc при равных ключах.
  Type/Status сортируются по хранимым английским строкам; номер кабинета лексически, без integer.
  В list DTO аддитивно добавлены IpAddress и SerialNumber, response envelope и POST/PUT не менялись.
- В fixture проверен фактический EF SQL: ILIKE с параметрами и ESCAPE, LEFT JOIN, ORDER BY, LIMIT/OFFSET,
  проекция только полей списка. EXPLAIN (ANALYZE, BUFFERS) этого SQL через PREPARE на 25 вымышленных
  устройствах: Seq Scan Equipment (24 filtered out) → PK_Classrooms index join → Sort → Limit;
  execution 0.328 ms, planning 3.143 ms, shared hit 9. Это проверка маленькой fixture, не нагрузочный
  benchmark. B-tree ClassroomId и (CreatedAt,Id) сохранены; substring ILIKE может сканировать таблицу.
  Репрезентативная нагрузка Not Verified; оснований добавлять индексы/pg_trgm/migration нет.

### React / безопасность

- Существующая `/equipment`: общий input (debounce 350 ms, Trim), Type/Status Select,
  bounded searchable ClassroomPicker (20/страница) с «Все кабинеты» / конкретным / «Без кабинета»,
  восемь полей сортировки и направление. Форма Equipment использует прежнее поведение picker.
- Фильтры объединяются и сохраняются при поиске/смене страниц; изменения условий сбрасывают page=1,
  сохраняют pageSize. Reset очищает все условия и sort, сохраняет pageSize. Опустевшая последняя
  страница корректируется прежним механизмом. IP/serial видны в таблице, прокрутка внутри таблицы.
- Различаются empty registry/no matches, есть loading/error/retry и безопасное сообщение 400 для поиска.
  Все параметры входят в прежний equipmentKeys.list(params); AbortSignal + Query изолируют поздние
  ответы. Прежняя invalidation equipment после mutation обновляет отфильтрованные списки/detail.
  Нет polling, optimistic updates или automatic mutation retry; logout/смена identity очищают cache.
- Cookie auth, Admin-only mutations, CSRF, IsActive/SecurityStamp, MustChangePassword, no-store и
  Production HTTPS сохранены. Anonymous 401; Teacher/Manager/Teacher+Manager читают, mutations 403.

### Фактически выполненные проверки

| Команда / проверка | Passed | Failed | Skipped |
|---|---:|---:|---:|
| `dotnet restore backend/SchoolCRM.slnx --locked-mode` | успешно | 0 | 0 |
| `dotnet build backend/SchoolCRM.slnx --no-restore` (финальный) | 0 warnings / errors | 0 | 0 |
| `dotnet test backend/tests/SchoolCRM.UnitTests --no-build` | 96 | 0 | 0 |
| `node scripts/test-backend.mjs` — unit, Release/Docker | 96 | 0 | 0 |
| тот же harness — настоящая disposable PostgreSQL integration | 86 | 0 | 0 |
| `cd frontend && npm ci` | успешно, lockfile сохранён | 0 | 0 |
| `npm --prefix frontend run typecheck` | успешно | 0 | 0 |
| `npm --prefix frontend test` | 177 | 0 | 0 |
| `npm --prefix frontend run build` | успешно | 0 | 0 |
| `npm --prefix frontend audit` | 0 vulnerabilities | 0 | 0 |
| `docker compose config --quiet`; `docker compose build` | успешно | 0 | 0 |
| `node scripts/auth-browser-environment.mjs` | tmpfs DB/keys + API/Caddy healthy | 0 | 0 |
| `SCHOOLCRM_URL=http://localhost:18080 node scripts/smoke.mjs` | успешно | 0 | 0 |
| fixture credentials + `SCHOOLCRM_SEED_BROWSER=true node scripts/smoke-equipment.mjs` | успешно, CRUD/search/filter/sort/CSRF/RBAC/OpenAPI/pages | 0 | 0 |
| fixture credentials + `node scripts/smoke-classrooms.mjs` (финальный) | успешно | 0 | 0 |
| настоящий браузер через fixture Caddy | Admin и 3 read-only роли, подробнее ниже | 0 | 0 |
| основной Development: health/HTTP/assets/data preservation | успешно | 0 | 0 |
| `git diff --check` | успешно | 0 | 0 |

Добавлены 8 unit cases и 4 PostgreSQL cases с группами сценариев; прежняя security matrix расширена
поисковыми URL. Frontend: 13 новых UI/query cases + 1 API case, весь прежний набор сохранён.
Проверены six-field search/case/Cyrillic/NULL/leading zeros/literal %/_/\/injection text; AND filters,
validation, filtered totals/pages, все 8 сортировок в обоих направлениях, NULL last и Id ties.
Frontend проверяет debounce/abort/late response, filters/lookup/sort/reset/pageSize, no matches,
400/401/403/retry, изменение Printer→Switch и возврат с опустевшей последней страницы.

Первый DB-прогон: 96 unit passed, 77 integration passed / 9 failed — EF не переводил доступ к
свойствам промежуточного positional record в ORDER BY. Исправлено MemberInit-проекцией private
ListRow; финальный полный прогон 86/86. Первые новые UI-прогоны 8/13, затем 10/13: исправлены
тестовые selectors Ant Design и сброс fake timers после async query. Финальный полный 177/177.
Первый вызов npm typecheck из корня дал ENOENT package.json; выполнен успешно из frontend.
Первый smoke-classrooms сразу после других auth smoke получил 429 (общий штатный rate limiter);
повтор после окна прошёл полностью, лимит не изменялся. Эти попытки не выдаются за Passed.
Прежние npm fsevents install-scripts и Vite chunk warnings сохранены (JS 1267.69 kB / gzip 399.70 kB).

Browser smoke: Admin login; поиск IP 192.0.2.103, модели SwitchModel, inventory INV-002,
manufacturer kyocera; search+Printer+Active+Classroom; detail; изменение статуса на Repair удалило
строку из Active; reset; Name desc и вторая страница (5 из 25). 320×760 и 1280×800:
scrollWidth=clientWidth, фильтры доступны, таблица прокручивается внутри. Teacher/Manager/
Teacher+Manager: поиск, отсутствие add/edit, reload сохраняет сессию, logout возвращает login.
Browser error logs: 0. Все известные пароли fixture отсутствовали в API logs при проверке.
Screenshots сохранены вне Git в каталоге визуализаций чата. Вкладка закрыта, viewport override снят.

### Основной Development

После успешных проверок выполнен `docker compose up -d --no-deps --wait schoolcrm-api schoolcrm-web`.
PostgreSQL container не пересоздавался. Агрегированные отпечатки всех семи Identity-таблиц,
Classrooms, Equipment и __EFMigrationsHistory до/после совпали; содержимое не выводилось.
Database/Data Protection volumes сохранены, migrations не запускались. Три сервиса healthy;
`SCHOOLCRM_URL=http://localhost:8080 node scripts/smoke.mjs` passed; SHA256 обслуживаемых JS/CSS
совпадают с frontend/dist, OpenAPI показывает ровно 9 параметров списка. Основной адрес:
http://localhost:8080/equipment (обновить ранее открытую вкладку). Рабочая identity не использовалась.

### Ограничения / следующее действие

Независимый review и приёмка владельцем Stage 3.3 ещё ожидаются. Production HTTPS/Caddy/certificates/
firewall, школьная сеть, representative load и полный restore backup — Not Verified. Production HTTP
rejection проверен интеграционно; это не проверка реального TLS deployment. Last-write-wins и
неопределённость результата при потере mutation response остаются прежними. Offset pagination
детерминирована для неизменных данных; concurrent inserts/updates не дают snapshot между страницами.
Stage 3.4 Maintenance History не начат. Следующий шаг — независимый Code Review и checklist README.

### Файлы / Git

Ветка `main`, исходный и итоговый HEAD `40992da5a14e446ac08caf3c59231a01a5d700a3`.
Итог — 18 modified + 4 untracked файла (включая документацию); index не изменялся.
Commit/push/reset/clean не выполнялись. Предлагаемый commit владельцу после review:
`feat: add equipment search and filtering`.

```text
CHATGPT_HANDOFF.md
NEXT_STEPS.md
PROJECT_STATE.md
README.md
ROADMAP.md
backend/src/SchoolCRM.Api/Equipment/EquipmentEndpoints.cs
backend/src/SchoolCRM.Application/Equipment/EquipmentContracts.cs
backend/src/SchoolCRM.Infrastructure/Equipment/EquipmentService.cs
backend/tests/SchoolCRM.IntegrationTests/EquipmentEndpointTests.cs
backend/tests/SchoolCRM.IntegrationTests/EquipmentSearchTests.cs (new)
backend/tests/SchoolCRM.UnitTests/EquipmentListQueryTests.cs (new)
frontend/src/features/equipment/api/equipment.test.ts
frontend/src/features/equipment/api/errors.ts
frontend/src/features/equipment/components/ClassroomPicker.tsx
frontend/src/features/equipment/components/Equipment.test.tsx
frontend/src/features/equipment/components/EquipmentFilters.tsx (new)
frontend/src/features/equipment/components/EquipmentPage.tsx
frontend/src/features/equipment/components/EquipmentSearch.test.tsx (new)
frontend/src/features/equipment/types.ts
frontend/src/styles.css
frontend/src/test/equipmentServer.ts
scripts/smoke-equipment.mjs
```

AGENTS.md, REQUIREMENTS.md, ARCHITECTURE.md, Domain, migrations/snapshot и lockfiles не изменены.
Исторические строки Stage 3.2 в ARCHITECTURE не актуализировались: нового архитектурного решения нет;
актуальный статус — этот раздел. Временные fixture containers/networks/tmpfs/credentials удалены
после smoke; основной Compose продолжает работать.


## 14. Stage 3.4 — Equipment Maintenance History, 23.10.2026

**Implemented / Pending Independent Code Review.** Реализован только Stage 3.4; приёмку выполняет
владелец после независимого review. Stage 3 целиком пока не принят. Stage 4.1 не начат.
Исходное дерево чистое, ветка `main`, HEAD `0cd44b55f69b2ec3009b1da336f4a5ddae9b3efa`.
Stage 3.3 Completed / Accepted по новому заданию: статический review без блокирующих ошибок,
готовность и Git commit подтверждены владельцем. GitHub connector compare HEAD→main = identical,
ahead/behind 0: commit опубликован. Прежние статусы ожидания в §13 — исходный исторический отчёт.

### Domain / Application / Persistence

EquipmentMaintenanceRecord: Id, EquipmentId, PerformedOn (DateOnly), Description, CreatedByUserId,
CreatedAt (UTC DateTime). Private setters/Create, без методов update/delete и зависимостей EF/Identity.
Проверки непустых UUID/даты, Trim, обязательное описание 1–2000; CR/LF/TAB допустимы, остальные
controls/NUL запрещены. Нет произвольного ограничения давности, типов обслуживания/исполнителей/
стоимости/планировщика. Existing Equipment Domain и её POST/PUT контракт сохранены.

CreateMaintenanceRecordRequest принимает только nullable performedOn/description. EquipmentId
берётся из route, author — ClaimTypes.NameIdentifier текущей Identity-сессии, CreatedAt — сервер.
Response: id/equipmentId/performedOn/description/createdByDisplayName/createdAt. Автор регистрации
не обозначается исполнителем; лишние поля JSON не присваиваются сущности. Identity secrets не выдаются.
Имена авторов получаются JOIN-проекцией, без N+1; изменение DisplayName обновляет подпись.

Один AppDbContext/DbSet/configuration. Аддитивная migration
`20261023065739_EquipmentMaintenanceHistory` создаёт только EquipmentMaintenanceRecords,
required fields, varchar(2000), date/timestamptz, check против blank Description, PK и два индекса:
CreatedByUserId и (EquipmentId ASC, PerformedOn DESC, CreatedAt DESC, Id DESC).
FK на Equipment и AspNetUsers — RESTRICT; cascade нет. Старые migrations не менялись,
HasPendingModelChanges=false проверен на настоящей PostgreSQL. Existing data сохранены.

### API / безопасность / удаление

Только GET/POST `/api/equipment/{equipmentId}/maintenance`, без корневого Maintenance API
и без PUT/PATCH/DELETE. Чтение всем авторизованным сотрудникам; добавление только существующая
Admin policy, включая Admin+Teacher. Teacher/Manager/Teacher+Manager POST403, anonymous401.
POST использует прежний CsrfValidationFilter. Проверены missing/invalid/foreign-session CSRF,
MustChangePassword, disabled/revoked cookies/logout, no-store и Production HTTPS rejection.
Authentication/roles/KnownProxies/Data Protection не изменены.

GET возвращает `{items,page,pageSize,totalCount}`, default 1/20, page 1–1000000, size 1–100,
PerformedOn DESC → CreatedAt DESC → Id DESC. Existence/Count/DTO JOIN/Skip/Take выполняются в БД,
AsNoTracking/CancellationToken; сервисный список делает ровно 3 запроса независимо от размера страницы.
Missing Equipment → 404; existing empty → 200. POST → 201 persisted DTO без ложного Location.
UUID/поля/pagination/DateOnly JSON validation → 400; ожидаемые Equipment/author FK-гонки → 409;
произвольные DbUpdateException остаются безопасным 500. Одна SaveChanges атомарна.
Создание истории не меняет Status или UpdatedAt самого Equipment.

Удаление Equipment с историей блокирует PostgreSQL FK. Существующий DELETE точечно различает
этот constraint: 409 + `code=equipment_maintenance_exists`, UI объясняет использование Retired.
И устройство, и все записи, и статус остаются неизменными; без истории DELETE по-прежнему 204.
Другой входящий FK даёт прежний общий конфликт без ложного указания конкретной причины.
Проверены retirement/name/classroom edits, rename/disable автора и сохранность истории.
Users API по-прежнему защищает Admin от изменения: в тесте rename/disable автор заранее переведён
в Teacher внутри изолированной fixture; правила Users не ослаблены.
Параллельные append сохраняют обе записи, конкурентные create/delete не создают orphan records.
Проверены обе детерминированные границы precheck/save и настоящий параллельный HTTP-сценарий.

### React

EquipmentDetailsDrawer дополнен секцией после характеристик. Ant Form Modal только Admin:
DatePicker DD.MM.YYYY → format('YYYY-MM-DD'), без JavaScript Date для даты работы;
TextArea с валидацией, без дополнительных полей. CreatedAt отображается в локальном поясе браузера.
Описания — React text/pre-wrap, без HTML-интерпретации. Автор/время/дата видны всем читателям.
Loading/empty/error/retry, server pagination/total, корректировка пустой последней страницы,
после POST выбор страницы 1 и invalidation только maintenance конкретного Equipment.
Старая история не выдаётся за историю другого устройства; query key включает id/page/pageSize.

Переиспользованы Axios/CSRF/access error handling/private query cleanup. GET/mutation AbortSignal,
retry:false/polling:false, sync double-submit guard, проверка identity перед success, abort при unmount.
400/404/сеть сохраняют draft; неопределённый ответ предлагает обновить историю до повтора POST.
Обычный 403 не завершает сессию, special password_change_required перепроверяет /me, 401 очищает cache.
Logout/смена identity удаляют прежние формы/историю, поздний ответ не вызывает success.
Vitest maxWorkers=2 удерживает потребление памяти Ant Design/jsdom suites в разумных пределах;
сами таймауты не увеличивались. Зависимости/lockfiles не изменены.

### Финальные фактически выполненные проверки

| Команда / проверка | Passed | Failed | Skipped |
|---|---:|---:|---:|
| `dotnet restore backend/SchoolCRM.slnx --locked-mode` | успешно | 0 | 0 |
| `dotnet tool restore`; EF migration generation с design-only подключением | успешно | 0 | 0 |
| `dotnet build backend/SchoolCRM.slnx --no-restore` | 0 warnings / errors | 0 | 0 |
| `dotnet test backend/tests/SchoolCRM.UnitTests --no-build` | 111 | 0 | 0 |
| `node scripts/test-backend.mjs` — Release/Docker unit | 111 | 0 | 0 |
| тот же harness — реальная disposable PostgreSQL integration | 102 | 0 | 0 |
| Migration upgrade/repeat/snapshot/старые данные/FK/RESTRICT/check/types/index | успешно | 0 | 0 |
| `cd frontend && npm ci` | успешно, lockfile сохранён | 0 | 0 |
| `npm --prefix frontend run typecheck` | успешно | 0 | 0 |
| `npm --prefix frontend test` (финальный, maxWorkers=2 в config) | 202 | 0 | 0 |
| `npm --prefix frontend run build`; `npm --prefix frontend audit` | успешно, 0 vulnerabilities | 0 | 0 |
| `docker compose config --quiet`; `docker compose build` | успешно | 0 | 0 |
| прежний `auth-browser-environment.mjs` | tmpfs DB/keys, API/Caddy healthy | 0 | 0 |
| fixture `smoke.mjs` + расширенный `smoke-equipment.mjs` | успешно, Maintenance/CRUD/search/security/OpenAPI | 0 | 0 |
| fixture `smoke-classrooms.mjs` | успешно, полная регрессия | 0 | 0 |
| настоящий браузер, Admin/Teacher/Manager | успешно, подробнее ниже | 0 | 0 |
| основной Development: backup/migrate/repeat/fingerprints/health/assets | успешно | 0 | 0 |
| `git diff --check` | успешно | 0 | 0 |

Новые 15 unit, 16 PostgreSQL и 25 frontend cases добавлены к прежним наборам. Не запускался
хостовый integration suite без DB с skipped-тестами: DB-проверка выполнена полным Docker harness.
Первый typecheck обнаружил union Dayjs/Dayjs[] у DatePickerProps; тип сужен для одиночной даты.
Первый новый UI-прогон: 14/25 passed, 11 failed из-за одинакового synthetic title id Ant Design
у вложенных Drawer/Modal в Vitest; исправлены тестовые selectors, production accessibility не менялась.
Следующий новый набор 25/25. Первые два полных default-parallel frontend прогона: 195 passed /7
5-секундных timeouts в прежних и новых тяжёлых suites. Полный bounded run202/202;
maxWorkers=2 закреплён, затем обычный npm test202/202. Таймауты не ослаблены. Первые backend build
warnings EF1002 касались фиксированных SQL identifiers только в constraint tests; явные allowlist
SQL variables устранили warnings. Финальный build/harness — 0 warnings, все passed.
Первоначальные неуспешные попытки не считаются Passed. Прежние fsevents install-scripts и
Vite chunk warnings сохранены: JS 1384.32kB / gzip 435.27kB; новых зависимостей нет.

Browser smoke через Caddy и реальную fixture PostgreSQL: Admin+Teacher login, создание принтера,
пустая история, обязательные поля, запись 23.10.2026 и историческая 01.02.2020, порядок/автор/время/
plain HTML/переносы, reload, DELETE409 с объяснением, Retired и сохранность обеих записей.
Teacher/Manager читают те же записи без кнопки добавления; переключение на другое устройство
показывает независимую историю. Manager reload сохраняет сессию; logout/reload возвращают login.
320×760 и 1280×800: история/форма доступны, document.scrollWidth=clientWidth, прокрутка внутри Drawer.
0 browser error logs. Финальный CSS с min-height32 кнопок перепроверен на обоих размерах.
Скриншоты сохранены вне Git в каталоге визуализаций чата. Известные вымышленные пароли fixture
и полные браузерные описания работ отсутствуют в API logs. POST403 Teacher+Manager дополнительно
проверен реальным HTTP и integration/component tests.

Временные контейнеры/сети/tmpfs/credentials fixture удалены после проверок. Browser tab закрыт,
viewport override сброшен. Основное Development окружение продолжает работать.

### Основной Development

Проверены ровно четыре прежние migrations. API кратковременно остановлен; DB container не
останавливался и не пересоздавался. Создан `pg_dump -Fc`:
`~/.local/share/schoolcrm/backups/20261023-121815-before-maintenance-_w_p99n5/schoolcrm.dump`
(каталог 0700, файл 0600), проверен `pg_restore --list`. Backup/fingerprints/CLI logs вне Git;
содержимое пользователей, хеши паролей и секреты не выводились в инструменты или отчёт.

`docker compose run --rm --no-deps schoolcrm-api --migrate-database` выполнен дважды. После
каждого запуска count + отсортированный JSONB fingerprint всех семи Identity-таблиц, Classrooms
и Equipment совпали с исходными. Старые migration rows сохранены; добавилась только новая.
Новая история пуста: вымышленные записи в основной БД не создавались. Database/Data Protection
volumes сохранены, ID контейнера PostgreSQL тот же. `up -d --no-deps --wait` обновил только API/Caddy.
Три основных сервиса healthy, основной smoke прошёл. SHA256 отдаваемых JS/CSS совпадают с dist.
Основной адрес: http://localhost:8080/equipment — обновить ранее открытую вкладку.

### Ограничения / следующее действие

Независимый Code Review и ручная приёмка Stage 3.4, рабочая identity владельца, Production TLS/
сертификаты/firewall/школьная сеть, representative load и полный restore Development backup —
**Not Verified**. pg_restore --list не заменяет проверку восстановления. Нагрузочный benchmark
не выполнялся; SQL projection/index/ограниченная страница проверены. Offset-страницы не являются
snapshot при concurrent inserts. История append-only только через поддерживаемый API; отдельного
механизма исправления ошибочной записи нет. DisplayName автора текущий, immutable name snapshot нет.
Потерянный ответ POST не даёт exactly-once: обновить историю перед ручным повтором; abort не
гарантирует отмену уже принятой сервером операции. Старое last-write-wins Equipment сохранено.
Следующее действие — независимый review и checklist README. Stage 4.1 IT Tickets только следующий
план ROADMAP, не разрешён автоматически и не начат. Commit/push выполняет владелец после review.

### Файлы / Git

Ветка main, исходный и итоговый HEAD `0cd44b55f69b2ec3009b1da336f4a5ddae9b3efa`.
Итоговый status: 22 modified + 15 untracked, без staged changes.
Индекс не менялся; все изменения ниже относятся только к 3.4. Commit/push/reset/clean не выполнялись.
AGENTS.md/REQUIREMENTS.md, прежние migrations и lockfiles не менялись. Предлагаемый commit:
`feat: add equipment maintenance history`.

Полный список изменённых/новых файлов (37):

```text
ARCHITECTURE.md
CHATGPT_HANDOFF.md
NEXT_STEPS.md
PROJECT_STATE.md
README.md
ROADMAP.md
backend/src/SchoolCRM.Api/Equipment/EquipmentEndpoints.cs
backend/src/SchoolCRM.Api/Equipment/MaintenanceEndpoints.cs
backend/src/SchoolCRM.Application/Equipment/EquipmentContracts.cs
backend/src/SchoolCRM.Application/Equipment/MaintenanceContracts.cs
backend/src/SchoolCRM.Domain/Equipment/EquipmentMaintenanceRecord.cs
backend/src/SchoolCRM.Infrastructure/DependencyInjection.cs
backend/src/SchoolCRM.Infrastructure/Equipment/EquipmentService.cs
backend/src/SchoolCRM.Infrastructure/Equipment/MaintenanceService.cs
backend/src/SchoolCRM.Infrastructure/Persistence/AppDbContext.cs
backend/src/SchoolCRM.Infrastructure/Persistence/Configurations/EquipmentMaintenanceRecordConfiguration.cs
backend/src/SchoolCRM.Infrastructure/Persistence/Migrations/20261023065739_EquipmentMaintenanceHistory.Designer.cs
backend/src/SchoolCRM.Infrastructure/Persistence/Migrations/20261023065739_EquipmentMaintenanceHistory.cs
backend/src/SchoolCRM.Infrastructure/Persistence/Migrations/AppDbContextModelSnapshot.cs
backend/tests/SchoolCRM.IntegrationTests/MaintenanceEndpointTests.cs
backend/tests/SchoolCRM.IntegrationTests/UserManagementEndpointTests.cs
backend/tests/SchoolCRM.UnitTests/MaintenanceRecordTests.cs
frontend/src/features/equipment/api/equipment.ts
frontend/src/features/equipment/api/errors.ts
frontend/src/features/equipment/api/maintenance.test.ts
frontend/src/features/equipment/components/EquipmentDetailsDrawer.tsx
frontend/src/features/equipment/components/EquipmentMaintenanceHistory.tsx
frontend/src/features/equipment/components/Maintenance.test.tsx
frontend/src/features/equipment/components/MaintenanceFormDialog.tsx
frontend/src/features/equipment/hooks/useEquipment.ts
frontend/src/features/equipment/hooks/useMaintenance.ts
frontend/src/features/equipment/maintenanceTypes.ts
frontend/src/styles.css
frontend/src/test/equipmentServer.ts
frontend/vitest.config.ts
scripts/smoke-equipment.mjs
scripts/smoke.mjs
```


## 15. Stage 4.1 — Создание IT-заявок, 24.10.2026

**Implemented / Pending Independent Code Review.** Реализована только итерация 4.1.
Независимую проверку и окончательную приёмку выполняет владелец. Stage 4 целиком не принят;
Stage 4.2/4.3/4.4 не начаты. AGENTS.md и REQUIREMENTS.md сохранены.

### Исходное состояние и расхождения

Чистое дерево, `main`, HEAD `9a389da0f6c4deec59444b92f9eb1a8c4d01cf37`,
`feat: add equipment maintenance history`. Прежний Stage 3.4 зафиксирован. Локальный origin/main
совпадал. Git CLI `ls-remote` не получил HTTPS credentials; подключённый GitHub compare
HEAD→main подтвердил identical, ahead/behind 0. Данные о push проверены отдельно от наличия commit.
Документы ещё ожидали приёмки 3.4; в новом задании владелец подтвердил review и приёмку.
Текущие статусы обновлены, исторические результаты и принятые решения сохранены.

### Domain / Application

Ticket: Id/Number/Title/Description/CreatedById/AssignedToId/EquipmentId/ClassroomId/Category/
Priority/Status/CreatedAt/UpdatedAt/ResolvedAt/ClosedAt. Private setters, Create; нет update API,
машины переходов, BaseEntity, domain events или зависимостей Identity/EF в Domain.
Title Trim 1–200 без controls; Description Trim 1–4000, CR/LF/TAB разрешены, остальные controls/NUL
отклоняются. Кириллица/Latin/цифры/пунктуация и HTML как обычный текст поддержаны.
Nullable ClassroomId/EquipmentId независимы; Guid.Empty запрещён, отсутствующие ссылки → field 400.
Местоположение выбранного устройства не обязано совпадать с кабинетом заявки.

Категории: PrintersScanners, Computers, NetworkInternet, Software, ProjectorsInteractiveBoards,
Accounts, Other. Статусы: New/InProgress/Waiting/Resolved/Closed. Приоритеты: Low/Normal/High/Critical.
API принимает только канонический строковый код категории; числа/регистр/неизвестные коды →400.
CreateTicketRequest явно допускает только Title/Description/Category/ClassroomId/EquipmentId.
ITicketService/TicketOperationResult сохраняют существующее разделение слоёв.

Сервер создаёт Guid/Number/UTC CreatedAt, определяет CreatedById из текущей Identity;
Status=New, Priority=Normal, AssignedToId/UpdatedAt/ResolvedAt/ClosedAt=null.
Подмена этих полей JSON игнорируется и не влияет на сохранённые значения.
Response: id/number/title/description/category/classroomId/classroomNumber/equipmentId/equipmentName/
status/priority/createdAt; persisted DTO с точностью PostgreSQL, без секретов и внутренних полей Identity.

### PostgreSQL / номера / целостность

Один AppDbContext. Аддитивная migration `20261024153519_Tickets` добавляет только Tickets,
`TicketNumbers` (bigint sequence, старт 1), PK, unique IX_Tickets_Number, четыре FK-индекса,
required/max length/checks непустых текстов, формата номера и строковых enums.
CreatedAt и nullable даты — timestamptz; все четыре FK (автор/исполнитель/кабинет/оборудование)
используют RESTRICT. Старые migrations не редактировались; схема Identity/Equipment/Classrooms/
Maintenance не менялась. Добавление категории в будущем потребует расширить allowlist/check,
без отдельной таблицы категорий или перестройки модели.

Сервис получает атомарный PostgreSQL nextval и форматирует положительный bigint как `IT-` + D6
с InvariantCulture. После IT-999999 следует IT-1000000: строка не обрезается. Number private set,
API изменения номера отсутствует. Count/Max/in-memory counters/время/React для нумерации не используются.
Unique index — окончательная защита уникальности. Неиспользованные номера после rollback допустимы.
Одна SaveChanges атомарна; известные FK-гонки →409, прочие DbUpdateException → безопасный 500.

EquipmentService не переписан: его прежний общий FK conflict возвращает 409 для Ticket.
Устройство и заявка сохраняются, сообщение не выдаёт Ticket за Maintenance. Старое специфичное
409 equipment_maintenance_exists продолжает работать; оборудование без ссылок удаляется по прежним
правилам. Создание Ticket не меняет Status/UpdatedAt/ClassroomId Equipment.

Фактические проверки: восемь одновременных HTTP POST от разных Teachers →8 записей/8 Guid/8 разных
номеров/8 авторов, включая IT-999999 и IT-1000000. Детерминированные исчезновения Equipment,
Classroom и автора между precheck/Save →409, 0 частичных Ticket; следующий номер не переиспользован.
Обратная гонка DELETE с появлением Ticket и настоящий одновременный POST/DELETE сохраняют FK,
без orphan records и ложного 201. Direct SQL подтверждает FK автора/исполнителя/кабинета/устройства,
NOT NULL, длины/checks и unique index. Upgrade поверх 3.4/repeat/HasPendingModelChanges=false и
снимки всех десяти прежних таблиц (семь Identity + Classroom + Equipment + Maintenance) проверены.

### API / безопасность

Только POST `/api/tickets`: Teacher policy + существующий CsrfValidationFilter;201 с DTO без ложного
Location. GET списка/detail, PUT/PATCH/DELETE, comments/history/attachments отсутствуют.
Teacher/Teacher+Manager/Admin+Teacher →201; Manager/Admin без Teacher →403; anonymous →401.
UUID/валидация/неизвестные ссылки →400 ValidationProblem; подтверждённая FK-гонка →409;
внутренняя ошибка →500 без SQL/stack traces. Endpoint описан в Development OpenAPI.

Tickets включён в прежнее no-store/Production HTTPS middleware. Cookie/IsActive/SecurityStamp/
MustChangePassword/logout/Data Protection/KnownProxies не менялись. Проверены missing/invalid/
foreign identity/anonymous CSRF, trailing slash, required change, disabled/revoked cookies/logout,
Production HTTP с поддельным forwarded scheme и настоящий HTTPS test host.
API-логи disposable fixture не содержат известных вымышленных паролей и полных browser descriptions.

### React

Существующий `/tickets` заменён на рабочую русскую страницу. Только Teacher видит Ant Form:
Название/Категория/Описание проблемы, необязательные Кабинет/Оборудование. Автор/номер/workflow/
даты/вложения не предлагаются. Остальным ролям показано честное сообщение о будущей обработке,
без фиктивных списков, счётчиков и утверждений об отсутствии записей.

ClassroomPicker переиспользован; EquipmentPicker использует прежний Equipment API/hooks.
Оба lookup: серверные страницы 20, поиск после 350мс, отмена устаревших GET, ID в payload,
очистка/null, loading/empty/error/retry, без загрузки всего реестра или редактирования справочников.
Equipment label содержит название/модель/IP/инвентарный номер/кабинет. Явный кабинет не перезаписывается.

POST использует существующий Axios и свежий CSRF, mutation retry:false, синхронный submit guard,
AbortSignal/unmount и проверку текущей identity. Ответ 201 показывается только соответствующей сессии;
данные подтверждения — transient React state, не storage/list/query/mutation-result cache.
Ошибка сохраняет ввод;401 очищает private cache/login, обычный 403 не завершает сессию,
password_change_required перепроверяет `/me`. При потере ответа предупреждение:
«Не удалось подтвердить создание заявки. Возможно, обращение сохранилось. Перед повторной
отправкой уточните результат у IT-администратора». Автоматического повтора нет.

Подтверждение показывает фактический Number/название/категорию/описание/New/Normal/дату/ссылки
из backend response. HTML остаётся текстом, время — в зоне браузера. «Создать ещё заявку» открывает
чистую форму. Logout/смена identity/уход убирают прежние draft/confirmation и отсекают поздний ответ.

### Фактически выполненные финальные проверки

| Команда / проверка | Passed | Failed | Skipped |
|---|---:|---:|---:|
| `dotnet restore backend/SchoolCRM.slnx --locked-mode` | успешно |0|0|
| `dotnet tool restore`; EF migration generation с design-only connection | успешно |0|0|
| `dotnet build backend/SchoolCRM.slnx --no-restore` | 0 warnings/errors |0|0|
| `dotnet test backend/tests/SchoolCRM.UnitTests --no-build` |142|0|0|
| `node scripts/test-backend.mjs`: Release/Docker unit |142|0|0|
| тот же harness: настоящая disposable PostgreSQL integration |126|0|0|
| Migration upgrade3.4/repeat/model/constraints/сохранность старых данных | успешно |0|0|
| `cd frontend && npm ci` | успешно, lockfile сохранён |0|0|
| `npm --prefix frontend run typecheck` | успешно |0|0|
| `npm --prefix frontend test` |232|0|0|
| `npm --prefix frontend run build` | успешно |0|0|
| `npm --prefix frontend audit` | 0 vulnerabilities |0|0|
| `docker compose config --quiet`; `docker compose build` | успешно |0|0|
| `node scripts/auth-browser-environment.mjs`: tmpfs DB/API/Caddy | healthy |0|0|
| `SCHOOLCRM_URL=http://localhost:18080 node scripts/smoke.mjs` | успешно |0|0|
| fixture credentials + `smoke-equipment.mjs` | CRUD/search/maintenance/security passed |0|0|
| fixture credentials + `smoke-classrooms.mjs` | регрессия passed |0|0|
| fixture credentials + `smoke-tickets.mjs` | создание/RBAC/CSRF/12 parallel POST/409/OpenAPI passed |0|0|
| настоящий IAB browser через Caddy | passed, подробности ниже |0|0|
| `node --check scripts/smoke-tickets.mjs`; `git diff --check` | успешно |0|0|

Добавлено 31 unit + 24 integration + 30 frontend cases; прежний набор сохранён. Два старых
migration-count assertions актуализированы с 5 до 6. Новых зависимостей/major upgrades нет.
Первый backend build выявил 4 CS1931 (имена pattern variables и LINQ range variables); имена
разведены, финальные builds без ошибок. Первый новый frontend run:26 passed/4 failed из-за
неоднозначного текста placeholder/error, подписи кабинета, aria-label меню и сброса поиска Ant Select
при blur. Исправлены тестовые selectors/ожидания, production logic не подстраивалась под tests.
Повтор нового набора 30/30, полный 232/232. Targeted диагностический запуск одного case пропускал
остальные 26 по фильтру и не считается полным прогоном. Полный DB harness не имел skipped cases.
Остались прежние npm fsevents warning и Vite chunk warning:1394.19 kB /437.18 kB gzip.

### Browser / Docker / основное окружение

Реальный браузер: Admin+Teacher заполнил форму с кабинетом и Equipment, обязательная валидация,
семь категорий, подтверждение IT-000015, multiline HTML как текст. Pure Teacher создал IT-000016
без optional links; PostgreSQL подтвердил обе записи, авторство проверено integration tests.
После smoke в fixture16 записей/16 уникальных номеров, все New/Normal/null AssignedTo.
Manager и Admin без Teacher видят информационное состояние без формы. Reload сохраняет auth,
confirmation не восстанавливается из storage, logout/new identity не показывают прежние сведения.

Во время browser проверки остановлен только disposable API: получено предупреждение о неизвестном
результате, ввод сохранён, число Ticket осталось 15 и автоматического POST не было. После запуска
API tmpfs key ring заново создан (это свойство временной fixture); прежняя cookie получила 401,
React вернул login. После нового входа pure Teacher успешно создал 16-ю запись.
Это не тест постоянных Production keys: их конфигурация сохранена без изменений.

320×760 и 1280×800: форма и confirmation доступны, после media/layout transition document
scrollWidth=clientWidth (320/1280). Краткое промежуточное значение 420 сразу после viewport resize
исчезло после перестроения layout, переполнения в установившемся состоянии нет. Скриншоты вне Git
в каталоге визуализаций чата: ticket-form-320/1280.png, ticket-created-320/1280.png,
ticket-teacher-created.png, ticket-manager.png, ticket-admin-without-teacher.png.
Browser error log на завершении пуст. Реальные рабочие учётные записи не использовались.

Docker Engine первоначально был выключен; запущен Docker Desktop. Основные три Compose-контейнера
были exited и остались остановлены. Основная Development БД/volumes/keys/пользователи не менялись;
миграция к ней не применялась. Новые образы собраны. Все smoke и обновления схемы — только в
изолированных PostgreSQL; tmpfs fixture/контейнеры/сети/реквизиты после проверок удалены,
браузерная вкладка закрыта, viewport override сброшен.

### Ограничения / ручная приёмка / следующий шаг

Not Verified: независимый Code Review и приёмка 4.1, применение migration к основной Development БД,
рабочий login владельца, Production TLS/certificates/proxy/firewall/школьная сеть, representative load,
полное восстановление основного backup. Готовность schema проверена на disposable PostgreSQL;
это не подтверждение обновления localhost:8080. Readiness проверяет соединение, а не версию схемы.

Нумерация не обязана быть непрерывной. Exactly-once/idempotency нет: abort/потеря ответа не
гарантируют отмену серверного сохранения. При unknown outcome обращаться к IT-администратору,
POST вручную без проверки не повторять. Данные подтверждения исчезают после reload; чтение
существующих заявок будет в 4.2. Ticket history/comment/attachment и Admin workflow не реализованы.
Существующие Equipment/Classroom last-write-wins и offset pagination остались прежними.

Checklist владельца (в disposable fixture, команды и migration workflow — README):
1. Войти Teacher, проверить обязательные поля/семь категорий, создать заявку без ссылок.
2. Выбрать кабинет и устройство через поиск/страницы, проверить фактический номер/New/Normal/дату.
3. Очистить обе ссылки, выбрать другой кабинет независимо от Equipment, создать ещё одну заявку.
4. Проверить errors/сохранение draft/unknown outcome/отсутствие двойного submit и автоматического retry.
5. Manager и Admin без Teacher: формы нет, прямой POST с корректным CSRF получает 403.
6. Teacher+Manager/Admin+Teacher: создание доступно; anonymous/disabled/logout/required change блокируются.
7. Проверить Equipment DELETE → 409 при Ticket, прежние Maintenance/Users/Classrooms/Equipment Search.
8. Проверить 320×760/1280×800, reload/logout/смену identity; после успеха «Создать ещё заявку».
9. Передать исходники на независимый review, принять результат либо вернуть замечания.

Следующее действие — review и ручная приёмка владельцем. Следующий план ROADMAP — Stage 4.2
«Просмотр и обработка», не начинать автоматически. Commit/push выполняет владелец после review.
Предлагаемое сообщение: `feat: implement ticket creation`.

### Файлы / Git

Ветка `main`, исходный и итоговый HEAD `9a389da0f6c4deec59444b92f9eb1a8c4d01cf37`.
Изменения только Stage 4.1, без staged changes; index/commit/push/reset/clean не выполнялись.
Полный перечень файлов ниже; секретов/.env/dumps/keys/node_modules/bin/obj в изменениях нет.

Итоговый status: 15 modified + 23 untracked файлов, всего 38.

```text
ARCHITECTURE.md
CHATGPT_HANDOFF.md
NEXT_STEPS.md
PROJECT_STATE.md
README.md
ROADMAP.md
backend/src/SchoolCRM.Api/Program.cs
backend/src/SchoolCRM.Api/Tickets/TicketEndpoints.cs
backend/src/SchoolCRM.Application/Tickets/TicketContracts.cs
backend/src/SchoolCRM.Domain/Tickets/Ticket.cs
backend/src/SchoolCRM.Domain/Tickets/TicketCategory.cs
backend/src/SchoolCRM.Domain/Tickets/TicketPriority.cs
backend/src/SchoolCRM.Domain/Tickets/TicketStatus.cs
backend/src/SchoolCRM.Infrastructure/DependencyInjection.cs
backend/src/SchoolCRM.Infrastructure/Persistence/AppDbContext.cs
backend/src/SchoolCRM.Infrastructure/Persistence/Configurations/TicketConfiguration.cs
backend/src/SchoolCRM.Infrastructure/Persistence/Migrations/20261024153519_Tickets.Designer.cs
backend/src/SchoolCRM.Infrastructure/Persistence/Migrations/20261024153519_Tickets.cs
backend/src/SchoolCRM.Infrastructure/Persistence/Migrations/AppDbContextModelSnapshot.cs
backend/src/SchoolCRM.Infrastructure/Tickets/TicketService.cs
backend/tests/SchoolCRM.IntegrationTests/MaintenanceEndpointTests.cs
backend/tests/SchoolCRM.IntegrationTests/TicketEndpointTests.cs
backend/tests/SchoolCRM.IntegrationTests/UserManagementEndpointTests.cs
backend/tests/SchoolCRM.UnitTests/TicketTests.cs
frontend/src/app/router/AppRouter.tsx
frontend/src/features/tickets/api/errors.ts
frontend/src/features/tickets/api/tickets.test.ts
frontend/src/features/tickets/api/tickets.ts
frontend/src/features/tickets/components/EquipmentPicker.tsx
frontend/src/features/tickets/components/TicketCreateForm.tsx
frontend/src/features/tickets/components/Tickets.test.tsx
frontend/src/features/tickets/components/TicketsPage.tsx
frontend/src/features/tickets/hooks/useCreateTicket.ts
frontend/src/features/tickets/types.ts
frontend/src/styles.css
frontend/src/test/ticketsServer.ts
scripts/smoke-tickets.mjs
scripts/smoke.mjs
```


## 16. Основной localhost:8080 обновлён до Stage 4.1 — 24.10.2026

По обращению владельца «на порте 8080 ничего не изменилось» обновлено основное Development
окружение. Причина: GitHub уже содержал commit `f65ec7a9f023874877f58d4112fc55dda616fa30`,
но Compose запускал прежние API/Caddy images. В §15 сохранён исторический результат реализации
до обновления основной БД; её миграция теперь проверена, прежнее Not Verified к ней больше не относится.

- Исходное дерево чистое, main/HEAD f65ec7a. Исходный код и настройки приложения не менялись.
- `docker compose config --quiet` и `docker compose build` выполнены успешно.
- Подтверждены ровно пять прежних migrations; единственная новая — `20261024153519_Tickets`.
- API кратковременно остановлен. PostgreSQL не останавливался и не пересоздавался.
- Создана защищённая резервная копия `pg_dump -Fc`:
  `~/.local/share/schoolcrm/backups/20261024-231730-before-tickets-ad6f2efa/schoolcrm.dump`
  (26 104 байта; каталог 0700, все файлы 0600). `pg_restore --list` успешно проверил архив
  и наличие всех десяти прежних таблиц. Дамп/служебные логи/снимки находятся вне Git;
  пользовательские данные, хеши паролей и секреты в вывод инструментов не попадали.
- `docker compose run --rm --no-deps schoolcrm-api --migrate-database` выполнен дважды.
  После каждого запуска: шесть migrations, прежние строки migration history сохранены;
  count + отсортированные JSONB fingerprints всех семи Identity-таблиц, Classrooms, Equipment
  и EquipmentMaintenanceRecords совпали с исходными. Tickets перед запуском API пуста:
  тестовые обращения в рабочую БД не добавлялись.
- `docker compose up -d --no-deps --wait schoolcrm-api schoolcrm-web` обновил только API/Caddy.
  ID контейнера PostgreSQL, database volume, Data Protection volume и fingerprint key ring
  сохранились. Все три сервиса healthy.
- `SCHOOLCRM_URL=http://127.0.0.1:8080 node scripts/smoke.mjs` прошёл: live/ready/auth/CSRF/
  Tickets anonymous401/API404/405/OpenAPI/assets/SPA. OpenAPI содержит POST /api/tickets и
  CreateTicketRequest ровно с пятью разрешёнными полями.
- HTTP `/tickets` отдаёт текущий frontend: index-r36sFzlk.js и index-n5VOz7Fd.css. SHA256
  отдаваемых JS/CSS побайтно совпадают с текущим frontend/dist. Прежний JS index-DSjagqqR.js
  больше не является текущей сборкой. Владельцу нужно обновить открытую вкладку.

Основной адрес: http://localhost:8080/tickets. Форма создания доступна только роли Teacher
(включая Teacher+Manager/Admin+Teacher). Admin/Manager без Teacher видят сообщение о будущей
обработке заявок: это согласованное ограничение Stage 4.1. Роли владельца не изменялись.
Вход с рабочими реквизитами владельца и создание заявок от его имени агент не выполнял.

Not Verified: полный restore основного backup (pg_restore --list не заменяет восстановление),
Production TLS/сертификаты/firewall/школьная сеть и representative load. Изменён только факт
локального развёртывания; Stage 4.2 не начат. Независимая приёмка 4.1 автоматически не объявлена.
Тесты бизнес-логики повторно не запускались: исходники те же, полный предыдущий результат
142 unit / 126 PostgreSQL integration / 232 frontend passed. Новые проверки — deployment/HTTP/assets.
Git commit/push этого документального уточнения не выполнялись.


## 17. Stage 4.2 — Просмотр и обработка IT-заявок, 26.10.2026

**Implemented / Pending Independent Code Review.** Окончательную приёмку выполняет владелец.
Stage 4.1 принят по прямому подтверждению в задании 4.2. Stage 4.3/4.4 не начаты.

### Исходное состояние и сохранность

Ветка `main`, HEAD и локальный origin/main: `f65ec7a9f023874877f58d4112fc55dda616fa30`.
Git CLI ls-remote не получил HTTPS credentials; GitHub connector compare HEAD→main подтвердил
identical, ahead/behind 0. До начала имелись только изменения CHATGPT_HANDOFF/NEXT_STEPS/
PROJECT_STATE/README с отчётом об обновлении основного Development 24.10.2026. Их значимая
история сохранена. Ветка, index и HEAD не менялись; commit/push/reset/clean не выполнялись.

Основная Development БД, пользователи, пароли, роли, контейнеры, volumes и key ring не менялись.
Основной localhost:8080 продолжает работать на принятом 4.1; новая схема к нему НЕ применялась.
Сборка образов не обновляет уже работающий Compose. Все новые записи и проверки миграций —
только в disposable PostgreSQL/fixture, без копирования тестовых данных в основную БД.

### Backend contracts и права

- GET /api/tickets: `{items,page,pageSize,totalCount}`. Параметры page=1/pageSize=20, page 1–1000000,
  size 1–100; search Trim≤200 без controls; status/category — точные канонические коды;
  classroomId — optional UUID != empty. Неизвестный существующему справочнику UUID даёт пустой список.
  Порядок CreatedAt DESC, Id DESC. Поиск Number OR Title через параметризованный PostgreSQL ILIKE,
  явный ESCAPE, буквальные `%`, `_`, `\`, кириллица/регистр. Ownership/filters до Count/Skip/Take.
  AsNoTracking/DTO projection/async/CancellationToken; ровно count + page, без N+1.
- List DTO: id,number,title,category,status,priority,createdAt,author,assignee,classroomId,classroomNumber.
  Person — ровно `{id,displayName}`; assignee nullable. Никаких описаний/Identity secrets в списке.
- GET /api/tickets/{id}: дополнительно description,equipmentId,equipmentName,updatedAt,resolvedAt,
  closedAt,version. Author/assignee — безопасные JOIN-проекции, включая прежнего отключённого
  исполнителя. Даты UTC; version — положительный uint32 JSON number, использовать как токен.
- GET /api/tickets/assignees: только Admin; page/pageSize/search с теми же границами; envelope,
  items только id/displayName. Активные пользователи с Admin, включая комбинации ролей;
  серверный поиск DisplayName, стабильный DisplayName→Id. Полный Users DTO не раскрывается.
- PUT /api/tickets/{id}/status: `{status,version}`.
- PUT /api/tickets/{id}/priority: `{priority,version}`.
- PUT /api/tickets/{id}/assignee: `{assignedToId:UUID|null,version}`.
  Все PUT только Admin + существующий identity-bound CsrfValidationFilter; 200 актуальная карточка.
  Отдельные request DTO/allowlist, числовые/неизвестные/другого регистра enums отклоняются.
- POST /api/tickets и его пятизначный allowlist/201 контракт Stage 4.1 сохранены.

| Identity | Список/карточка | POST | PUT / кандидаты |
|---|---|---|---|
| Anonymous | 401 | 401 | 401 |
| Teacher | Только свои, чужая карточка 404 | Да | 403 |
| Teacher+Manager | Только свои, чужая карточка 404 | Да | 403 |
| Admin | Все | 403 без Teacher | Да |
| Admin+Teacher (также другие комбинации с Admin) | Все | Да при Teacher | Да |
| Manager без Teacher/Admin | 403 | 403 | 403 |

Неверные UUID/JSON/фильтры/version — безопасный 400; отсутствующая/недоступная карточка 404;
конкурентное изменение 409 `ticket_version_conflict`, недопустимый исполнитель 409
`ticket_assignee_conflict`; прочие ошибки безопасный 500. No-store и Production HTTPS применяются
к прежнему префиксу Tickets. IsActive/SecurityStamp/MustChangePassword, trusted proxies,
cookies/CSRF/logout/lockout/rate limits не ослаблены. Обычный 403 не завершает сессию.

### Domain, время, назначения и конкуренция

Ticket сохранил Create/private setters и неизменяемые initial поля. Добавлены ChangeStatus,
ChangePriority, Assign. Любой из пяти существующих статусов можно явно выбрать. Resolved задаёт
новый серверный UTC ResolvedAt и очищает ClosedAt; Closed задаёт ClosedAt и сохраняет ResolvedAt;
возврат в New/InProgress/Waiting очищает обе даты. Повтор прежнего статуса/приоритета/назначения
не меняет UpdatedAt, completion dates или версию. Реальное изменение задаёт UpdatedAt UTC.

Исполнитель — существующий активный Admin. При сохранении транзакция блокирует строку пользователя
FOR UPDATE и реальную Admin membership/role FOR SHARE, повторно проверяет IsActive/роль и держит
блокировки до commit. Disable/role deletion либо завершается раньше проверки (409), либо ждёт
commit назначения. Уже назначенный пользователь после отключения остаётся в карточке; доступны
переназначение/снятие. Guid.Empty →400, несуществующий/Teacher/Manager/disabled →409.

EF shadow uint Version.IsRowVersion() → PostgreSQL xmin; Domain не зависит от EF. Ожидаемая version
проверяется при чтении, затем EF включает xmin в UPDATE WHERE и получает новый xmin. Реальная
гонка двух SaveChanges оставляет один успех и один 409; rollback не теряет прежние поля.
No-op тоже проверяет текущий xmin под краткой FOR SHARE блокировкой без ложного UPDATE.
Сырой SQL читает xmin::text::bigint (тип xid нельзя читать стандартным scalar uint mapping).
Сохранённая карточка читается внутри той же транзакции; даты имеют точность PostgreSQL.

Аддитивная migration `20261026071737_TicketProcessing`: два индекса (CreatedAt DESC,Id DESC) и
(CreatedById ASC,CreatedAt DESC,Id DESC). Старый author index сохранён явно. Npgsql пропускает
DDL Add/Drop xmin: это уже существующая системная колонка. Сгенерированный upgrade SQL содержит
только CREATE INDEX и запись migration history. Нет пересоздания Tickets, сброса TicketNumbers,
изменения старых migrations, FK или других таблиц. Snapshot соответствует модели. Upgrade с
фактической 4.1, повтор, fingerprints всех прежних таблиц/Tickets и состояния sequence проверены.

### React

/tickets: «Мои заявки» для Teacher, «Все заявки» для Admin; таблица всех запрошенных полей,
поиск debounce 350мс, Status/Category/Classroom filters, reset, server pages10/20/50/100,
loading/empty/no-results/error/retry. Новый optional placeholder у прежнего ClassroomPicker
показывает «Все кабинеты» в фильтре; правила Equipment и обычная форма не менялись.
Teacher сохраняет прежнюю форму, ссылку «Создать заявку», confirmation и переход к созданной карточке.
Admin+Teacher получает обе возможности; Manager-only — честное ограничение без ложного empty state.

/tickets/:id — доступная после reload карточка с plain multiline description, автором/исполнителем,
связями и датами в зоне браузера. Только Admin видит три независимых действия и paginated/searchable
assignee picker. Перед редактированием detail свежий; GET не перезаписывает draft фоновым polling.
После подтверждённого успеха инвалидируются Tickets, актуализируются список/карточка.
409/сетевая неопределённость сохраняют ввод и блокируют повторную запись до явного «Обновить данные».
Никакого optimistic update, автоматического повтора PUT/POST или фиктивного успеха.

Query keys: tickets/list/params/sessionScope, tickets/detail/id/sessionScope,
tickets/assignees/params/sessionScope; scope включает identity и роли. Прежний Query Client,
Axios, fresh CSRF перед каждым write, AbortSignal, sync double-submit guard и cleanup использованы
повторно. Нового auth store нет. Изолирован также cache при смене /me без logout. Поздние ответы
после unmount/logout/identity change не показывают чужие данные/успех. Mutation result void,
описания/токены не пишутся в persistent storage. 401 очищает private cache; special403 использует
существующий password-change flow, обычный403 сохраняет сессию.

### Фактическая проверка

Финальные результаты и команды сведены в README «Просмотр и обработка — Stage 4.2».
Backend: locked restore/build (0 warnings/errors), 161 unit и 152 настоящих PostgreSQL integration,
0 failed/skipped через полный Docker harness. Проверены RBAC/multi-role/ownership/filtered count,
SQL без N+1/Description/Identity secrets, поиск literal/case/Cyrillic, фильтры/страницы/ties,
strict validation/allowlist/CSRF/disabled/revoked/required-password/HTTPS, timestamps/no-op,
реальная EF и HTTP concurrency, no-op race, disable/role-removal locking, assignment eligibility,
safe500/rollback, migration upgrade/repeat/model/данные/sequence и прежний Equipment DELETE FK409.

Frontend: npm ci/typecheck/build/audit(0 vulnerabilities), полный набор 261 tests, 0 failed/skipped.
Включая два теста смены identity без предварительного logout/cache cleanup. Старые regression suites
сохранены; только два ожидания заголовка navigation обновлены на «Все заявки».
Compose config/build, healthy disposable DB/API/Caddy, общий и расширенный Tickets smoke passed.
Equipment/Maintenance/Classrooms HTTP regression passed в свежей fixture. Отдельный HTTP Users
lifecycle прошёл create/list/detail/profile/roles/disable/revocation/enable/reset/change-password/
new login/permissions/logout (временный скрипт вне Git; прежние integration tests воспроизводимы).

Первый backend run:161 unit passed /143 integration passed и 7 failed. Исправлены xid scalar read
в no-op, устаревший migration-count test и тестовое чтение sequence как composite JSON.
Повтор150/150, затем добавлены два кейса HTTP race/safe500 и Production guards: финальный152/152.
Первый новый React набор 56/57 (неоднозначный alert selector), первый полный 257/259 (два старых
ожидания заголовка), затем 259/259. Два дополнительных identity теста сначала проверяли DOM до
доставки уведомления TanStack Query; ожидание текущей identity исправлено,59/59 Tickets.
Первый Equipment smoke в уже заполненной Tickets fixture столкнулся с предположением старого
smoke о пустом реестре; повтор выполнен на новой отдельной DB и прошёл. Первые ошибки не Passed.

Настоящий браузер/Caddy: Teacher create→list/detail/reload; Teacher+Manager чужой detail404;
Admin+Teacher list/search/назначить себя/status/priority; Teacher видит новые значения;
Manager-only restricted; logout/reload/смена identity; две вкладки stale409 с явным refresh;
pause только disposable API → unknown outcome/без успеха/заблокированный повтор, unpause+refresh.
320×760 и 1280×800: ширина документа=viewport, scroll таблицы внутри1620px; description содержит
0 HTML nodes. Скриншоты вне Git в каталоге визуализаций чата. Browser error log на завершении пуст;
известные fixture passwords/полное browser description отсутствовали в API logs.
Вкладки закрыты, viewport reset; обе временные fixture/credentials удалены после проверки.

### Ограничения и следующий шаг

**TicketHistoryEntry и фиксация инициатора/события изменений НЕ реализованы до Stage 4.3.**
Stage 4.2 не закрывает REQUIREMENTS о полноценной истории значимых изменений. Нет комментариев,
вложений, уведомлений, SLA, dashboard, массовых действий или редактирования первоначального обращения.
Технические логи и completion timestamps не заменяют бизнес-историю.

Независимый review и ручная приёмка 4.2 ожидаются. Основное8080 не обновлено. Production TLS/
сертификаты/firewall/школьная сеть, representative load, full restore основного backup и рабочий
login владельца не проверялись. Substring ILIKE может сканировать таблицу; offset pages не snapshot
при конкурентных inserts. xmin — текущий PostgreSQL token, не история или глобальная версия;
после restore/замены DB нужно перечитать карточку. Abort не гарантирует отмену принятой операции;
exactly-once/idempotency не добавлены. Остаются прежние Vite large chunk и npm fsevents warnings.
Следующее действие — review ZIP, ручной checklist README и решение владельца. Stage 4.3 только
следующий план, не начат. Предлагаемый commit после приёмки: `feat: add secure ticket viewing and processing`.

### Изменённые файлы / итог Git

Всего 42 файлов: 32 modified и 10 untracked; staged changes нет. main/HEAD `f65ec7a9f023874877f58d4112fc55dda616fa30` сохранён.
AGENTS.md, REQUIREMENTS.md, прежние migrations и lockfiles не изменены. ARCHITECTURE уточнена
только в части реально реализованного Tickets/concurrency. Полный перечень для review:

```text
ARCHITECTURE.md
CHATGPT_HANDOFF.md
NEXT_STEPS.md
PROJECT_STATE.md
README.md
ROADMAP.md
backend/src/SchoolCRM.Api/Authentication/AuthenticationConfiguration.cs
backend/src/SchoolCRM.Api/Authentication/AuthorizationPolicies.cs
backend/src/SchoolCRM.Api/Tickets/TicketEndpoints.cs
backend/src/SchoolCRM.Application/Tickets/TicketContracts.cs
backend/src/SchoolCRM.Domain/Tickets/Ticket.cs
backend/src/SchoolCRM.Infrastructure/Persistence/Configurations/TicketConfiguration.cs
backend/src/SchoolCRM.Infrastructure/Persistence/Migrations/20261026071737_TicketProcessing.Designer.cs
backend/src/SchoolCRM.Infrastructure/Persistence/Migrations/20261026071737_TicketProcessing.cs
backend/src/SchoolCRM.Infrastructure/Persistence/Migrations/AppDbContextModelSnapshot.cs
backend/src/SchoolCRM.Infrastructure/Tickets/TicketProcessingService.cs
backend/src/SchoolCRM.Infrastructure/Tickets/TicketService.cs
backend/tests/SchoolCRM.IntegrationTests/MaintenanceEndpointTests.cs
backend/tests/SchoolCRM.IntegrationTests/TicketEndpointTests.cs
backend/tests/SchoolCRM.IntegrationTests/TicketProcessingEndpointTests.cs
backend/tests/SchoolCRM.IntegrationTests/UserManagementEndpointTests.cs
backend/tests/SchoolCRM.UnitTests/TicketProcessingTests.cs
frontend/src/app/router/AppRouter.tsx
frontend/src/features/classrooms/components/Classrooms.test.tsx
frontend/src/features/equipment/components/ClassroomPicker.tsx
frontend/src/features/tickets/api/errors.ts
frontend/src/features/tickets/api/tickets.test.ts
frontend/src/features/tickets/api/tickets.ts
frontend/src/features/tickets/components/TicketAssigneePicker.tsx
frontend/src/features/tickets/components/TicketDetails.tsx
frontend/src/features/tickets/components/TicketList.tsx
frontend/src/features/tickets/components/TicketProcessing.test.tsx
frontend/src/features/tickets/components/Tickets.test.tsx
frontend/src/features/tickets/components/TicketsPage.tsx
frontend/src/features/tickets/hooks/useCreateTicket.ts
frontend/src/features/tickets/hooks/useTickets.ts
frontend/src/features/tickets/types.ts
frontend/src/features/users/components/Users.test.tsx
frontend/src/styles.css
frontend/src/test/ticketsServer.ts
scripts/smoke-tickets.mjs
scripts/smoke.mjs
```

Окончательная сборка дополнительно проверена через обновлённый disposable Caddy после session-scoped
query keys: list14/pageSize10/page2 (4 строки), поиск сбрасывает страницу, Все кабинеты/карточка и
320×760/1280×800 без page overflow. Ошибок browser console нет. Старые основные контейнеры остались healthy.


## 18. Основной localhost:8080 обновлён до Stage 4.2 — 26.10.2026

По отдельному прямому поручению владельца «делай что бы на 8080 работало» обновлено основное
Development окружение. Это разрешение на deployment, а не подтверждение независимого Code Review
или окончательной приёмки Stage 4.2. Исторические ограничения deployment в §17 теперь устранены.

- Проверены main/HEAD `f65ec7a9f023874877f58d4112fc55dda616fa30`, прежние 32 modified +10 untracked,
  отсутствие изменений исходников относительно проверенного review ZIP. Ветка/index не менялись.
- Compose config прошёл. API image пересобран из кеша успешно. Повторная общая сборка получила
  сетевую ошибку Docker Hub при metadata/token для Node/Caddy; это не Passed полного rebuild.
  Использован уже проверенный локальный web image Stage 4.2. Все три его файла побайтно совпали
  с frontend/dist; после запуска совпадение отдаваемых HTTP index/JS/CSS проверено повторно.
- Подтверждены ровно шесть прежних migrations Stage 4.1. API остановлен для согласованного backup,
  PostgreSQL не останавливался и не пересоздавался.
- Создан `pg_dump -Fc` вне Git:
  `~/.local/share/schoolcrm/backups/20261026-142618-before-ticket-processing-a0f36009/schoolcrm.dump`
  (32 489 байт, каталог0700/файлы0600). `pg_restore --list` проверил архив и все 11 таблиц.
  Backup, JSON snapshots и CLI logs остались только в защищённом каталоге вне репозитория.
  Рабочие данные/пароли/хеши/stamps/содержимое описаний в вывод инструментов не передавались.
- Явный `docker compose run --rm --no-deps schoolcrm-api --migrate-database` выполнен дважды.
  Добавлена только `20261026071737_TicketProcessing`, всего семь migrations; повтор без изменений.
  После каждого запуска count+отсортированные JSONB fingerprints всех семи Identity-таблиц,
  Classrooms/Equipment/EquipmentMaintenanceRecords/Tickets и last_value/is_called TicketNumbers
  совпали с исходными. Прежние индексы сохранены, добавлены ровно два индекса списка Tickets.
- `up -d --no-deps --no-build --wait schoolcrm-api schoolcrm-web` обновил только API/Caddy.
  Все три сервиса healthy. PostgreSQL container ID, mounts/DB volume, Data Protection volume
  и fingerprint key ring сохранены. После startup прежние данные/sequence также неизменны.
- Полный `SCHOOLCRM_URL=http://127.0.0.1:8080 node scripts/smoke.mjs` прошёл: health/auth/CSRF,
  Users/Classrooms/Equipment/Tickets anonymous401, API404/405/OpenAPI/assets/SPA.
- OpenAPI основного8080 содержит GET list/detail/assignees, три PUT и прежний POST Tickets.
  Request DTO allowlists и version проверены; frontend index/JS/CSS побайтно равны проверенной
  production сборке. Рабочие учётные записи, роли/пароли и бизнес-записи не создавались/не менялись.

Актуальный адрес: http://localhost:8080/tickets. В уже открытой вкладке выполнить ⌘⇧R.
Admin видит все заявки и обработку; Teacher — свои заявки и прежнее создание. Рабочая identity
владельца не использовалась: авторизованные бизнес-сценарии ранее проверены на той же сборке в
изолированной fixture (§17). Полный business test suite повторно не запускался: source без изменений,
предыдущий подтверждённый результат161 unit/152 PostgreSQL integration/261 frontend passed.

Ожидаются независимый review и приёмка4.2. Full restore основного backup (pg_restore --list его не
заменяет), рабочий login владельца и Production/TLS/firewall/сеть/нагрузка остаются Not Verified.
TicketHistoryEntry и Stage4.3 не начаты. Commit/push не выполнялись. Review ZIP актуализирован только
документальным результатом deployment; dump/снимки/ключи/реквизиты в архив не включены.


## 19. Разрешение публикации Stage 4.2 — 26.10.2026

Владелец прямо поручил опубликовать текущий результат в `kartavy4/school-crm`.
Разрешены фиксация Stage 4.2 и публикация в существующую ветку `main` с сообщением
`feat: add secure ticket viewing and processing`. Это не подтверждение независимого Code Review
или окончательной приёмки4.2; статус Implemented / Pending Independent Code Review сохранён.
Stage4.3 не разрешён и не начат.

Перед публикацией main/HEAD/local origin/main f65ec7a, GitHub compare main identical/ahead0/behind0.
Рабочие42 файла совпали с проверенным review ZIP; новый код и зависимости не менялись.
Добавлено только это документальное разрешение и соответствующие уточнения NEXT_STEPS/HANDOFF.
Предыдущие успешные проверки161 unit/152 PostgreSQL integration/261 frontend и deployment8080
сохранены, полный набор повторно не запускался без изменений исходного кода.
Операционные backup/снимки/ключи/реквизиты находятся вне репозитория и не включаются в commit.
Публикация выполняется через подключённый GitHub: обычный Git CLI не получил HTTPS credentials.
Используется один коммит поверх f65ec7a и только fast-forward обновление main, без force/reset/clean.


## 20. Stage 4.3 — Ticket Comments & History, 26.10.2026

**Implemented / Pending Independent Code Review.** Приёмка владельцем ещё не выполнена.
Stage 4.2 Completed / Accepted по прямому подтверждению владельца в этом задании. Предыдущие
Pending/«4.3 не начат» в §17–19 сохраняют историческое состояние, не являются текущим запретом.

### Исходное состояние / пределы работы

Чистое дерево, ветка main, HEAD и локальный origin/main
`ac603cbb8b1e20ff15bbffbe44e828c158062091`, `feat: add secure ticket viewing and processing`.
GitHub compare ac603cb→main подтвердил identical, ahead/behind0; неопубликованных коммитов нет.
Исходный код подтверждает Stage4.2; документы отставали в статусах review/приёмки.
Сохранён modular monolith/один AppDbContext/существующие роли и auth. Новых зависимостей нет.
AGENTS/REQUIREMENTS, старые migrations и lockfiles не менялись. Stage4.4 не начат.
Основной localhost:8080, Development БД, users/passwords/roles/Tickets/sequence/keys/volumes
не изменялись. Сборка новых образов не обновляла работающие основные контейнеры.
Все бизнес-записи, migrations и проверки изменений — только вымышленные disposable fixture.

### Domain / таблицы / миграция

TicketComment: Guid Id/TicketId/AuthorId, Text, UTC DateTime CreatedAt; private setters/Create,
без Update/Delete. Text Trim1–4000, Unicode/HTML как текст/CR LF TAB; NUL/прочие controls запрещены.
Закрытая заявка допускает комментарий без изменения обработки/UpdatedAt/xmin.

TicketHistoryEntry: private setters и ограниченные factories Created/StatusChanged/PriorityChanged/
AssigneeChanged. EventType Created/StatusChanged/PriorityChanged/AssigneeChanged/Closed;
nullable typed OldStatus/NewStatus, OldPriority/NewPriority, OldAssigneeId/NewAssigneeId.
Guid ActorId/TicketId/Id и UTC CreatedAt. Factory возвращает null для no-op; Closed выделяется
в одно событие, reopen — StatusChanged. Произвольного OldValue/NewValue/JSON payload нет.
Domain не зависит от EF/Identity. ActorId формируется endpoint из ClaimsPrincipal, а не JSON.

Миграция `20261026120215_TicketCommentsAndHistory` поверх4.2 создаёт только две таблицы.
PK/required/max lengths/timestamptz; check непустого Comment.Text и согласованности типа/old/new
history values, explicit string enum storage. Все шесть FK — RESTRICT: comments Ticket/Author,
history Ticket/Actor/OldAssignee/NewAssignee. Шесть индексов: comments AuthorId и
(TicketId ASC,CreatedAt DESC,Id DESC); history ActorId/OldAssigneeId/NewAssigneeId и тот же composite.
Старый snapshot только дополнен и детерминированно переупорядочил объявление прежнего author index;
DDL не удаляет/не пересоздаёт прежних объектов. TicketNumbers не затрагивается.
Upgrade со схемы4.2/repeat/model false/старые11 таблиц/sequence/ключи и прежние tickets проверены.
Старым tickets миграция не создаёт фиктивную историю. Новый POST Ticket всегда создаёт Created.

### API / ownership / сохранение

Добавлены GET/POST `/api/tickets/{id}/comments` и GET `/api/tickets/{id}/history`.
Comment POST принимает только Text, возвращает201 persisted DTO без ложного Location.
DTO comment: id,text,author{id,displayName},createdAt. DTO history: id,eventType,actor{id,displayName},
createdAt,oldStatus/newStatus,oldPriority/newPriority,oldAssignee/newAssignee (Person либо null).
Current DisplayName, включая отключённых сотрудников, берётся JOIN; stable IDs хранятся в истории.
Это не immutable name snapshot; UI/README явно это объясняют. Identity secrets не выдаются.

GET envelope items/page/pageSize/totalCount; defaults1/20, page1–1000000, size1–100;
CreatedAt DESC,Id DESC, AsNoTracking/DTO JOIN/Count/Skip/Take/async CancellationToken, без N+1.
Service делает три запроса независимо от размера страницы: ownership existence, count, page.
Teacher/Teacher+Manager только CreatedById своей заявки. Admin, также Admin+Teacher/Admin+Manager,
читает/комментирует все. Manager-only403, anonymous401, foreign/missing404. Ownership проверяется
до содержимого/валидации comment. Public history writes и comment update/delete отсутствуют.
POST использует прежний CsrfValidationFilter, session guards/IsActive/stamp/MustChangePassword,
no-store/Production HTTPS наследуются от Tickets. Только известные comment FK races дают409,
остальные database errors остаются безопасным500. Ошибки параметров/текста400.

Ticket.Create + Created сохраняются одной SaveChanges/автоматической EF transaction.
Processing сохраняет Ticket и одну history entry одним SaveChanges внутри прежней транзакции.
Предыдущие значения читаются до domain operation; history создаётся только при реальном изменении.
При DbUpdateConcurrencyException транзакция откатывает также событие, endpoint отдаёт409.
Прежний xmin UPDATE predicate/return version и FOR SHARE no-op version check сохранены.
No-op не создаёт историю/UpdatedAt/xmin, но stale no-op по-прежнему409. Assignment active Admin
с прежними FOR UPDATE пользователя/FOR SHARE membership/role не изменён. Comment INSERT вообще
не обновляет Tickets. History DB failure намеренно вызван check constraint: обновление Ticket
откатилось; failed Created также не оставил ни Ticket, ни event. Два одновременных изменения
одной version дали один успех/одно событие и один409/без события; Ticket соответствует истории.

### React / безопасность

Карточка получила отдельные TicketComments и TicketHistory, без глобального модуля/новых библиотек.
Русский UX/enum labels/current names/local dates/plain multiline text, loading/empty/error/retry,
независимые server pages. Empty old history честно объясняет, что ранние события могли не сохраняться.
Ant TextArea4000/валидация/submit guard/loading, очистка только после201, первая страница после success.
Query keys tickets/comments/id/page/pageSize/identity-scope и tickets/history/id/page/pageSize/scope;
scope использует прежний user id+roles+password flag. GET AbortSignal, late response/session guards,
mutation result void, gcTime0, retry:false. Данные не записываются в persistent storage.
Comment success инвалидирует только comments данной заявки; processing root invalidation Tickets
включает history queries (проверено отдельным frontend test). Нет несвязанных module invalidations.

400/403/404/409/429/5xx отображаются безопасно. Error не очищает draft; неизвестный результат/5xx/409
блокирует повтор до успешного явного refresh списка. Комментарий мог сохраниться; автоматического
POST retry нет. Если refresh тоже failed, блокировка сохраняется. Свежий CSRF перед каждым POST.
401 очищает private cache/ведёт login, ordinary403 сохраняет identity, password_change_required
использует прежний механизм. Logout/смена identity/unmount отменяют запросы и отсекают late success.

### Фактические финальные проверки

| Проверка | Passed | Failed | Skipped |
|---|---:|---:|---:|
| dotnet restore backend/SchoolCRM.slnx --locked-mode | успешно |0|0|
| dotnet tool restore; generation migration с design-only подключением | успешно |0|0|
| dotnet build backend/SchoolCRM.slnx --no-restore | 0 warnings/errors |0|0|
| dotnet test backend/tests/SchoolCRM.UnitTests --no-build |175|0|0|
| node scripts/test-backend.mjs, Release/Docker unit |175|0|0|
| тот же harness, настоящая disposable PostgreSQL integration |168|0|0|
| upgrade4.2/repeat/model/11 старых таблиц/sequence/keys/xmin/FK/index/check | успешно |0|0|
| dotnet ef migrations has-pending-model-changes (design-only) | false |0|0|
| npm --prefix frontend ci; run typecheck | успешно, lockfile сохранён |0|0|
| npm --prefix frontend test, финальный под caffeinate -i |283|0|0|
| npm --prefix frontend run build; npm audit | успешно,0 vulnerabilities |0|0|
| docker compose config --quiet; docker compose build | успешно |0|0|
| auth-browser-environment.mjs, отдельные tmpfs DB/keys/API/Caddy | healthy |0|0|
| fixture smoke.mjs / smoke-equipment.mjs / smoke-classrooms.mjs | успешно |0|0|
| fixture smoke-tickets.mjs с4.3 | успешно |0|0|
| настоящий browser/Caddy,320×760/1280×800 | успешно |0|0|
| node --check smoke-tickets; git diff --check | успешно |0|0|

Новые14 unit +16 PostgreSQL integration +22 frontend cases добавлены; прежние наборы сохранены.
Матрица ролей/ownership/anonymous/disabled/revoked/password, CSRF missing/invalid/foreign,
validation/allowlist/server identity+UTC/HTML/multiline/parallel append/unchanged Closed xmin,
typed history/actor/names/no-op/409/rollback/pagination/SQL без N+1 и migration проверены.
Старые migration-count assertions в4 файлах изменены7→8, direct service tests передают actorId.

Первые неуспешные прогоны не считаются Passed:
- Новый UI набор19/20: тест ожидал неверный заголовок прежней password-change формы. Исправлен
  selector, production auth не менялся. Первые build warnings nullable filename в тесте устранены.
- Первый DB harness175 unit passed,165 integration passed/3 failed: snapshot ошибочно читал sequence
  через row_to_json(composite), два прежних tests ожидали7 migrations. Исправлены scalar last_value/
  is_called и count8; финальный168/168. Остальных failures не было.
- Прежний frontend suite261/261 passed до новых tests. Следующий281-case run имел2 прежних Users
  timeouts при одновременных сборках. Полный283-case run затем имел5 failures при огромной задержке
  таймеров (~632s у двух tests); итог278/283, не Passed. Финальный обычный npm test с временным
  `caffeinate -i` (только предотвращение idle sleep на время процесса) прошёл283/283 за63.07s.
  Test timeouts/maxWorkers2/config не менялись, production logic под tests не подстраивалась.
- Браузерный waitFor предупреждения сети однажды истёк раньше появления баннера; следующая AX
  проверка подтвердила ожидаемый banner/disabled submit/сохранённый draft, затем unpause+refresh
  восстановили форму. Это не API/test-suite failure и не фиктивный Passed ожидания.

Прежние fsevents install-scripts и Vite chunk warnings сохранены (JS1415.76kB/gzip441.59kB).
Dependency major/minor upgrades не выполнялись.

### HTTP / browser / очистка

Smoke через Caddy проверил прежние Tickets create/list/detail/processing/CSRF/409/кандидатов и4.3:
Created/actor/типизированные old/new/Closed/no-op event count, comment append при Closed,
HTML/multiline/server author/UTC, pages/total/unchanged Ticket xmin, ownership404/403/401/OpenAPI.
Equipment+Maintenance/Classrooms regression passed на свежей fixture в правильном порядке.
Users create/required-password/new login/logout/RBAC проверены этими HTTP smoke, полный Users
profile/roles/disable/enable/reset lifecycle — прежними PostgreSQL integration tests; отдельного
нового HTTP reset-password runner не добавлено.

Реальный браузер: pure Teacher создал IT-000001; Created появился. Admin InProgress создал одно
событие и написал multiline HTML plain text. Teacher после logout/login увидел status/history/
comment и ответил. Admin увидел ответ и закрыл заявку: одно Closed. Teacher+Manager чужой detail404,
в том числе reload; DOM не содержит прежних comments/history. Manager-only restricted.
320×760 и1280×800: document.scrollWidth=viewport, проверены comments/form/history;
в comment DOM0 b/script nodes. Screenshot PNG сохранены вне Git в visualizations текущего чата.
Pause только disposable API дал unknown outcome/draft/disabled submit; unpause+explicit refresh
сохранили draft и вернули возможность отправки. POST повторно не нажимался. Browser error logs пусты;
known fictional fixture passwords в API logs не найдены. Основные сервисы остались running/healthy.

Временные ресурсы/credentials удалены штатным SIGINT fixture, без down-v и без основных volumes.
Browser tab закрыт, viewport reset выполнен. Основная БД остаётся4.2; миграция4.3 не применялась.

### Ограничения / ручная приёмка / Git

Нет истории до4.3 и synthetic backfill. Изменение связанных Equipment/Classroom не поддерживается
Tickets API, поэтому таких событий нет. Имена текущие, stable participant IDs сохранены.
Append-only гарантируется Domain/поддерживаемым API; произвольные прямые DBA writes не запрещаются
отдельными triggers. Offset pagination не snapshot. Нет exactly-once/idempotency: потеря ответа
может скрыть успешный INSERT, сначала refresh, затем осознанный повтор. Abort не отменяет принятое
сервером действие. Production TLS/сертификаты/firewall/сеть/нагрузка/full restore/рабочий login
владельца и независимая приёмка4.3 — Not Verified. Attachments4.4 не начаты.

Ручной checklist — README «Комментарии и история — Stage4.3»,10 пунктов. Следующее действие —
передать ZIP исходников на независимый review, затем решение владельца. Архив автоматически не
создавался: текущее задание просит реализацию и отчёт. Предлагаемый commit после приёмки:
`feat: add ticket comments and change history`.

Итоговая ветка main, HEAD `ac603cbb8b1e20ff15bbffbe44e828c158062091`; commit/push/reset/clean/
переключение ветки не выполнялись. Все изменения unstaged; новые файлы не добавлены в index.
Полный список изменённых/новых файлов:

```text
ARCHITECTURE.md
CHATGPT_HANDOFF.md
NEXT_STEPS.md
PROJECT_STATE.md
README.md
ROADMAP.md
backend/src/SchoolCRM.Api/Tickets/TicketEndpoints.cs
backend/src/SchoolCRM.Application/Tickets/TicketContracts.cs
backend/src/SchoolCRM.Infrastructure/Persistence/AppDbContext.cs
backend/src/SchoolCRM.Infrastructure/Persistence/Migrations/AppDbContextModelSnapshot.cs
backend/src/SchoolCRM.Infrastructure/Tickets/TicketProcessingService.cs
backend/src/SchoolCRM.Infrastructure/Tickets/TicketService.cs
backend/tests/SchoolCRM.IntegrationTests/MaintenanceEndpointTests.cs
backend/tests/SchoolCRM.IntegrationTests/TicketEndpointTests.cs
backend/tests/SchoolCRM.IntegrationTests/TicketProcessingEndpointTests.cs
backend/tests/SchoolCRM.IntegrationTests/UserManagementEndpointTests.cs
frontend/src/features/tickets/api/errors.ts
frontend/src/features/tickets/api/tickets.ts
frontend/src/features/tickets/components/TicketDetails.tsx
frontend/src/features/tickets/hooks/useTickets.ts
frontend/src/features/tickets/types.ts
frontend/src/styles.css
frontend/src/test/ticketsServer.ts
scripts/smoke-tickets.mjs
backend/src/SchoolCRM.Api/Tickets/TicketActivityEndpoints.cs
backend/src/SchoolCRM.Application/Tickets/TicketActivityContracts.cs
backend/src/SchoolCRM.Domain/Tickets/TicketComment.cs
backend/src/SchoolCRM.Domain/Tickets/TicketHistoryEntry.cs
backend/src/SchoolCRM.Infrastructure/Persistence/Configurations/TicketCommentConfiguration.cs
backend/src/SchoolCRM.Infrastructure/Persistence/Configurations/TicketHistoryEntryConfiguration.cs
backend/src/SchoolCRM.Infrastructure/Persistence/Migrations/20261026120215_TicketCommentsAndHistory.Designer.cs
backend/src/SchoolCRM.Infrastructure/Persistence/Migrations/20261026120215_TicketCommentsAndHistory.cs
backend/src/SchoolCRM.Infrastructure/Tickets/TicketActivityService.cs
backend/tests/SchoolCRM.IntegrationTests/TicketActivityEndpointTests.cs
backend/tests/SchoolCRM.UnitTests/TicketActivityTests.cs
frontend/src/features/tickets/api/ticketActivity.test.ts
frontend/src/features/tickets/components/TicketActivity.test.tsx
frontend/src/features/tickets/components/TicketComments.tsx
frontend/src/features/tickets/components/TicketHistory.tsx
frontend/src/features/tickets/hooks/useTicketActivity.ts
```

Status: 24 modified + 16 untracked; staged 0.


## 21. Основной localhost:8080 обновлён до Stage 4.3 — 27.10.2026

По прямому поручению владельца «8080 сделай на4.3» обновлено основное Development окружение.
Это разрешение на deployment, не приёмка Stage4.3. Статус Implemented / Pending Independent Code
Review сохранён. Историческое «основная БД не обновлялась» в §20 описывает первоначальную реализацию;
теперь основная миграция4.3 применена и проверена. Stage4.4 не начат.

- Исходное состояние: main/HEAD `ac603cbb8b1e20ff15bbffbe44e828c158062091`, прежние40 файлов
  (24 modified+16 untracked), staged0. Рабочие изменения сохранены; source/dependencies не менялись.
- `docker compose config --quiet` и `docker compose build` прошли, API и frontend/Caddy собраны.
  Основные сервисы до обновления были healthy; подтверждены ровно7 migrations схемы4.2.
- API кратковременно остановлен для согласованного backup и миграции. PostgreSQL не останавливался
  и не пересоздавался. Сохранены прежние image IDs, DB container/mounts, API mounts и агрегированный
  fingerprint файлов Data Protection без вывода содержимого ключей.
- Создан защищённый `pg_dump -Fc` вне Git:
  `/Users/maksimbarannikov/.local/share/schoolcrm/backups/20261027094041-before-ticket-comments-0fVPEc/schoolcrm.dump`
  (33569 байт, каталог0700/файл0600). `pg_restore --list` проверил архив и наличие всех11 прежних
  таблиц. Полное восстановление этого backup отдельно не выполнялось. Dump/снимки/CLI logs
  находятся только в защищённом каталоге, секреты и рабочие данные в вывод инструментов не попали.
- Явный `docker compose run --rm --no-deps schoolcrm-api --migrate-database` выполнен дважды.
  Добавлена только `20261026120215_TicketCommentsAndHistory`; всего8 migrations, повтор без изменений.
  После каждого запуска count+отсортированные JSONB fingerprints всех7 Identity-таблиц,
  Classrooms/Equipment/EquipmentMaintenanceRecords/Tickets, last_value/is_called TicketNumbers
  и fingerprint Id+xmin прежних Tickets совпали с исходными. Прежняя migration history сохранена.
- Новые TicketComments/TicketHistoryEntries пусты, фиктивный backfill отсутствует. Проверены6 новых
  secondary indexes и6 FK RESTRICT. Первая операционная проверка ошибочно ожидала6 индексов в общем
  pg_indexes count: там8 с учётом2 PK. Проверка уточнена исключением PK; схема и данные не менялись
  ради проверки. Миграции/сравнение данных до этого уже прошли; повторная schema-проверка Passed.
- `docker compose up -d --no-deps --no-build --wait schoolcrm-api schoolcrm-web` обновил только
  API/Caddy. Все3 сервиса running/healthy. DB container ID и mounts, Data Protection volume и
  fingerprint key ring остались теми же. После startup/smoke все прежние данные/sequence/xmin
  также неизменны. Рабочие пользователи/пароли/роли/заявки/комментарии не создавались и не менялись.
- `SCHOOLCRM_URL=http://127.0.0.1:8080 node scripts/smoke.mjs` прошёл: live/ready/PostgreSQL health,
  API404/405, auth/CSRF, Users/Classrooms/Equipment/Tickets anonymous401, OpenAPI, SPA routes/assets.
- Дополнительная read-only HTTP-проверка подтвердила GET/POST comments и GET history в OpenAPI,
  CreateTicketCommentRequest ровно с Text, anonymous401/no-store новых GET и POST. SHA256 HTTP
  `/tickets` index.html и каждого JS/CSS совпадает с frontend/dist. Обслуживается текущая4.3 сборка.
  Авторизованные бизнес-сценарии на той же реализации ранее прошли в disposable fixture (§20);
  рабочая identity владельца и реальные бизнес-записи для smoke не использовались.

Основной адрес: http://localhost:8080/tickets. В прежней вкладке выполнить ⌘⇧R и открыть карточку:
в ней доступны «Комментарии» и «История изменений» согласно прежним правам. Старые заявки не получают
выдуманную историю задним числом; новые действия после обновления фиксируются.

Изменена только документация deployment: PROJECT_STATE/NEXT_STEPS/CHATGPT_HANDOFF/README и точные
deployment-строки ARCHITECTURE/ROADMAP. Полный business suite повторно не запускался без изменения
исходников; прежний результат175 unit/168 PostgreSQL integration/283 frontend passed сохранён.
Новые проверки — сборка, backup/migrations/data preservation/health/HTTP/OpenAPI/assets.
Независимый review/приёмка4.3, рабочий login владельца, full restore основного backup и
Production TLS/firewall/сертификаты/сеть/нагрузка остаются Not Verified.

Итог: main/HEAD `ac603cbb8b1e20ff15bbffbe44e828c158062091`,40 изменённых/новых файлов,
24 modified+16 untracked, staged0. Commit/push/reset/clean/переключение ветки не выполнялись.
Следующее действие — ручная проверка владельцем и независимый review. Предложение commit прежнее:
`feat: add ticket comments and change history`.


## 22. Stage 4.3 — исправление Medium после Code Review, 27.10.2026

По замечанию независимого review исправлен только refresh комментариев после неизвестного
результата POST. Ранее пользователь на page2 мог обновить только page2, снять предупреждение
и повторить уже сохранённый на page1 комментарий. Backend/миграции/архитектура/другие модули,
зависимости и lockfiles в этом исправлении не менялись.

TicketComments теперь переводит pagination на page1 и запускает refetch из effect после того,
как React применил state и query observer перешёл к ключу первой страницы. Ошибка mutation
сохраняется до успешного завершения GET page1; во время проверки pagination/submit заблокированы.
При ошибке GET предупреждение/блокировка/draft остаются, доступен явный retry. Cleanup effect
отсекает результат после unmount. Обычный refresh без неопределённого POST обновляет текущую
страницу по прежним правилам. Текст не очищается и автоматический повтор POST не добавлен.

Добавлены2 регрессионных cases: page2 → сервер сохранил POST/ответ потерян → refresh page1,
с успешным и с неуспешным сетевым refresh. Отложенный GET проверяет, что во время загрузки
предупреждение остаётся и отправка запрещена; после успеха виден сохранённый комментарий,
draft сохранён, POST ровно1. Прежний page1 case теперь проверяет именно сетевую ошибку refresh
и осознанный ручной retry после успешного обновления.

Проверки: новые2 теста сначала воспроизвели ошибку на старом коде (GET page2 вместо1,2 failed;
20 остальных cases skipped по фильтру). После исправления focused suite22/22 passed,0 failed/skipped;
frontend typecheck passed. Результаты полного набора и production build фиксируются ниже.

Изменены в рамках этого исправления: TicketComments.tsx, TicketActivity.test.tsx и документация
PROJECT_STATE.md/NEXT_STEPS.md/README.md. Основная Development БД/API/web и ранее созданный review
ZIP не обновлялись. Commit/push не выполнялись. Stage4.3 ожидает повторной проверки исправления
и приёмки; Stage4.4 не начат.

Финальный полный frontend-прогон: `caffeinate -i npm --prefix frontend test` — **285 passed,
0 failed /0 skipped**,17 файлов,54.46s. Таймауты/maxWorkers/config не менялись.
`npm --prefix frontend run typecheck` и `npm --prefix frontend run build` — Passed; прежнее
предупреждение Vite о chunk>500kB осталось. `git diff --check` — Passed. Сравнение SHA256 всех
229 файлов с началом задания подтвердило ровно5 перечисленных изменений; остальные исходники,
backend/миграции/архитектура/lockfiles неизменны. Backend/Docker/browser проверки не запускались:
изменение ограничено компонентом и frontend regression tests. HEAD остаётся
`ac603cbb8b1e20ff15bbffbe44e828c158062091`,staged0. Предлагаемый commit после разрешения:
`fix: verify first comment page after unknown submit outcome`.


## 23. Разрешение публикации Stage 4.3 — 27.10.2026

Владелец прямо поручил опубликовать текущий результат в `kartavy4/school-crm`. Разрешены commit
`feat: add ticket comments and change history` и fast-forward обновление существующего main.
Публикуется Stage4.3 вместе с точечным исправлением Medium из §22. Это не подтверждение повторного
review/окончательной приёмки. Stage4.4 не разрешён и не начат.

До публикации main/HEAD/local origin/main `ac603cbb8b1e20ff15bbffbe44e828c158062091`; GitHub compare
с main identical,ahead0/behind0. Все229 файлов побайтно совпали с новым review ZIP
`schoolcrm-stage-4.3-review-fix.zip`. Добавлено только это документальное разрешение и согласованные
уточнения NEXT_STEPS/CHATGPT_HANDOFF. Бизнес-код/зависимости/миграции не менялись; прежние результаты
175 unit/168 PostgreSQL integration и285 frontend, typecheck/build сохранены, тесты повторно
не запускались без изменений исходников. Backup/секреты/реквизиты/volumes/ключи/логи/ZIP не публикуются.


## 24. Stage 4.4 — Secure Ticket Attachments, 27.10.2026

**Статус:** Implemented / Pending Independent Code Review. Владелец подтвердил приёмку4.3,
независимый review, исправление Medium и повторную проверку в новом задании. Stage4 целиком
остаётся In Progress до независимого review и ручной приёмки4.4. Stage5 не начат.

### Исходное состояние и границы

Рабочее дерево было чистым, ветка main/HEAD/local origin/main:
`abfa6669b004eed44d375684f5e2432e8a40c2e3`. Commit содержит4.3 и TicketComments page2→page1 fix.
`git ls-remote` не смог авторизоваться в HTTPS remote; подключённый GitHub compare HEAD→main
подтвердил identical/ahead0/behind0. Mandatory docs и фактический Ticket/Comment/History/DbContext/
CSRF/session/cache/Compose/Caddy код сверены. Старые Pending4.3 приведены к подтверждению владельца.

Изменён только scope4.4: модель/новая таблица/private bytea, три API, React upload/download/create
integration, security tests и документация. Нет новых бизнес-модулей, сервисов, зависимостей,
public uploads/inline preview, удаления/замены, thumbnails/OCR/notifications/универсального file manager.
AGENTS.md/REQUIREMENTS.md, старые migrations, Identity/cookies/auth guards/CSRF/Production HTTPS/
KnownProxies и исходный Tickets JSON API не менялись. Работа ведётся без commit/push/checkout/reset/clean.

### Модель, миграция и private storage

Domain TicketAttachment с private setters/Create: server Guid, TicketId, UploadedById,
OriginalFileName1–180, ContentType, SizeBytes, Content byte[], UTC CreatedAt. Нет EF/ASP.NET зависимости.
Create проверяет IDs/metadata/actual content length. Filename отображаемый, никогда не storage key/path.
Разрешены JPG/JPEG/PNG; кириллица сохраняется. Запрещены path separators (включая похожие Unicode),
controls/format controls, пробелы на краях, двойные расширения, угловые скобки/кавычки/двоеточие/|?*.

Миграция `20261027052222_TicketAttachments` добавляет только TicketAttachments с Content=bytea.
PK, два RESTRICT FK (Tickets/AspNetUsers), required/varchar180/varchar10/timestamptz,
positive/max10485760-size/octet_length/filename/type/nonempty UUID/finite date checks.
Отдельный Unicode check согласует C0/C1/format controls/Unicode whitespace и surrogate restriction
с Domain; PostgreSQL POSIX [:cntrl:] сам по себе не запрещает все эти символы. Два secondary indexes:
(TicketId ASC,CreatedAt DESC,Id DESC) и UploadedById. Старые таблицы/sequence/xmin не пересоздаются.

Метаданные и bytes находятся в одной строке/одной транзакции PostgreSQL. Нет отдельного volume,
filesystem uploads или синхронизации двух хранилищ. List DTO projection явно выбирает только
id/name/type/size/uploadedBy{id,displayName}/createdAt; bytea не попадает в обычную карточку/список.
Порядок CreatedAt DESC,Id DESC; JOIN имени автора без N+1 и без фильтра IsActive автора.
Имена текущие, стабильный uploader UUID сохраняется. Все async I/O принимают CancellationToken.

### API, ownership и защита содержимого

- GET /api/tickets/{id}/attachments → массив metadata, максимум5.
- POST /api/tickets/{id}/attachments → один multipart file,201 metadata без ложного Location.
- GET /api/tickets/{id}/attachments/{attachmentId}/download → ограниченные binary bytes.

Все endpoints наследуют TicketReader. Teacher/Teacher+Manager только свои, Admin и Admin-комбинации
все; чужой Ticket404, Manager-only403, anonymous401. Download проверяет TicketId+AttachmentId;
право uploader само по себе не даёт доступа. Отключение автора не удаляет файл и не ограничивает
доступ читателя родителя. Существующие IsActive/stamp/MustChangePassword/cookie guards сохранены.

Загрузка: существующий identity-bound CSRF header обязателен до чтения формы, чтобы antiforgery
не переходил к form buffering. MultipartReader с bounded boundary/headers/section body, без temp
files и IFormFile model binding. Не JSON/Base64. Дополнительный form part/поле/файл отклоняется
до SaveChanges, что также исключает mass assignment Id/TicketId/uploader/time/size/type из form fields.
OpenAPI описывает object с единственным binary полем file; envelope существует только для схемы.

Лимит Kestrel и Caddy10551296 байт (10MiB+64KiB overhead). Файл читается ограниченными64KiB chunks,
счётчик фактических байтов останавливает max+1 независимо от Content-Length. Capacity memory buffer
ограничена10MiB, нулевые файлы запрещены, более одного файла на запрос не сохраняется.
Расширение и заявленный MIME должны совпасть, затем проверяются magic и структура контейнера:
PNG bounds/CRC/IHDR/dimensions/color-depth/chunk order/critical chunks/zlib header/IDAT/IEND;
JPEG frame/dimensions/quantization+Huffman tables/scans/entropy marker boundaries/EOI.
Нет полного pixel decode, проверки изображения как визуального объекта, re-encoding/удаления
EXIF/очистки содержимого или malware scanning. Корректный контейнер остаётся недоверенным binary.

Скачивание принудительно `Content-Disposition: attachment`, безопасное framework-encoded
filename/filename*, `application/octet-stream`, `nosniff`, `no-store`, без ranges/inline rendering.
Публичного static endpoint/папки нет. HTML filenames не исполняются; UI выводит text nodes.
Ошибки400/401/403/404/409/413/415/500 безопасны, без SQL/paths/stack/body/file bytes в ответах/логах.

### Атомарность, concurrency и сохранение Stage 4.3

После чтения/валидации файла короткая транзакция берёт Ticket FOR NO KEY UPDATE, повторно проверяет
ownership, считает дочерние строки и вставляет только если count<5. Две/восемь параллельных загрузок
при4 файлах не сохраняют6-й:1 успех, остальные409. Row lock не выполняет UPDATE и не меняет Ticket
xmin/UpdatedAt/Status/Priority/Assignee. DB failure и cancellation откатывают сохранение целиком;
нет строки metadata без Content. Конкретные FK races/deadlock/serialization дают409 без auto retry.

TicketComment/TicketHistoryEntry и их семантика не менялись. Upload не создаёт фиктивное событие,
comments/history/status processing работают как прежде. Старые integration suites изменены только
в ожидаемом числе migrations8→9; бизнес assertions сохранены. Сохранность13 прежних таблиц,
sequence, старых comments/history, keys и бизнес-версии проверяется миграционными/HTTP тестами.

### React и неопределённые результаты

В TicketDetails добавлена отдельная секция «Вложения»: loading/empty/error/retry, имя/size/автор/
локальная дата, защищённое «Скачать», явный выбор+upload, process/success/validation/limit states.
Query key содержит ticketId+identity/roles/must-change scope; GET AbortSignal, общий private-cache
cleanup, cancel/unmount/session guards. File/Blob существуют только в transient component state/
локальных переменных; binary отсутствуют в query/mutation caches и local/sessionStorage.
Downloads используют existing Axios с cookies, Blob не кешируется, object URL освобождается.
401 и password_change_required следуют прежнему auth flow, обычный403 не logout.

Свежий CSRF на каждый POST, synchronous double-submit guard, никаких automatic POST retries.
Unknown/network/5xx/409 блокируют повторную отправку до успешного явного refresh attachments этой
заявки. Неуспешный refresh оставляет warning/выбранный файл; comments refresh не снимает блокировку.
После подтверждённого201 очищается file input и инвалидируются только attachments данного Ticket.

Создание сохранило JSON API: только после Ticket201 выбранные файлы отправляются последовательно.
Ticket create failure/unknown не запускает uploads. Ошибка файла останавливает очередь; номер
сохранённой заявки и отдельные uploaded/failed/unknown/notSent результаты показаны честно, есть
переход в карточку. Неизвестный upload не повторяется. Никакой распределённой транзакции или
exactly-once/idempotency не добавлено; abort не отменяет уже выполненный сервером commit.

### Фактические проверки и первые неудачные прогоны

| Проверка финальных исходников | Passed | Failed | Skipped |
|---|---:|---:|---:|
| Unit tests | 210 | 0 | 0 |
| Полный настоящий PostgreSQL integration harness | 198 | 0 | 0 |
| Полный frontend suite (19 файлов) | 319 | 0 | 0 |

`dotnet restore --locked-mode`, build(0 warnings/0 errors), EF has-pending-model-changes=false,
`npm ci`, typecheck, production build, npm audit(0 vulnerabilities), Compose config/build,
Caddy2.11.7 validate, health и `git diff --check` — Passed. Зависимости/lockfiles не менялись.
35 новых unit/30 integration/34 frontend cases дополняют прежние175/168/285 без удаления проверок.
Тесты используют только сгенерированные1×1 PNG/JPEG; малых бинарных fixture в Git нет.

PostgreSQL: upload/download/list RBAC всех ролей/комбинаций/ownership; disabled/revoked/password;
CSRF missing/invalid/foreign/valid; allowlist form fields; fake MIME/signature/forbidden formats;
empty/1byte/exact10MiB/oversize; traversal/HTML/CRLF/NUL/Unicode controls; stable metadata JOIN,
без Content в list SQL;5/6/8-parallel-at4; actual byte round-trip/headers/Cyrillic name;
disabled uploader; cancellation/DB failure/no orphan; unchanged Ticket response/xmin/history.
Upgrade4.3/repeat, fingerprints13 прежних таблиц/sequence/comments/history, model false,
SQL metadata/Unicode constraints, RESTRICT FK и новый schema/индексы — Passed.

Frontend: JPG/PNG, size/type/name/limit validation, metadata/plain-text names, API Blob/download
failure/revoke URL, fresh CSRF/GET signal/no retries, sync guard, unknown outcome + unrelated refresh/
failed refresh/blocked pending refresh/successful own refresh, identity/logout/late response/unmount,
sequential create uploads и partial unknown/notSent/failed Ticket creation — Passed.

Первый backend прогон:210 unit passed,194 integration passed/2 failed/0 skipped. Оба failures —
Npgsql connection timeout при открытии новых disposable БД в прежних Authentication/Processing cases,
не attachment assertions. После повторного полного запуска под временным `caffeinate -i` —196/196
passed; после дополнительных cancellation/malformed multipart/Unicode checks и финального OpenAPI
уточнения —198/198 passed. Таймауты/maxWorkers/auth protections не ослаблялись. Первоначальный
frontend-набор285/285 passed. В новом focused наборе33 passed/1 failed: test selector не находил
upload button с loading icon. Добавлен стабильный aria-label; финальный полный319/319 passed.

Первый EF CLI вызов с API startup не прошёл из-за отсутствующего Design reference в API.
Использован существующий Infrastructure startup/design-time factory; новых пакетов нет.
Caddy validate/Compose build прошли без изменения инфраструктурного стека. HTTP Equipment/
Maintenance прошли с первого действительного fixture-запуска. Один запуск указал неверный путь
credentials и завершился до login/мутаций; после точного пути повтор успешен. Classrooms suite
сначала получил штатный auth429 после предыдущих частых входов; повтор в новом окне прошёл.
Попытка attachment smoke до завершения Tickets smoke остановилась на отсутствии созданного
credentials file; после Tickets suite все prerequisites и attachment smoke прошли.
При read-only проверке основной схемы одна SQL-команда имела ошибку shell quoting; повтор через
stdin подтвердил8 migrations/отсутствие TicketAttachments. Никаких DDL/DML эта проверка не выполняла. Один финальный attachment smoke после пересоздания
fixture API получил terminated/socket error при чтении HTTP-ответа; повтор на тех же финальных
исходниках прошёл, затем общий smoke и проверка точных assets/OpenAPI также прошли.

### Docker, HTTP и настоящий браузер

Изолированная fixture на localhost:18080 использовала отдельный project/network/tmpfs PostgreSQL,
временный key ring и вымышленные credentials вне Git. Основные ресурсы Compose не использовались.
Новые образы проверены через Caddy; index.html/JS/CSS побайтно совпали с frontend/dist.
OpenAPI проверен с корректным multipart object/file. После уточнения Unicode check новая миграция
повторно применялась свежим PostgreSQL harness; ранее поднятая disposable browser fixture отдельно
получила тот же новый check без удаления данных. Основной БД это не касается.

Общий HTTP smoke; Equipment поиск/CRUD и Maintenance; Classrooms CRUD/RBAC; Tickets creation/
parallel numbers/list/detail/ownership/processing/no-op/stale409/comments/history; Users create/
required-change/login/logout и полный Users lifecycle integration suite — Passed.
`scripts/smoke-ticket-attachments.mjs` через реальный Caddy проверил multipart/CSRF/RBAC,
metadata без bytes, download byte equality/headers, exact10MiB/oversize413, chunked upload без
Content-Length, разрыв незавершённого multipart без записи, concurrent5-limit, unchanged xmin/
history, затем status/comment/history и logout. Финальный smoke выполнен на последних API/schema.

Browser flow (последний frontend/API, только synthetic data): Teacher выбрал JPG+PNG при создании,
получил реальный номер и2 подтверждения, открыл карточку и скачал оба. Downloaded bytes сравнены
с synthetic originals и совпали. Admin открыл эту же заявку, скачал оба (также byte equality),
изменил статус на InProgress и написал комментарий. Teacher после повторного входа увидел ответ
и событие статуса. Foreign Teacher+Manager получил404/reload без private filenames; Manager-only
получил ограничение. Logout удалил прежние filenames из DOM. На320×760/1280×800 после завершения
responsive layout documentWidth=viewportWidth; скриншоты сохранены вне Git. Первый замер сразу
после resize дал transient333 при320, после layout320; постоянного переполнения нет.
Браузерная автоматизация один раз столкнулась с заменой Ant Select DOM node; свежий AX snapshot
и клавиатурный ArrowDown позволили выбрать категорию. Изменения production кода ради этого не делались.

### Основное окружение, ограничения и ручная приёмка

Read-only подтверждение основной БД:8 migrations, последняя20261026120215_TicketCommentsAndHistory,
таблицы TicketAttachments нет. Миграция4.4 туда не применялась. Основные пользователи/пароли/роли/
Tickets/comments/history/volumes/Data Protection keys/контейнеры не изменялись. localhost:8080
остаётся4.3. Сборка новых образов не выполняет основной up: не разворачивать их против основной
схемы4.3 без отдельного разрешения/backup/явной миграции. Startup auto migration отсутствует.

Backup pg_dump включает bytea и растёт до50MiB на заявку+overhead. Перед реальными вложениями
отдельно проверить полный restore и побайтную целостность файлов, ёмкость/время/retention.
Полное восстановление рабочего backup, representative load, Production HTTPS/certificates/firewall/
network policy/реальные данные/рабочий login владельца — Not Verified. Независимый review и ручная
приёмка4.4 ожидаются. Container validation не является malware scanning/full pixel decode;
re-encoding/metadata stripping нет. Exactly-once нет; manual retry только после проверки списка.
Текущие имена не snapshots. Vite large chunk/fsevents warnings прежние, audit0.

Ручной checklist владельца (подробно README «Безопасные вложения — Stage4.4»):

1. Teacher: создать вымышленную заявку с JPG+PNG, проверить номер/результаты, список/reload/download.
2. Admin: увидеть/скачать/прикрепить файл; status/comment; Teacher увидеть ответ/history.
3. Чужой Teacher/Teacher+Manager404, Manager-only403, anonymous401; logout/смена identity/required-change.
4. Запрещённые типы/fake MIME/повреждённое содержимое/0byte/10MiB/oversize/unsafe name/шестой файл.
5. Unknown upload → failed refresh остаётся locked → successful attachments refresh показывает результат;
   partial create upload не отменяет созданную заявку и не повторяет POST.
6.320×760/1280×800/клавиатура и прежние модули; независимый review и решение о приёмке.

Следующий шаг — независимый Code Review ZIP и ручная приёмка. Stage4 не помечен Accepted автоматически.
Stage5.1 — следующий план ROADMAP, не начат/не разрешён. Commit/push/основная миграция отдельными
поручениями. Предлагаемый commit: `feat: add secure ticket attachments`.

Технические первоисточники для проверок форматов и лимитов:
[PNG specification](https://www.w3.org/TR/png-3/),
[Kestrel body limits](https://learn.microsoft.com/en-us/aspnet/core/fundamentals/servers/kestrel/options?view=aspnetcore-10.0),
[Caddy request_body](https://caddyserver.com/docs/caddyfile/directives/request_body).


### Файлы и итог Git

45 файлов: 26 modified + 19 untracked; staged0. HEAD/main остаются
`abfa6669b004eed44d375684f5e2432e8a40c2e3`. Commit/push/branch changes/index/reset/clean не выполнялись.
Полный перечень (M — modified, ?? — новый):

```text
 M ARCHITECTURE.md
 M CHATGPT_HANDOFF.md
 M NEXT_STEPS.md
 M PROJECT_STATE.md
 M README.md
 M ROADMAP.md
 M backend/src/SchoolCRM.Api/Tickets/TicketEndpoints.cs
 M backend/src/SchoolCRM.Infrastructure/DependencyInjection.cs
 M backend/src/SchoolCRM.Infrastructure/Persistence/AppDbContext.cs
 M backend/src/SchoolCRM.Infrastructure/Persistence/Migrations/AppDbContextModelSnapshot.cs
 M backend/tests/SchoolCRM.IntegrationTests/MaintenanceEndpointTests.cs
 M backend/tests/SchoolCRM.IntegrationTests/SchoolCRM.IntegrationTests.csproj
 M backend/tests/SchoolCRM.IntegrationTests/TicketActivityEndpointTests.cs
 M backend/tests/SchoolCRM.IntegrationTests/TicketEndpointTests.cs
 M backend/tests/SchoolCRM.IntegrationTests/TicketProcessingEndpointTests.cs
 M backend/tests/SchoolCRM.IntegrationTests/UserManagementEndpointTests.cs
 M backend/tests/SchoolCRM.UnitTests/SchoolCRM.UnitTests.csproj
 M frontend/Caddyfile
 M frontend/src/features/tickets/components/TicketCreateForm.tsx
 M frontend/src/features/tickets/components/TicketDetails.tsx
 M frontend/src/features/tickets/components/TicketsPage.tsx
 M frontend/src/features/tickets/hooks/useCreateTicket.ts
 M frontend/src/features/tickets/hooks/useTickets.ts
 M frontend/src/features/tickets/types.ts
 M frontend/src/styles.css
 M frontend/src/test/ticketsServer.ts
?? backend/src/SchoolCRM.Api/Tickets/TicketAttachmentEndpoints.cs
?? backend/src/SchoolCRM.Application/Tickets/TicketAttachmentContracts.cs
?? backend/src/SchoolCRM.Application/Tickets/TicketAttachmentUpload.cs
?? backend/src/SchoolCRM.Application/Tickets/TicketImageValidation.cs
?? backend/src/SchoolCRM.Domain/Tickets/TicketAttachment.cs
?? backend/src/SchoolCRM.Infrastructure/Persistence/Configurations/TicketAttachmentConfiguration.cs
?? backend/src/SchoolCRM.Infrastructure/Persistence/Migrations/20261027052222_TicketAttachments.Designer.cs
?? backend/src/SchoolCRM.Infrastructure/Persistence/Migrations/20261027052222_TicketAttachments.cs
?? backend/src/SchoolCRM.Infrastructure/Tickets/TicketAttachmentService.cs
?? backend/tests/SchoolCRM.IntegrationTests/TicketAttachmentEndpointTests.cs
?? backend/tests/SchoolCRM.UnitTests/TicketAttachmentTests.cs
?? backend/tests/TicketImageFixtures.cs
?? frontend/src/features/tickets/api/attachments.test.ts
?? frontend/src/features/tickets/api/attachments.ts
?? frontend/src/features/tickets/components/TicketAttachments.test.tsx
?? frontend/src/features/tickets/components/TicketAttachments.tsx
?? frontend/src/features/tickets/hooks/useTicketAttachments.ts
?? scripts/smoke-ticket-attachments.mjs
?? scripts/ticket-images.mjs
```

После smoke/browser отдельная disposable fixture, её сети/tmpfs/credentials/синтетические файлы
удалены штатным cleanup scripts/auth-browser-environment.mjs. Основные3 контейнера остались healthy.
Review ZIP создаётся вне Git только из tracked и новых неигнорируемых source/docs файлов; без
.env/секретов/дампов/keys/credentials/runtime logs/dist/node_modules/bin/obj/реальных вложений.


## 25. Основной localhost:8080 обновлён до Stage 4.4; публикация разрешена — 28.10.2026

Владелец прямо поручил применить миграции к основной БД, обновить приложение на8080 и опубликовать
текущий результат в https://github.com/kartavy4/school-crm. Разрешены commit
`feat: add secure ticket attachments` и fast-forward публикация main. Это разрешение на deployment/
публикацию; подтверждения независимого review и окончательной приёмки4.4 не поступало.
Stage4.4 остаётся Implemented / Pending Independent Code Review, Stage5 не начат.

- До изменений main/HEAD/local origin/main `abfa6669b004eed44d375684f5e2432e8a40c2e3`;
  подключённый GitHub compare→main identical,ahead0/behind0. Все248 source/docs files побайтно
  совпали с созданным Stage4.4 review ZIP;45 рабочих изменений — прежняя реализация4.4.
  Незнакомых изменений нет. Commit/push выполняются только после этого нового поручения.
- Docker Desktop был остановлен. Запущен штатным `docker desktop start`; прежние3 контейнера
  поднялись healthy. Compose config/build Passed. Исходники, зависимости, migrations и бизнес-код
  этого задания не менялись; добавлены только фактические сведения deployment и разрешение публикации.
- Основной API кратковременно остановлен для согласованного снимка. PostgreSQL не останавливался,
  не пересоздавался; DB container ID/mounts, прежние image IDs, API mounts и агрегированный hash
  key ring сохранены вне Git без вывода секретов. Установлены ровно8 прежних migrations схемы4.3.
- Создан защищённый pg_dump -Fc вне Git:
  `/Users/maksimbarannikov/.local/share/schoolcrm/backups/20261028141638-before-ticket-attachments-dkx5jp0k/schoolcrm.dump`
  (43295 байт, каталог0700/файл0600). Архив pg_restore --list проверен:13 прежних
  TABLE DATA entries на месте. Полное восстановление этого рабочего backup отдельно не выполнялось.
  Dump, archive index, snapshots и CLI logs находятся только в защищённом каталоге.
- `docker compose run --rm --no-deps schoolcrm-api --migrate-database` явно выполнен дважды.
  Добавлена только20261027052222_TicketAttachments, всего9 migrations; повтор без изменений.
  После каждого запуска совпали count+агрегированные fingerprints13 прежних таблиц (7 Identity,
  Classrooms, Equipment, EquipmentMaintenanceRecords, Tickets, TicketComments, TicketHistoryEntries),
  last_value/is_called TicketNumbers и fingerprint Ticket Id+xmin. Старые данные не изменялись.
  Новая TicketAttachments пуста, Content=bytea,2 RESTRICT FK/2 secondary indexes/6 checks проверены.
- Обновлены только API/web: `docker compose up -d --no-deps --no-build --wait schoolcrm-api schoolcrm-web`.
  Все3 сервиса healthy. DB container/mounts, API Data Protection mount и hash прежнего key ring
  остались идентичными. Рабочие пользователи/пароли/роли/заявки/комментарии/история не менялись.
- Основной HTTP smoke на http://127.0.0.1:8080 Passed: live/ready, API404/405, auth/CSRF, anonymous
  restrictions и SPA routes. OpenAPI содержит attachments GET/POST и download GET, upload schema —
  object/file. Новые GET/download anonymous401/no-store. Отдаваемые index.html/JS/CSS побайтно
  соответствуют текущему web image. После startup/smoke прежние data/sequence/xmin также неизменны.
- Авторизованные upload/download/RBAC/browser flows проверены на той же реализации в disposable
  окружении при разработке (§24); рабочий login владельца и реальные файлы в этом задании не
  использовались. Прежние210 unit/198 PostgreSQL integration/319 frontend Passed сохранены:
  бизнес-код не менялся, повторный полный suite не запускался без необходимости.
- Публикуются только source/docs/tests в указанном репозитории. Backup/.env/credentials/keys/
  runtime logs/реальные вложения/review ZIP не входят в Git. Авторизована fast-forward публикация
  существующего main; reset/clean/force push/переключение ветки не разрешены и не применяются.

Открыть http://localhost:8080/tickets и обновить прежнюю вкладку ⌘⇧R. Старый disposable18080 этим
заданием не запускается. Исторические сведения §24 о основной схеме4.3 теперь заменены этим отчётом.
Deployment не заменяет review/приёмку. Production HTTPS/firewall/certificates/network/load/full restore
рабочего backup остаются отдельными условиями; Stage5 не начинать без нового поручения.


## 26. Stage 5.1 — Basic Manager Tasks, 28.10.2026

**Implemented / Pending Independent Code Review.** Scope выполненной итерации: создание, первоначальное
назначение активного Admin, приоритет, календарный срок, optional Equipment, собственные списки и карточка.
Статус всегда New. Выполнение5.2/редактирование5.3/комментарии/история/Dashboard не начаты.
Полные контракты, инварианты, RBAC, миграция, перечень файлов, результаты и ручной checklist:
[docs/reports/STAGE_5_1_REPORT.md](../reports/STAGE_5_1_REPORT.md). Инструкция запуска — README «Базовые поручения — Stage 5.1».

При старте чистое дерево, main/HEAD/local origin/main `1ae643c7f7ef1697476862bd26de806fa944ffca`.
GitHub compare этого commit→main: identical, ahead0/behind0; git ls-remote не получил credentials,
подключённый GitHub connector подтвердил совпадение. Миграция4.4 присутствует в исходниках и **применена
в основной БД**: read-only SELECT показал9 migrations до20261027052222_TicketAttachments.
Подтверждение статического review4.4 и разрешение5.1 получены в текущем задании владельца;
исторические Pending и «Stage5 не разрешён» выше относятся к прежним заданиям.

Создан один WorkTask в прежнем AppDbContext, аддитивная20261028160510_WorkTasks. Сохранение в короткой
транзакции: user FOR UPDATE + фактическая Admin membership/role FOR SHARE. Прежний код блокировок
Ticket assignment вынесен в узкий AdminAssignmentLock; его поведение сохранено и regression tests проходят.
Users API по-прежнему не может выдавать Admin. Дополнительные вымышленные Admin для browser tests
создаются только в tmpfs disposable fixture, без изменений основного окружения.

Backend locked restore/build/model validation прошли;239 unit/219 PostgreSQL integration passed,
0 failed/skipped в повторном полном прогоне. Первый прогон выявил непереводимую EF сортировку
lookup equipment, предположение trailing slash в OpenAPI и infinity mapping крайних DateOnly.
Исправлены projection перед sorting/paging, проверка фактического пути, runtime option Npgsql
DisableDateTimeInfinityConversions=true до инициализации провайдера; поддерживаются буквальные
0001-01-01/9999-12-31, без запрета прошлых дат. Старые migrations не редактировались.
Первая frontend-проверка нашла implicit submit по Enter в DatePicker; предотвращён submit родительской
формы при подтверждении календарного дня.24 новых UI tests passed. Старые auth regression ожидали
заголовок-заглушку; обновлены под «Назначенные мне», mock содержит пустую страницу задач.
Финально353/353 frontend tests passed; npm ci/typecheck/build/audit0, Compose config/build/Caddy health/validate, все прежние HTTP smokes и новый WorkTasks smoke прошли. Браузер подтвердил создание/назначенного Admin/чужие404/Teacher restriction/multi-role/identity cleanup и320×760/1280×800; прежний JPEG скачан с совпадением байтов. Подробнее — связанный отчёт.

Основная Development БД/контейнеры/пользователи/вложения/volumes/Data Protection keys **не изменялись**
этим заданием. Собранные новые image tags не заменяют работающие containers. Stage5.1 migration и
функциональные mutations проверяются только на disposable PostgreSQL/localhost:18080. Не выполнялись
commit/push/reset/clean/checkout. После review/ручной приёмки предлагается commit
`feat: implement basic manager tasks`. Следующий план5.2 требует отдельного разрешения.

Дополнительная проверка новой browser fixture с нуля на18081 и WorkTasks smoke Passed. Оба
временных окружения удалены их штатным cleanup; основные3 контейнера healthy. Итоговый status:
51 файл (26 modified/25 new), staged0, main/HEAD1ae643c. Review ZIP вне Git, только source/docs/tests.


## 27. Основной localhost:8080 обновлён до Stage5.1 — 30.10.2026

Владелец прямо поручил применить миграцию к БД, чтобы текущая реализация работала на8080.
Это отдельное разрешение на основной Development deployment; не разрешение на commit/push,
не подтверждение независимого review/окончательной приёмки5.1 и не разрешение5.2.

- Начальный main/HEAD1ae643c7f7ef1697476862bd26de806fa944ffca;51 прежнее изменение Stage5.1.
  Все273 файла побайтно совпали с сохранённым schoolcrm-stage-5.1-review.zip. Пользовательские
  изменения не перезаписывались. Прежний ZIP сохранён как исходный снимок реализации28.10.2026.
- Compose config/build Passed. Первоначально3 healthy контейнера обслуживали4.4:9 migrations,
  последняя20261027052222_TicketAttachments, WorkTasks отсутствовала. Maintenance infinite dates=0.
- Сохранены IDs/image IDs/mounts прежних контейнеров и агрегированный fingerprint ключей без
  вывода содержимого. API кратковременно остановлен; PostgreSQL не останавливался/не пересоздавался.
- Создан защищённый pg_dump -Fc вне Git: `/Users/maksimbarannikov/.local/share/schoolcrm/backups/20261030-062331-before-work-tasks-021k0bp7/schoolcrm.dump` (338806 байт, directory0700/file0600).
  pg_restore --list подтвердил14 прежних TABLE DATA entries. Полное восстановление этого backup
  в данной операции не выполнялось. Index/snapshots/logs находятся только в защищённом каталоге.
- Явный `docker compose run --rm --no-deps schoolcrm-api --migrate-database` выполнен дважды:
  применена только20261028160510_WorkTasks; повтор: уже актуально. Всего10 migrations.
  После обоих запусков совпали count+агрегированные fingerprints всех14 прежних таблиц,
  включая Identity и bytea TicketAttachments, last_value/is_called TicketNumbers и Ticket Id+xmin.
  WorkTasks пуста;3 RESTRICT FK и DueDate=date подтверждены.
- `docker compose up -d --no-deps --no-build --wait schoolcrm-api schoolcrm-web` обновил только
  API/Caddy. Все3 сервиса healthy. DB container/mounts, API key mount и key-ring fingerprint
  идентичны прежним. Пользователи/пароли/роли/Tickets/comments/history/attachments не менялись.
- Основной HTTP smoke Passed: live/ready, API404/405, auth/CSRF, anonymous restrictions и SPA.
  WorkTasks list/detail/assignees/equipment anonymous401/no-store/ProblemDetails; OpenAPI содержит
  GET/POST/list/detail/lookups и ровно6 полей create request. /tasks/index/JS/CSS побайтно совпали
  с текущим web image и local dist. После HTTP прежние данные/sequence/xmin снова совпали.
- Код/зависимости/миграции не менялись:239 unit/219 PostgreSQL integration/353 frontend passed
  относятся к полной проверке той же реализации28.10.2026; повторный full suite не запускался.
  Рабочий login владельца/создание тестовых поручений в основной БД не выполнялись. Функциональные
  сценарии ранее прошли на disposable PostgreSQL/browser. Review/ручная приёмка5.1 ожидаются.
- В этом задании обновлена только документация deployment. Git commit/push/reset/clean/checkout
  не выполнялись; HEAD1ae643c сохранён. Stage5.2/5.3 не начаты.

Открыть http://localhost:8080/tasks и обновить старую вкладку ⌘⇧R. Manager видит «Мои поручения»,
Admin — «Назначенные мне». Исторические §26/README/исходный ZIP о основной схеме4.4 относятся к
первоначальной реализации до текущего отдельного поручения. Следующие migrations/updates основной
БД требуют нового разрешения. Production HTTPS/certificates/firewall/network/full restore остаются
отдельными условиями пилота.


## 28. Публикация Stage5.1 — разрешение владельца30.10.2026

После обновления основного8080 владелец прямо поручил опубликовать результат в
https://github.com/kartavy4/school-crm. Разрешены commit `feat: implement basic manager tasks` и
fast-forward публикация main. Это не заменяет review/ручную приёмку5.1 и не разрешает5.2.

Старт: main/HEAD/local origin/main1ae643c; GitHub compare→main identical,ahead0/behind0.51 изменение
соответствует прежней реализации5.1 и документации deployment: все source/test/migration файлы
побайтно совпали с проверенным ZIP, только5 deployment documents дополнены после него.
Рабочие данные/.env/backups/keys/credentials/runtime artifacts исключены.239 unit/219 PostgreSQL
integration/353 frontend — прежние успешные проверки той же реализации; основной migration/repeat/
data preservation/health/HTTP/assets Passed30.10.2026 — §27. Код для публикации не изменялся.

HTTPS Git без сохранённой авторизации и SSH без доверенного host key недоступны; используется
подключённый GitHub connector, с проверкой tree SHA и fast-forward expected head. Разрешены только
обычная публикация и согласование локального Git с опубликованным commit; force/reset/clean не нужны.
Статусы старых разделов «commit/push не выполнялись» описывают момент до текущего поручения.

## 29. Выполнение поручений и просрочка — Stage 5.2, 02.11.2026

**Уточнение от 14.11.2026.** Ниже исторический отчёт до deployment §30; актуальный review — §32,
актуальная доставка — §33. Изменения этапа зафиксированы commit `cd33138`; независимый code review
пройден 14.11.2026 без блокирующих замечаний. Ожидание ручной приёмки в этой строке отражает
состояние до смены правила доставки: по AGENTS §16.1 ручная приёмка больше не является условием.

**Implemented / Pending Independent Code Review.** Только назначенный Admin может менять рабочий
статус. API проверяет Identity, ресурс и CSRF; PostgreSQL xmin защищает от потери изменений.
При актуальной версии повтор текущего статуса не переписывает строку. Подтверждённое завершение
задаёт CompletedAt и снимает метку просрочки. GET и список в React используют школьную дату,
совместимые фильтры и серверную пагинацию/сортировку. Миграция не потребовалась.

Полные наборы: 292 unit, 231 PostgreSQL integration, 383 frontend; падений и пропусков нет.
[Контракты, результаты HTTP и браузерных сценариев, ограничения и checklist](../reports/STAGE_5_2_REPORT.md).
Основной Development сохранён на 5.1. Изменения 5.2 находятся в рабочем дереве main;
независимая проверка и ручная приёмка владельцем ожидаются. Stage 5.3 не начат.

## 30. Развёртывание Stage 5.2 на localhost:8080 — 02.11.2026

**Уточнение от 14.11.2026.** Раздел описывает развёртывание от 02.11.2026; повторная доставка
14.11.2026 по постоянному разрешению AGENTS §16.1 — §33. Приведённые ниже ожидания ручной
приёмки относятся к состоянию до смены правила.

По отдельному поручению владельца проверено основное окружение и разрешена публикация в
`kartavy4/school-crm`, ветка `main`. До развёртывания все 280 файлов рабочего дерева
побайтно совпали с переданным review-архивом. Базовый коммит — `57c9e3f`.

- Перед обновлением сделана резервная копия PostgreSQL в формате pg_dump -Fc вне Git, с доступом
  только владельцу. pg_restore --list прочёл архив (16 таблиц с данными). Полное восстановление
  в рамках этой операции не проверялось.
- Все 10 миграций исходников уже присутствовали в БД. Штатный `--migrate-database` завершился
  успешно без применения миграций. Последняя — `20261028160510_WorkTasks`.
- Собраны и заменены только API и веб-контейнер. PostgreSQL, его том и том ключей не пересоздавались.
  До и после совпали ключи Data Protection, отпечатки данных и xmin всех 16 таблиц,
  состояние последовательности TicketNumbers и история миграций.
- Три сервиса healthy. На 8080 прошёл HTTP smoke; OpenAPI содержит PUT статуса и новые фильтры,
  анонимные GET/PUT поручений возвращают 401/no-store. HTML /tasks и оба файла JS/CSS побайтно
  совпадают с проверенной frontend-сборкой. Рабочие учётные записи не использовались, тестовые
  поручения в основной БД не создавались.
- Исходники приложения совпадают с проверенным ZIP; после развёртывания уточнена документация.
  Результаты полных наборов для этих исходников — §29. Stage 5.3 не начат.

## 31. Рабочие роли OpenCode — 14.11.2026

Добавлены проектные профили `schoolcrm-architect` (основной агент: планирование, делегирование,
review без прямого редактирования) и `schoolcrm-developer` (подагент на прямом провайдере
`minimax/MiniMax-M3.1-Flash`). `opencode.jsonc` задаёт профиль архитектора по умолчанию для новых
сессий; модель основного чата остаётся выбранной пользователем. Процесс описан в
[docs/development/OPENCODE_WORKFLOW.md](../development/OPENCODE_WORKFLOW.md).

Код приложения, AGENTS.md, бизнес-требования, архитектура, зависимости и основная БД не менялись.
На момент этого раздела Stage 5.2 ожидал review/приёмки; результат независимого code review —
§32, доставка 14.11.2026 — §33. Stage 5.3 не разрешён. Каталог OpenCode подтвердил
идентификатор модели MiniMax. CLI `opencode` отсутствует в PATH этой shell-среды; загрузка профилей
основного агента через интерфейс пока не проверена. JSON конфигурации и YAML frontmatter обоих
профилей успешно разобраны Ruby JSON/YAML; проверены режимы, форма permission rules и прямой model ID.
`git diff --check` прошёл. Выполнен короткий вызов подагента `schoolcrm-developer` с явно указанной
`minimax/MiniMax-M3.1-Flash`: ответ получен, инструменты и файлы подагентом не использовались.
Это проверка связи, не проверка реализации, разрешений или качества review.
Наборы приложения не перезапускались: изменена только организация работы и документация.
Commit/push не выполнялись.

## 32. Независимый Code Review Stage 5.2 — 14.11.2026

**Independent Code Review Passed / Pending Owner Acceptance.** Проверяемый commit `cd33138`
(`feat: add task execution and overdue tracking`), baseline `57c9e3f`, ветка `main`. Область —
36 файлов этапа и связанные auth/cache/data patterns. Полный отчёт:
[docs/reports/STAGE_5_2_REVIEW.md](../reports/STAGE_5_2_REVIEW.md).

**Уточнение от 14.11.2026.** Раздел описывает состояние на момент review, до изменения рабочего
процесса. Актуальный статус — §33: review пройден, доставка в основной Development выполнена,
GitHub-авторизация готова и `origin/main` совпадает с локальным `main` на `cd33138`. Ожидание
ручной приёмки и отсутствие обновления основной БД ниже — исторические факты этого review, они
не подменяются последующей доставкой.

### Результат review

Блокирующих дефектов не обнаружено; новых функциональных code fixes не потребовалось. Статически
проверены: права и границы ролей (PUT только назначенному Admin; Manager+Admin — только личные
назначения; manager-controlled поля не принимаются), CSRF/строгий JSON/сессия/ownership, переходы
статусов и UTC `CompletedAt`, `xmin` update predicate и no-op `FOR SHARE` recheck, школьный часовой
пояс/DateOnly/единое SQL-выражение просрочки, AND-фильтры/count/sort/стабильные страницы/проекции,
свежий CSRF/отсутствие повторов/submit guard, явный refresh после 409 и неопределённого исхода,
identity scoping/очистка кеша/отсечение поздних ответов, отсутствие новой физической миграции.

### Новые проверки

| Команда / проверка | Результат |
|---|---|
| `dotnet restore backend/SchoolCRM.slnx --locked-mode` | Passed |
| `dotnet build backend/SchoolCRM.slnx --no-restore` | Passed, 0 warnings / 0 errors |
| `node scripts/test-backend.mjs` | Passed: 292 unit + 231 PostgreSQL integration, 0 failed / 0 skipped; выделенная временная PostgreSQL, cleanup выполнен |
| `npm ls --depth=0` | Passed; `npm ci` не запускался |
| `npm run build` | Passed (включает `tsc --noEmit`); JS 1451.60 kB / gzip 450.86 kB, известный chunk warning |
| `npm audit` | Passed, 0 vulnerabilities |
| `docker compose config --quiet` | Passed |
| `docker build --target runtime -t schoolcrm-stage52-review-api-20261114 ...` | Passed с cached layers; отдельный review-тег, основные контейнеры не заменялись |
| `docker run --rm --network none --read-only ...` | Passed: tzdata, сборка API, non-root. Приложение не запускалось — не HTTP/health smoke |
| `git diff 57c9e3f cd33138 --check` | Passed |

Frontend: **первый** полный `npm test` — 380 passed / 3 failed по таймауту 5000 ms (0 skipped,
22 files, 197.07 sec) во время параллельных Docker/backend-проверок; падали прежние cases
EquipmentSearch (строки 105, 132) и TicketAttachments (`creation partial failure: true`, строка 101).
Тесты Stage 5.2 прошли. Прогон сохраняется как неуспешный; связь с параллельной нагрузкой
правдоподобна, но не доказана, таймауты/assertions/конфигурация не менялись. Изолированный повтор
двух файлов (`--maxWorkers=1`) — Passed 36/36, 32.65 sec. Финальный полный `npm test` без
параллельной нагрузки — Passed 22/22 files, 383/383 tests, 0 failed / 0 skipped, 77.78 sec,
штатные 2 workers без изменения конфигурации.

### Ограничения

HTTP/browser smoke не выполнялся; основное Development окружение и БД не обновлялись, миграции и
CLI-мутации не выполнялись; рабочие пользователи/данные/volumes не использовались. Production
HTTPS/сертификаты/firewall/backup-restore/нагрузка/школьная сеть не проверялись. Ручная приёмка
владельцем не выполнена: сценарии неопределённого ответа и школьной полуночи проверены только
автоматизированными тестами. Причина падений первого frontend-прогона не установлена. Документ
не утверждает полное покрытие или полную безопасность. Stage 5.3 не начат и не разрешён.

### Следующее действие

Ручной checklist владельца и решение по этапу: приёмка либо замечания. Stage 5.3 автоматически
не начинать. Код, тесты, зависимости, конфигурация и основная БД не менялись; commit/push не выполнялись.

**Уточнение от 14.11.2026.** Этот пункт отражал состояние до смены рабочего процесса. Сейчас
актуальный план — §33: публикация и доставка уже выполнены, ручная проверка необязательна и не
блокирует завершение. Следующий шаг — отдельное задание владельца на Stage 5.3; автоматически
не начинать.

## 33. Постоянное разрешение AGENTS §16.1, доставка и публикация Stage 5.2 — 14.11.2026

**Completed — automated verification, review, local delivery and publication passed; manual check
optional.**
Владелец изменил рабочий процесс: ручная приёмка больше не является условием доставки.
Постоянное разрешение AGENTS.md §16.1 (14.11.2026) допускает после успешных применимых builds/tests
и review без блокирующих findings выполнить backup, штатную безопасную миграцию, обновить основной
localhost:8080, проверить health/HTTP/assets, затем создать commit и выполнить обычный push — без
отдельного разрешения и без ожидания ручной приёмки. Отсутствие ручной проверки не является
блокером; сама ручная проверка не выполнялась и не заявляется выполненной. Следующий этап (5.3)
по-прежнему требует отдельного разрешения владельца.

### Исходное состояние

- `origin` = `https://github.com/kartavy4/school-crm.git`; ветка `main`, HEAD `cd33138`
  (`feat: add task execution and overdue tracking`). Код не менялся с проверенного `cd33138`.
- Все прежние незакоммиченные изменения (настройка OpenCode и review 5.2) сохранены.
- Наборы тестов **не перезапускались**: полные 292 unit / 231 PostgreSQL integration /
  383 frontend уже успешно выполнены в предыдущем review этой же сессии (§32). Первый полный
  frontend-прогон (380 passed / 3 таймаута) и изолированный повтор 36/36 сохранены как
  неуспешный и уточняющий результат. Эта документационная итерация и доставка не выдаются за
  новый прогон тестов.
- `docker compose config --quiet` — Passed; `docker compose build schoolcrm-api schoolcrm-web` —
  Passed с кешированными слоями (не новый `npm ci` и не полный прогон тестов).

### Схема основной БД

10 миграций совпали с исходниками, последняя — `20261028160510_WorkTasks`. Pending-миграций нет,
новая миграция не создавалась. `--migrate-database` выполнен в каждом цикле дважды; все запуски —
успешный no-op «no migrations applied, up-to-date» (4 запуска за два цикла).

### Цикл 1 — backup, миграция, сохранность, smoke

- API кратковременно остановлен; PostgreSQL не останавливался и не пересоздавался.
- Защищённый backup `pg_dump -Fc`:
  `~/.local/share/schoolcrm/backups/20261113-220705-before-verified-delivery-z544afq5/schoolcrm.dump`
  (каталог 0700, файл 0600), архив проверен `pg_restore --list` — Passed. Полное восстановление
  не проверялось. Backup сохранён.
- До/после совпали count, агрегированные отпечатки и row `xmin` 16 таблиц (включая
  `__EFMigrationsHistory`), а также `TicketNumbers` `last_value`/`is_called`. Значения записей,
  пароли и секреты не выводились.
- `docker compose up -d --no-deps --no-build --wait schoolcrm-api schoolcrm-web` — Passed.
  **Уточнение по результату дополнительной проверки:** первый `up` сохранил прежние
  API/web-контейнеры, хотя исходники 5.2 и assets уже совпадали. Поэтому весь безопасный цикл
  (backup → миграция → проверка сохранности → smoke) был выполнен повторно.
- `node scripts/smoke.mjs` на основном 8080 — Passed: live/ready, auth-CSRF 401, API 404/405,
  OpenAPI, SPA assets. Дополнительно: OpenAPI содержит `PUT /api/work-tasks/{id}/status` и
  `priority`/`dueFrom`/`dueTo`/`overdueOnly`/`sort`; анонимные GET/PUT work-tasks — 401/no-store;
  HTML `/tasks` и JS/CSS побайтно совпали с `frontend/dist`; повторный снимок после HTTP совпал.
  Рабочие учётные записи не использовались, тестовые operational records не создавались.

### Цикл 2 — force-recreate только API/web и финальная проверка

- Диагностика: первый `up` не пересоздал контейнеры API/web. Принято решение пересоздать
  **только** `schoolcrm-api` и `schoolcrm-web` из текущих build-образов; БД, её контейнер и
  mounts не трогались. Ценных данных не удаляли: database volume, key ring и контейнер
  PostgreSQL сохранены.
- Финальный backup `pg_dump -Fc`:
  `~/.local/share/schoolcrm/backups/20261113-220940-before-verified-delivery-mtmtynpt/schoolcrm.dump`
  (каталог 0700, файл 0600) — основной для этой доставки; `pg_restore --list` — Passed.
  Полное восстановление по-прежнему не проверялось. Evidence-файл `delivery.json` лежит в том же
  каталоге, вне Git, и не коммитится.
- CLI-миграция выполнена дважды, оба запуска — успешный no-op.
- Финальная команда:
  `docker compose up -d --no-deps --no-build --force-recreate --wait schoolcrm-api schoolcrm-web`
  — Passed, 3 сервиса healthy.
- API и web действительно пересозданы из текущих образов; совпадение подтверждено
  `docker image inspect`: API `sha256:09de8ed71d62b92b30baa614aa69469a2f4f8b528d1e9ce051afb84a036e36e2`,
  web `sha256:04c00e18881824504fa6d2c0369b1c3a494cab8264e262118b30ebd24a5ef33e`.
- Контейнер PostgreSQL и его mounts сохранены (контейнер БД работает около двух недель);
  business data, `xmin` 16 таблиц, `TicketNumbers` sequence, история миграций и keys не изменились.
- `node scripts/smoke.mjs`, контракты work-tasks и побайтное совпадение HTML/JS/CSS — снова Passed.

### Публикация в GitHub — выполнена

Публикация текущей доставки **успешно завершена** обычным fast-forward push:

- LOCAL commit `ce604cf69d9dae68f2a6f6480bf65a9fb9f10b9d`
  (`chore: configure OpenCode roles and automate verified local delivery`) — 11 согласованных
  MD/OpenCode-конфигурационных файлов; код, миграции, тесты и зависимости не менялись;
- `git push origin main` — Passed: `cd33138..ce604cf main->main` (обычный fast-forward, без
  force-push и без перезаписи удалённых изменений);
- `git ls-remote origin refs/heads/main` — подтверждён полный SHA
  `ce604cf69d9dae68f2a6f6480bf65a9fb9f10b9d`;
- независимая проверка `gh api repos/kartavy4/school-crm/commits/main` — тот же SHA и то же
  сообщение коммита (двойная верификация).

История авторизации (14.11.2026, **устранена**): прежние неуспешные попытки — `git ls-remote`
по HTTPS `unable to get password from user`, SSH с проверенным host key
`Permission denied (publickey)`, недоступность GitHub connector/MCP; затем успешный web-flow
GitHub CLI, `gh auth setup-git --hostname github.com` — Passed, `gh api repos/kartavy4/school-crm`
подтвердил `can_push: true` и `default_branch: main`, `git fetch origin main` — Passed,
`git rev-list --left-right --count HEAD...origin/main` = `0 0` до push. Эти записи сохранены
как историческая последовательность; текущий статус — **published**.

### Намеренное локальное изменение `opencode.jsonc`

Во время сессии в `opencode.jsonc` появилось локальное разрешение global allow-all. Владелец был
явно опрошен и выбрал **сохранить локально, но не публиковать**. Координатор частично застейджил
исходный конфиг без раздела `permissions`, поэтому commit `ce604cf` allow-all **не содержит**.
Рабочее дерево `opencode.jsonc` остаётся изменённым намеренно — это единственный ожидаемый
dirty-файл. Его следует сохранять локально: не включать в коммиты и не менять без отдельного
согласования. Решение принято владельцем явно и выполнено координатором.

### Ограничения

- Ручная проверка владельцем не выполнялась; по §16.1 это не требуется и не является блокером.
- Полное восстановление backup не проверялось (`pg_restore --list` не равно restore).
- Production HTTPS/сертификаты/firewall/школьная сеть, репрезентативная нагрузка и работа с
  реальными данными не проверялись.
- Код приложения, тесты, зависимости и конфигурация не менялись. `AGENTS.md`,
  `.opencode/agents/*` и `opencode.jsonc` изменены основным агентом по прямому поручению
  владельца — это отдельное разрешённое изменение рабочего процесса, не часть Stage 5.2.
  REQUIREMENTS.md и ARCHITECTURE.md не менялись.
- `opencode.jsonc` в рабочем дереве остаётся изменённым намеренно: локальный global allow-all
  сохранён по прямому решению владельца и исключён из Git (см. подраздел выше). Это единственный
  ожидаемый dirty-файл; код приложения, миграции и деплой от него не зависят.

## 34. Разрешения shell в профилях OpenCode — 14.11.2026

**Документационная итерация.** По прямому поручению владельца в
`.opencode/agents/schoolcrm-architect.md` и `.opencode/agents/schoolcrm-developer.md` единственное
правило `shell: "*"` переведено с `effect: ask` на `effect: allow`, чтобы согласованные команды
выполнялись без повторных запросов разрешения. В тела обоих профилей добавлено указание выполнять
согласованные команды без повторных вопросов, а реальные неоднозначности, новый scope и блокеры
авторизации обрабатывать честно. Остальные ролевые запреты сохранены: архитектор — `edit: deny`
(кроме оговорённых владельцем AGENTS.md и профилей OpenCode), оба — `subagent: deny` (кроме
`schoolcrm-developer` у архитектора) и запрет читать или выводить секреты, `.env` и реальные
персональные данные. Несогласованные изменения ТЗ по-прежнему согласуются с владельцем.

Статическая проверка (14.11.2026): Ruby `JSON.parse` локального `opencode.jsonc` и
`YAML.safe_load` frontmatter обоих профилей — PASSED; последний matching rule (общие правила +
профиль) даёт `shell: allow` в обоих профилях для `git status --short`, `npm test`,
`dotnet build backend/SchoolCRM.slnx`, `docker compose config --quiet`, `git push origin main`.
`ask` в профилях не остался; `edit: deny` архитектора, `subagent: deny` и прямая MiniMax-модель
разработчика сохранены, локальные user permissions — exact global allow-all; `git diff --check`
PASSED, `git diff` подтвердил неизменность кода, конфигов БД, AGENTS.md, README и ROADMAP. Это
проверка эффективных правил, а не доказательство UI-промптов или hot reload.

Код приложения, зависимости, основная БД, миграции и деплой не менялись: это настройка OpenCode,
а не runtime SchoolCRM. Наборы тестов (292 unit / 231 PostgreSQL integration / 383 frontend) не
перезапускались — они успешно прошли между задачами и не доказывают поведение разрешений в UI.
Локальный `opencode.jsonc` с global allow-all оставлен без изменений по решению владельца и в Git
не публикуется. Уточнения — [docs/development/OPENCODE_WORKFLOW.md](../development/OPENCODE_WORKFLOW.md). Commit/push и
доставку выполняет архитектор по AGENTS.md §16.1; Stage 5.3 не начат и не разрешён.

## 35. Stage 5.3 — контроль руководителя, комментарии и история, 14.11.2026

**Completed — Verified / Independent Review Passed / Locally Delivered / Published.**
Владелец разрешил следующий этап после 5.2. Реализация выполнена прямым MiniMax-разработчиком,
основной агент независимо проверил actual diff, вернул замечания и проверил исправления.
Технические контракты — [docs/reports/STAGE_5_3_REPORT.md](../reports/STAGE_5_3_REPORT.md), полный review,
первые failed runs и таймауты делегирования — [docs/reports/STAGE_5_3_REVIEW.md](../reports/STAGE_5_3_REVIEW.md).

### Реализация и проверка

- Создавший Manager управляет приоритетом/календарным сроком/назначением активного Admin и
  отменяет активное поручение. Completed не отменяется и не переоткрывается; неизменённый
  неактивный исполнитель не мешает правке остальных полей. Версия обязательна, no-op не пишет.
- Creator-Manager и текущий assigned-Admin читают/добавляют append-only комментарии и читают
  историю; после переназначения прежний исполнитель теряет доступ. Комментарий не меняет parent
  xmin/UpdatedAt. История типизирована, атомарна, одно событие на изменённое поле, без backfill.
- Сохранены ownership/CSRF/Identity/no-store/строгие DTO, серверные UTC/DateOnly и пагинация.
  Parent→candidate locks и ownership recheck проверены настоящими гонками обеих очередностей;
  ошибки записи истории откатывают parent UPDATE. React использует общий ref guard, draft-version,
  явный успешный refresh после 409/unknown, сохранение draft при transient GET error и cache cleanup.
- Независимый финальный `node scripts/test-backend.mjs`: **309 unit + 264 PostgreSQL integration
  passed, 0 failed / skipped**. `npm test`: **419 frontend passed**, 23 файла, без пропусков и
  падений. Backend/frontend builds, locked restore, audit 0, Compose config/build — passed.
- Четыре HTTP suites на disposable localhost:18083 прошли: базовые Tasks, execution, control
  и общий smoke. Известные fixture passwords не обнаружены в API logs, временный проект удалён.
  API/web проверены только на вымышленных данных; рабочая identity владельца не использовалась.

### Доставка в основной localhost:8080 — выполнена

- До миграции проверены десять прежних migration IDs и ровно одна pending аддитивная
  `20261114055509_TaskCommentsAndHistory`. Прежние migrations не изменялись.
- API кратковременно остановлен, PostgreSQL не останавливался и не пересоздавался. Защищённый
  `pg_dump -Fc` сохранён вне Git:
  `~/.local/share/schoolcrm/backups/20261114-114450-before-stage53-c1wzxi1r/schoolcrm.dump`
  (344054 байта, каталог 0700 / файл 0600). `pg_restore --list` прочёл архив, полное восстановление
  этого backup не выполнялось. CLI logs/fingerprints/evidence защищены в том же каталоге.
- Штатный `docker compose run --rm --no-deps -T schoolcrm-api --migrate-database` применил
  только новую миграцию, повторный запуск — успешный no-op. Схема теперь на 11 миграциях;
  новые TaskComments/TaskHistoryEntries пусты, вымышленных ретроспективных событий нет.
- До/после совпали агрегированные поля/count/xmin всех 15 старых business/Identity-таблиц,
  прежние строки истории миграций и TicketNumbers. Содержимое записей/секреты не выводились.
- Пересозданы **только API/web** из текущих образов (`--no-deps --no-build --force-recreate
  --wait`), ID PostgreSQL container, database mounts, Data Protection mounts и key ring сохранены.
  Все три сервиса healthy; отдельно подтверждено совпадение running API/web image IDs с built images.
- На основном 8080 прошли общий smoke, все новые OpenAPI operations, anonymous 401/no-store;
  HTML `/tasks` и JS/CSS побайтно совпали с проверенной `frontend/dist`. Повторный snapshot
  после HTTP подтвердил неизменность прежних данных. Evidence: `delivery.json` рядом с backup.

### Git и ограничения

Исходный main — `cfd6fc2ca614836b75b140fe37d2d104f97d062c`. Remote проверен:
`https://github.com/kartavy4/school-crm.git`, main без divergence перед публикацией.
Реализация опубликована commit **`1fcdb4dbda4d553758fa1e25b0e838c60e50f13e`**
(`feat: add manager task control, comments and history`, 48 согласованных файлов). Обычный
fast-forward `git push origin main` прошёл: `cfd6fc2..1fcdb4d main -> main`. `git ls-remote`
и независимый `gh api repos/kartavy4/school-crm/commits/main` подтвердили тот же полный SHA.
Последующее документальное уточнение результата не меняет проверенный runtime-код.
Локальный `opencode.jsonc` сохранён побайтно и исключается из публикации. Runtime/build/test
исходники сверены с manifest 288 файлов; постоянные инструкции, требования, архитектура и
зависимости не менялись.

Ручная проверка владельцем optional, не выполнялась; browser business-сценарии не выполнялись.
Production/LAN/TLS/firewall, реальные данные, репрезентативная нагрузка и полный restore backup
не проверены. Старые неуспешные прогоны не скрываются. Stage 6 не разрешён и не начинается.

## 36. Разделение труда MiniMax-first — 14.11.2026

**Документационная workflow-итерация. Не Stage 6, бизнес-код не менялся.**
Задача владельца: сократить расход OpenAI за счёт передачи MiniMax большей рутины, включая
commit/push/deploy, и закрепить это в документации. По прямому разрешению владельца **архитектор**
изменил AGENTS.md (новая §2.1 «MiniMax-first execution and OpenAI budget» и уточнение §16.1) и
оба профиля OpenCode; эти правки в задачу разработчика не входили и им не редактировались.
Разработчик (прямой MiniMax) согласовал с новой политикой документацию: `docs/OPENCODE_WORKFLOW.md`,
`README.md`, `PROJECT_STATE.md`, `NEXT_STEPS.md`.

### Что закреплено

- Основной объём исполнения по умолчанию у прямого MiniMax-разработчика: исследование
  репозитория, диагностика логов, реализация, тесты, документация, а после явного разрешения
  архитектора на проверенный actual source — точечный Git commit/push и типовая локальная
  доставка на localhost:8080 (backup, явная миграция или успешный no-op, health/HTTP/assets).
- За архитектором: scope, архитектурные решения, независимый review **actual diff**, разрешение
  доставки с точным allowlist и точечная проверка доказательств. Рутинные полные прогоны без
  изменения исходников не дублируются; одно bounded end-to-end задание, переиспользование сессии
  разработчика, замечания одним пакетом, короткий evidence-report вместо полных логов.
- Тесты, security и gates §16.1 **не ослаблены**. Разработчик не одобряет собственные изменения за
  архитектора; запрещены force push, destructive-операции, реальные данные, LAN/Production и старт
  следующего этапа. Оценки экономии токенов не заявлены: usage не измерялся.

### Фактические проверки (14.11.2026, статические)

- `git diff --check` по всему рабочему дереву — **PASSED**, whitespace-ошибок нет.
- Ruby `YAML.safe_load` frontmatter обоих профилей — **PASSED**: `schoolcrm-architect`
  (`mode: primary`) — `shell * => allow`, `subagent * => deny`, `subagent schoolcrm-developer =>
  allow`, `edit * => deny` с оговорёнными исключениями на AGENTS.md, `.opencode/agents/*.md`,
  `opencode.jsonc`; `schoolcrm-developer` (`mode: subagent`) — `model:
  minimax/MiniMax-M3.1-Flash` (прямая MiniMax-модель **не изменена**), `shell * => allow`,
  `subagent * => deny`, `edit` для AGENTS.md/REQUIREMENTS.md/ARCHITECTURE.md/`opencode.json*`/
  `.opencode/**` — `deny`. Форма frontmatter не менялась, ключи `description`/`mode`/`model`/
  `permissions` прежние.
- `git status`/`git diff --stat`: изменены только AGENTS.md, два профиля OpenCode, локальный
  пользовательский `opencode.jsonc` (его содержимое не читалось, не менялось и не публикуется) и
  четыре документационных файла этой итерации. Код приложения, backend, frontend, зависимости и
  схема БД не менялись.
- Наборы тестов **не перезапускались**: 309 unit / 264 PostgreSQL integration / 419 frontend —
  это исторические результаты §35, а не новые прогоны; они не выдаются за выполненные сейчас.

### Доставка по AGENTS §16.1 — выполнена (14.11.2026)

Доставку этой workflow-only итерации выполнил прямой MiniMax-разработчик после одобрения
архитектора — по новой политике AGENTS §2.1.

- Архитектор просмотрел actual diff всех семи файлов; блокирующих замечаний нет. Согласованный
  allowlist: `AGENTS.md`, `.opencode/agents/schoolcrm-architect.md`,
  `.opencode/agents/schoolcrm-developer.md`, `docs/OPENCODE_WORKFLOW.md`, `README.md`,
  `PROJECT_STATE.md`, `NEXT_STEPS.md`. Локальный `opencode.jsonc` остался вне коммита и публикации.
- **Защищённый backup основной БД вне Git:**
  `~/.local/share/schoolcrm/backups/20261114-120104-before-workflow-docs-delivery-qv02jq9r/schoolcrm.dump`
  (354995 байт, каталог 0700 / файл 0600). `pg_restore --list` прочитал архив и подтвердил записи
  TABLE DATA; полное восстановление этого backup не выполнялось.
- **Миграции:** 11 применённых ID совпали с исходными файлами миграций (последний —
  `20261114055509_TaskCommentsAndHistory`). Штатный `--migrate-database` выполнен дважды: обе
  попытки — успешный no-op, список применённых миграций не изменился. Лишняя миграция не
  создавалась и не применялась.
- **Сохранность данных:** снимок 18 таблиц (включая `TaskComments` и `TaskHistoryEntries`),
  значений `xmin` и sequence `TicketNumbers` до и после доставки совпал побайтно. Контейнеры
  PostgreSQL и web не пересоздавались, mounts и Data Protection key ring не изменились. API был
  остановлен только на время согласованного backup и затем запущен **тот же** контейнер, без
  пересборки и без recreate. Исходники приложения побайтно не менялись, поэтому app build и
  полные наборы тестов не перезапускались.
- **Health/HTTP/assets:** все три сервиса healthy; `node scripts/smoke.mjs` на 8080 — все
  проверки PASS (live/ready, OpenAPI, анонимные endpoints и CSRF-отказ, 404/405, SPA fallback);
  отдаваемые HTML/JS/CSS побайтно совпали с текущей `frontend/dist`.
- **Git:** точечный `git add` строго по allowlist, `git diff --cached --check` и проверка списка
  staged-файлов, локальный commit и обычный fast-forward push в
  `https://github.com/kartavy4/school-crm:main`; remote подтверждён `git ls-remote`. Полный SHA
  приведён в финальном отчёте итерации — в документ он намеренно не вносится.

### Ограничения

- Выбор основного профиля в интерфейсе, фактическое отсутствие диалогов подтверждения и hot
  reload профилей наблюдением не подтверждены (CLI `opencode` недоступен в PATH shell-среды) —
  см. §34 и `docs/development/OPENCODE_WORKFLOW.md`.
- Разделение OpenAI/MiniMax по контексту не измерялось: числовые обещания экономии не даются.
- Stage 6 не разрешён и не начинается; ROADMAP, REQUIREMENTS и ARCHITECTURE не менялись.

## 37. Компактный переключатель «Только просроченные» на /tasks — 15.11.2026

**Небольшая UI-итерация по жалобе владельца. Не этап, не Stage 6.** Изменены только frontend: разметка
одной подписи в `WorkTasksPage` и два локальных CSS-правила. Backend, API, схема БД, зависимости,
AGENTS/REQUIREMENTS/ARCHITECTURE и локальный `opencode.jsonc` не менялись.

### Причина

`.task-filters label` — колоночный flex-контейнер (`display: flex; flex-direction: column`) с
`align-items` по умолчанию `stretch`. Переключатель Ant Design — flex-элемент этой подписи, поэтому он
растягивался по её ширине, то есть по ширине текста «Только просроченные» (~150 px), вместо
собственной естественной ширины (`switchTrackMinWidth` = handleSize×2 + padding×4 = 44 px при токенах
темы по умолчанию). Соседние `Select` (190 px) и `DatePicker` имели собственную ширину и не страдали.

### Исправление (локальное)

- `WorkTasksPage.tsx`: подписи переключателя добавлен класс `task-filter-switch`.
- `styles.css`: `.task-filters .task-filter-switch { align-items: flex-start; }` — переключатель
  занимает естественную ширину 44 px; `.task-filters .task-filter-switch .ant-switch { margin-bottom: 5px; }`
  — вертикальное выравнивание по центру относительно соседних контролов высотой 32 px.

Глобальных правил `.ant-switch` нет, панель фильтров в целом не переделывалась, поведение фильтра,
запросы к API, подписи, доступное имя (`aria-label`), клавиатурное управление и область нажатия
не менялись.

### Фактически выполненные проверки (15.11.2026)

| Проверка | Результат |
|---|---|
| `npx vitest run src/features/tasks` | **105 passed, 0 failed** (5 файлов: 100 прежних + 5 новых в `TaskFilterLayout.test.tsx`) |
| `npm run typecheck` | Passed |
| `npm run build` | Passed; JS 1466.04 kB / 453.91 kB gzip, прежнее предупреждение о размере чанка |
| Измерение в реальном браузере на изолированной фиктивной фикстуре (headless Chrome) | Passed: после правки переключатель 44×22 px, контрольный замер без правки (align-items: stretch) — 149.97×22 px |
| Соседние контролы и перенос на узком экране | Select 190 px, DatePicker 137 px без изменений; при ширине окна 320 px переключатель 44×22 px, `scrollWidth == clientWidth` |

Новый `TaskFilterLayout.test.tsx` покрывает: наличие локального класса и подписи, переключение
фильтра мышью и клавишей Space (параметр `overdueOnly` уходит на сервер), сброс фильтров и правило
«правка остаётся локальной» (в `styles.css` нет глобальных правил для `.ant-switch`).

Backend-наборы не перезапускались: код сервера, API и схема не менялись. In-app браузер OpenCode в
сессии не подключался, поэтому измерения выполнены в headless Chrome на временной фикстуре с
вымышленными данными и заглушенным транспортом (без БД и реальных учётных записей); временные файлы
фикстуры удалены, в коммит не входят.

### Доставка по AGENTS §16.1 — выполнена (15.11.2026)

- **Review и разрешение:** архитектор просмотрел actual diff (2 изменённых frontend-файла и новый
  тестовый файл); блокирующих замечаний нет. Разрешена доставка с allowlist из пяти файлов:
  `frontend/src/features/tasks/components/WorkTasksPage.tsx`, `frontend/src/styles.css`,
  `frontend/src/features/tasks/components/TaskFilterLayout.test.tsx`, `PROJECT_STATE.md`,
  `NEXT_STEPS.md`. Локальный `opencode.jsonc` сохранён вне коммита и публикации.
- **Ожидающие миграции:** read-only сверка 11 файлов миграций в исходниках с таблицей
  `__EFMigrationsHistory` основной БД — полное совпадение, pending-миграций нет. Штатный CLI
  `--migrate-database` **не выполнялся** (no-op не заявляется как выполненный), новая миграция не
  создавалась, схема и данные не изменялись.
- **Защищённый backup вне Git:** `~/.local/share/schoolcrm/backups/20261115-054845-before-tasks-switch-ui-2c02c7/schoolcrm.dump`
  (354995 байт, каталог 0700 / файл 0600). `pg_restore --list` прочитал архив: 130 записей TOC,
  формат CUSTOM. Полное восстановление не выполнялось.
- **Обновление только web:** `docker compose up -d --no-deps --build --wait schoolcrm-web` — пересобран
  только web-образ (штатная сборка внутри контейнера: `npm ci` + `npm run build`) и пересоздан только
  web-контейнер: ID `f8ae461c64d6` → `5c0ed2f816be`, образ `sha256:565e8026…` → `sha256:70356369…`.
  API (`6aac1ec896cc`) и PostgreSQL (`5d5d3793cacd`) не пересоздавались, время их запуска прежнее;
  volumes `schoolcrm_postgres-data` и `schoolcrm_data-protection-keys` и их mounts не изменились.
  Учётные записи и пользовательские данные не использовались, обращений к business-API не было.
- **Health/HTTP/assets:** все три сервиса healthy; `node scripts/smoke.mjs` на 8080 — все проверки PASS
  (live/ready, OpenAPI, анонимные endpoints и CSRF-отказ, 404/405, SPA fallback, включая `/tasks`).
  Отдаваемые `index.html`, JS и CSS побайтно совпали с `frontend/dist` (sha256 `c9378d70…`, `6a16dc11…`,
  `c695160a…`), в отдаваемом CSS присутствуют правила `.task-filter-switch{align-items:flex-start}` и
  `.task-filter-switch .ant-switch{margin-bottom:5px}`.
- **Git:** точечный `git add` строго по allowlist, `git diff --cached --check` и проверка списка
  staged-файлов, локальный commit `fix: show compact overdue switch in tasks filters` и обычный
  fast-forward push в `https://github.com/kartavy4/school-crm:main`; remote подтверждён `git ls-remote`.
  Полный SHA приведён в финальном отчёте итерации — в документ он намеренно не вносится.

### Ограничения

- Ручная проверка владельцем на localhost:8080 не выполнялась и по AGENTS §16.1 не требуется.
- Stage 5 завершён; Stage 6 не разрешён и не начинается.

## 38. Stage 6 — панель работы и история действий, 15.11.2026

**Completed: реализовано, проверено, независимо reviewed архитектором, доставлено на localhost:8080
и опубликовано (15.11.2026).** Stage 7 не разрешён и не начинается автоматически.

Владелец разрешил Stage 6 отдельным заданием 15.11.2026. Панель реализована поверх существующих
модулей Tickets и Tasks: новых таблиц, счётчиков, хранилища аудита и зависимостей нет; схема БД
не менялась, новая миграция не создавалась.

- Пять read-only endpoint-ов: `GET /api/dashboard/admin`, `/api/dashboard/admin/work`,
  `/api/dashboard/admin/history`, `/api/dashboard/manager`, `/api/dashboard/teacher`.
- Панель администратора: все заявки школы и **только поручения, назначенные текущему Admin**;
  единый список активной назначенной работы с сортировкой по приоритету и сроку; история
  значимых действий (все заявки + назначенные Admin поручения).
- Панель руководителя: только собственные поручения (активные, просроченные, выполненные, всего,
  распределение по приоритетам). Панель преподавателя: только собственные заявки, последние
  изменения статусов, быстрое создание обращения.
- Дополнительная роль не расширяет область своей панели; Admin не видит чужие поручения; после
  переназначения поручения прежний исполнитель теряет видимость его истории.
- Объединение заявок и поручений выполняется в базе (`UNION ALL` с `ORDER BY … LIMIT/OFFSET`),
  серверная пагинация полная, `totalCount` отражает весь видимый набор.
- Главная страница теперь панель работы; для мультиролевых пользователей — отдельные вкладки ролей;
  техническая проверка состояния сервисов оставлена небольшой карточкой.
- Зафиксированный пробел: событие «изменение связанных устройств» в истории заявки не фиксируется —
  такого endpoint-а у заявки нет.

Фактические проверки (323 unit + 286 PostgreSQL integration + 441 frontend, все passed без пропусков),
исправления по замечаниям независимого review, первые неуспешные прогоны и ограничения —
[docs/reports/STAGE_6_REPORT.md](../reports/STAGE_6_REPORT.md).

## 39. Доставка и публикация Stage 6 — 15.11.2026

Выполнено по AGENTS §16.1 после одобрения архитектором actual diff.

- **Review:** блокирующих замечаний нет; независимый frontend-прогон архитектора — 441/441.
- **Миграции:** Stage 6 не добавляет миграций. Read-only сверка 11 файлов миграций с
  `__EFMigrationsHistory` основной БД — совпадение полное, pending-миграций нет; CLI
  `--migrate-database` **не выполнялся**, схема и данные не менялись.
- **Backup:** `~/.local/share/schoolcrm/backups/20261115-123632-before-stage6-a418bd0/schoolcrm.dump`
  (каталог 0700, файл 0600, 354 995 байт, custom-формат), проверен `pg_restore --list` в одноразовом
  контейнере: 130 записей TOC, ошибок нет. Восстановление не выполнялось.
- **Окружение:** пересозданы только api (`6aac1ec896cc` → `abb3cc0d4d3e`) и web (`5c0ed2f816be` →
  `73449dde4a23`), оба healthy. PostgreSQL-контейнер не пересоздавался (`5d5d3793cacd`), volumes
  `schoolcrm_postgres-data` и `schoolcrm_data-protection-keys` и mounts не изменились; агрегированные
  счётчики таблиц совпали с состоянием до доставки.
- **Проверки на 8080:** health live/ready — 200 healthy; `node scripts/smoke.mjs` — все PASS; OpenAPI
  содержит пять dashboard-маршрутов; отдаваемые `index.html`, CSS и JS побайтно равны `frontend/dist`.
- **Git:** точечный `git add` по разрешённому списку, `git diff --cached --check`, commit
  `feat: add role dashboards and unified work audit views`, обычный push в
  `https://github.com/kartavy4/school-crm:main`; remote подтверждён `git ls-remote`. Полный SHA — в
  финальном отчёте итерации.
- **Ограничение:** единичный неуспешный frontend-прогон (1 failed / 440 passed) без установленной
  причины — его полный вывод был отброшен пайпом `| tail -8` и не сохранился; девять последующих
  полных прогонов — 441/441. Детали — [docs/reports/STAGE_6_REPORT.md](../reports/STAGE_6_REPORT.md) §3b.
- Ручная проверка владельцем не выполнялась и по AGENTS §16.1 не требуется. Stage 7 не разрешён.

## 40. Организация документации — 15.11.2026

Документационная итерация по прямому поручению владельца. Бизнес-код, схема БД, миграции,
зависимости, конфигурация приложения и содержимое требований не менялись. Stage 6 остаётся
завершённым; Stage 7 не начат и не разрешён.

### Что сделано

- Из Markdown-документов в корне оставлены `AGENTS.md` (постоянные инструкции и авто-обнаружение OpenCode)
  и `README.md` (входная точка). Остальные документы перенесены с обновлением ссылок и путей;
  текущее состояние и описание структуры уточнены без изменения бизнес-правил:
  - `docs/project/` — `REQUIREMENTS.md`, `ARCHITECTURE.md`, `ROADMAP.md`, `PROJECT_STATE.md`,
    `NEXT_STEPS.md`, `CHATGPT_HANDOFF.md`;
  - `docs/reports/` — `STAGE_5_1_REPORT.md`, `STAGE_5_2_REPORT.md`, `STAGE_5_2_REVIEW.md`,
    `STAGE_5_3_REPORT.md`, `STAGE_5_3_REVIEW.md`, `STAGE_6_REPORT.md`;
  - `docs/development/` — `OPENCODE_WORKFLOW.md`.
- Пересчитаны относительные Markdown-ссылки относительно фактического каталога каждого файла
  (в `docs/reports/` глубина `../` → `../../`, ссылки на корневые документы — на `../project/`);
  тексты ссылок и inline-пути приведены к корневым `docs/project/...`, `docs/reports/...`,
  `docs/development/...`.
- `AGENTS.md` (§3, §17, §18) и профиль `.opencode/agents/schoolcrm-developer.md` приведены к
  новым путям: правки внёс архитектор, только подстановка путей, правила и разрешения не менялись.
- `docs/project/ARCHITECTURE.md` §4 — дерево репозитория и формулировка о размещении документации
  приведены в соответствие (правка архитектора).
- В `README.md` добавлена карта документации с корневыми кликабельными ссылками на 6 проектных
  документов и каталоги `docs/reports/` и `docs/development/`.
- `docs/project/CHATGPT_HANDOFF.md` §6 (перечень документации) и §13 (правила восстановления
  контекста) приведены к новой раскладке.

### Проверки

- Скрипт проверки ссылок (вне Git, в рабочем temp-каталоге): 15 Markdown-файлов, 80 относительных
  ссылок, 15 внешних, 0 anchor-ссылок. Битых ссылок — 0; ссылок на несуществующие каталоги — 0;
  2 каталоговые ссылки (`docs/reports/`, `docs/development/`) существуют. Для каждой ссылки,
  существовавшей на HEAD, подтверждено, что она разрешается в тот же документ (сопоставление
  разрешённых целей через карту перемещений); расхождений — 0.
- `git diff --check` — без замечаний. `git diff --cached` пуст: ничего не подготовлено к коммиту,
  перемещения выполнены переносом файлов без `git mv`.
- `docs/project/REQUIREMENTS.md` побайтно совпадает с `git show HEAD:REQUIREMENTS.md`.
- `opencode.jsonc` этой итерацией не изменялся; пользовательская правка владельца сохранена.
- Независимый review архитектора: просмотрены фактические изменения и цели ссылок в перемещённых
  документах, а также правки путей в инструкциях агентов; блокирующих замечаний нет.
- В `backend/`, `frontend/`, `scripts/`, `docker-compose.yml` и `.config/` ссылок на файлы
  документации нет: runtime и tooling не зависят от путей к документам.

### Ограничения

- Исторические списки файлов и allowlist прошлых итераций сохранены дословно
  (`PROJECT_STATE.md` §36, `docs/reports/STAGE_5_2_REVIEW.md`, `docs/reports/STAGE_5_1_REPORT.md`):
  они описывают состояние на момент той итерации и не являются действующими ссылками.
- Приложение, БД и окружение не пересобирались и не перезапускались: изменения только
  документационные. Backup, миграция, health/HTTP/assets и доставка на localhost:8080 не выполнялись.
- **Коммит и push на момент этой итерации не выполнялись:** владелец отложил публикацию
  до следующего этапа. Это историческое состояние §40: реорганизация документации опубликована
  вместе с технической итерацией Stage 7 (см. §42).
- Ручная проверка владельцем не выполнялась.

## 41. Stage 7 — Testing & Security, техническая часть — 15.11.2026

**Статус:** техническая часть этапа выполнена и проверена. Этап **не завершён**: согласование
допустимых данных и условий пилота со школой не получено (внешнее решение владельца и школы).
Система не объявляется пригодной для пилота. Stage 8 не авторизован.

### Что сделано

1. **Read-only аудит** этапа по чек-листу ROADMAP §10 с фактическими проверками: 323 unit +
   286 PostgreSQL integration прошли без пропусков; из 441 frontend теста 440 прошли, один упал
   по таймауту (воспроизведено дважды, исправлен ниже). Аудит также выявил реальный дефект
   параллельного применения миграций, отсутствие инструментов резервного копирования и
   офлайн-проверки; выполнен скан секретов по HEAD, 24 достижимым коммитам и 5 локальным
   деревьям `refs/codex/*`.
2. **F-01 (Medium, дефект теста).** Интеграционный сценарий пагинации/поиска/фильтров в
   `frontend/src/features/users/components/Users.test.tsx` разделён на три независимых теста
   с теми же утверждениями (452 мс, 1308 мс, 422 мс). Глобальный таймаут vitest не менялся,
   продуктовый код не менялся.
3. **F-02 (Medium, реальный дефект).** Исследовано поведение EF Core 10.0.13 + Npgsql 10.0.3:
   провайдер блокирует только таблицу истории (`LOCK TABLE ... IN ACCESS EXCLUSIVE MODE`) и
   освобождает блокировку после каждой миграции, а список отложенных миграций вычисляется
   один раз до цикла — второй процесс применяет устаревший план и падает на «column already
   exists». Добавлен `backend/src/SchoolCRM.Infrastructure/Persistence/DatabaseMigrationLock.cs`:
   сессионная advisory-блокировка PostgreSQL (`pg_advisory_lock(namespace, scope)`) до вычисления
   плана и до конца прогона — на **отдельном выделенном соединении без пулинга** (собственная
   сессия блокировки, отдельная от соединения миграций; время жизни блокировки задано явно).
   Ключ фиксирован (namespace `SCRM`, scope `1`): PostgreSQL сам ограничивает advisory-блокировки
   текущей базой, поэтому хеширование имени базы не требуется. SQL параметризован, блокировка
   освобождается в `finally`, неудачное снятие пишется безопасным предупреждением и не маскирует
   исходную ошибку. CLI `--migrate-database` при ошибке даёт безопасное сообщение оператору и
   ненулевой код выхода (1) без трассировки стека и без строки подключения. Автоматическая
   миграция при старте не появилась.
4. **F-03 (Medium).** `scripts/backup-restore-check.mjs`: защищённая копия вне Git (0700/0600),
   `pg_restore --list`, реальное восстановление в две одноразовые базы, детерминированность,
   отклонение повреждённого архива, сравнение цифровых отпечатков **всех таблиц целиком**
   (включая Identity, роли, утверждения и связи; хеши паролей и stamps учитываются только
   внутри PostgreSQL, наружу выходит общий агрегатный отпечаток), а также комментарии, историю,
   байты вложений и состояние последовательностей (`last_value` и `is_called`).
   Процедура — `docs/development/BACKUP_RESTORE.md`.
5. **F-04 (Medium).** `scripts/offline-runtime-check.mjs`: production-образы во внутренней сети
   Docker без опубликованных портов, одноразовая PostgreSQL, эфемерный сертификат Caddy,
   клиент-контейнер доверяет только корню этого Caddy. Проверены health, frontend и локальный
   js-бандл, отсутствие внешних ресурсов, вход по HTTPS с cookie `Secure`, создание и чтение
   заявки и поручения, сохранность данных после перезапуска API, недоступность внешнего
   DNS/IPv4/IPv6 при рабочих внутренних DNS и HTTP, отказ обычного HTTP для auth-путей (400)
   и отказ запуска без сертификата Data Protection.
6. **F-05 (Low-Medium).** Проверка гигиены логов встроена в офлайн-скрипт: пароль, строка
   подключения, пароль базы, CSRF-токен и значение сессионной cookie не должны встречаться
   в логах API; значения не выводятся.
7. **F-07 (Low).** В README добавлена сводная матрица ролей и доступа на уровне отдельных
   записей, включая мультиролевого пользователя.
8. **F-09 (Low).** Задокументирован лимит входа (20/мин на IP) и порядок последовательного
   запуска HTTP-сценариев; лимит не отключён и не увеличен.
9. **F-06 (Low, вне объёма).** Код выхода при ошибке конфигурации Production вне пути миграций
   остаётся 139; общая обработка ошибок запуска не менялась.
10. **F-10 (Medium, по замечаниям независимого review).** Инструменты этапа усилены: ошибки
    Docker не содержат аргументов и вывода (только категория операции и код возврата), stderr
    всегда читается, каждый контейнер/том/сеть регистрируются под точным именем до создания и
    удаляются при частичном сбое и по SIGINT/SIGTERM, чужая сеть не удаляется, готовность
    одноразовой PostgreSQL проверяется по TCP. Добавлены собственные тесты модуля на `node:test`
    (6 тестов). Помощник миграций переведён на выделенное соединение без пулинга: advisory-блокировка
    принадлежит сессии, поэтому сессия завершается вместе с командой; ключ фиксирован
    (PostgreSQL сам ограничивает advisory-блокировки текущей базой), неудачное снятие пишется
    безопасным предупреждением и не маскирует исходную ошибку. Скрипт резервного копирования
    проверяет фактические права файла и каталога, отпечатки считаются по всем таблицам целиком
    и по состоянию последовательностей, добавлены негативные проверки (изменение данных, ошибка
    SQL, повреждённый архив). Офлайн-проверка усилена: полный набор cookie-признаков, кандидаты
    из обоих запусков и из логов API/Caddy/инициализации/миграций, отсутствие маршрутов
    IPv4/IPv6, проверка изоляции сети и опубликованных портов, локальные css- и js-бандлы.
11. **Исправления по итогам независимого review (A-E).** Из рутинной проверки удалён контрольный
    случай со сборкой исходников HEAD: расследование исходного дефекта выполнено один раз и
    сохранено как доказательство (базовый commit `8edd87c`, минимальный журнал PostgreSQL и
    выдержки из EF Core/Npgsql в `~/.local/share/schoolcrm/backups/stage7-evidence/`). Сценарий
    «обычный запуск не применяет миграции» теперь сначала дожидается реального ответа
    health/ready, иначе проверка проходила бы вхолостую. Кандидаты утечек в офлайн-проверке
    хранятся под префиксом режима (`scenario.*`, `verify.*`), каждый обязательный ключ требуется
    непустым, чтение логов обязано завершиться с кодом 0, а строка подключения и пароль базы
    проверяются в логах каждого источника. Проверка изоляции использует точный список сетей
    контейнера, а клиентский контейнер регистрируется до запуска. Вспомогательный модуль: вывод
    Docker больше не печатается (только сборка наследует его по явному запросу), ошибка не
    содержит аргументов, добавлена защита от двойного завершения, тесты проверяют отсутствие
    вывода в консоли. Помощник миграций освобождает соединение через `await using` и описывает
    отдельную сессию блокировки без категоричных утверждений о пуле. Runbook резервного
    копирования выполняет шаги в подshell с `set -eu`, проверяет коды `pg_dump`/`pg_restore`,
    ограничивает ожидание готовности 60 секундами и удаляет только реально созданные ресурсы.

### Фактически выполненные проверки

| Проверка | Результат |
|---|---|
| `dotnet restore backend/SchoolCRM.slnx --locked-mode` | Passed |
| `dotnet build backend/SchoolCRM.slnx --no-restore` | Passed, 0 ошибок / 0 предупреждений |
| `node scripts/test-backend.mjs` | Passed — 323 unit + 294 PostgreSQL integration, 0 failed, 0 skipped |
| `npm ci`, `npm run typecheck`, `npm test`, `npm run build` | Passed — 443 frontend tests, 0 failed, 0 skipped |
| `npm audit --audit-level=high` | 0 vulnerabilities |
| `dotnet list backend/SchoolCRM.slnx package --vulnerable --include-transitive` | Уязвимых пакетов нет (источник NuGet доступен) |
| `docker build --target runtime` (backend), `docker build` (frontend) | Оба production-образа собраны |
| `node scripts/migration-concurrency-check.mjs` | Passed — параллельные процессы (пустая и мигрированная база): оба код 0, 11/11 миграций; упавшая миграция: код 1, безопасное сообщение, пароля в выводе нет |
| `node scripts/backup-restore-check.mjs` | Passed — архив читается (126 записей), восстановление в две базы с совпадением отпечатков, повреждённый архив отклонён |
| `node scripts/offline-runtime-check.mjs` | Passed — офлайн-сценарий, перезапуск, egress-пробы, production-негативные проверки, гигиена логов |
| HTTP-сценарии в одноразовой fixture (9 скриптов `smoke-*.mjs`) | Passed |
| Сравнение дерева исходников до и после прогонов | Изменены только перечисленные в отчёте файлы |

Полный отчёт и пути к доказательствам — [docs/reports/STAGE_7_REPORT.md](../reports/STAGE_7_REPORT.md).

### Изменённые файлы

```text
backend/src/SchoolCRM.Infrastructure/Persistence/DatabaseMigrationLock.cs
backend/src/SchoolCRM.Api/Authentication/IdentityCommands.cs
backend/src/SchoolCRM.Infrastructure/SchoolCRM.Infrastructure.csproj
backend/tests/SchoolCRM.IntegrationTests/MigrationLockTests.cs
frontend/src/features/users/components/Users.test.tsx
scripts/lib/disposable-environment.mjs
scripts/lib/disposable-environment.test.mjs
scripts/lib/offline-client.mjs
scripts/backup-restore-check.mjs
scripts/migration-concurrency-check.mjs
scripts/offline-runtime-check.mjs
docs/development/BACKUP_RESTORE.md
docs/reports/STAGE_7_REPORT.md
README.md
docs/project/ROADMAP.md
docs/project/NEXT_STEPS.md
docs/project/CHATGPT_HANDOFF.md
docs/project/PROJECT_STATE.md
```

### Независимый review

Фактический исходный код (помощник миграций, CLI, тесты, скрипты проверки, runbook) просмотрен
архитектором; блокирующих замечаний нет. Архитектор независимо выполнил
`scripts/migration-concurrency-check.mjs` (случаи 1-4 — PASS), тесты вспомогательного модуля,
проверку 84 Markdown-ссылок (битых — 0), `git diff --check` и убедился, что индекс пуст.
Журнал его прогона: `/private/var/folders/4n/n74833vx1fj_d3j09vjh14nh0000gn/T/opencode/stage7-architect-migration.log`.

### Ограничения

- Схема БД не менялась: новая миграция не создавалась, `HasPendingModelChanges` остаётся false.
  Зависимости и lock-файлы не менялись, новых пакетов и бизнес-модулей нет.
- Основная БД, ключи и пользователи рабочего окружения не изменялись; все проверки выполнены
  на вымышленных данных в одноразовых окружениях.
- Production-HTTPS в школьной сети, сертификаты рабочих станций, KnownProxies за реальным
  прокси, firewall, LAN-доступ и постоянное хранение данных — Stage 8, не авторизован.
- Регулярное автоматическое резервное копирование не настроено; политика хранения —
  рекомендация владельцу (`docs/development/BACKUP_RESTORE.md`).
- Ручная проверка владельцем не выполнялась и не является условием завершения (AGENTS §16.1).
- **Коммит, staging, push и доставка на localhost не выполнялись:** по указанию архитектора
  изменения передаются на независимый review фактического diff.

## 42. Доставка и публикация Stage 7 (техническая часть) — 15.11.2026

**Статус:** техническая часть этапа проверена, независимо reviewed, доставлена на основной
Development и опубликована. **Этап 7 не завершён:** согласование допустимых данных и условий
пилота со школой не получено (внешнее решение владельца и школы). Система не объявляется
пригодной для пилотного использования. Stage 8 не авторизован.

### Опубликовано

- Remote: `https://github.com/kartavy4/school-crm`, ветка `main`.
- Коммит: `06c7343cb21b8694f595f1749ce5e417b04d3a56` — `test: verify stage 7 security and
  organize project documentation` (29 записей: техническая часть Stage 7 и реорганизация
  документации проекта; 42 пути allowlist, лишних нет).
- Расхождение до публикации: 0/0; после публикации remote HEAD = локальному HEAD.
- Локальный пользовательский `opencode.jsonc` не индексировался, не менялся и не опубликован.

### Доставка на localhost:8080

- Защищённая резервная копия до миграции: `~/.local/share/schoolcrm/backups/20261115-180544-before-stage7/`
  (каталог 0700, файл 0600, `pg_restore --list` — код 0, 126 записей), вне Git.
- Применённые миграции до и после: 11 из 11, идентичны. Явная команда `--migrate-database`
  пересобранным образом завершилась кодом 0 с сообщением «No migrations were applied.
  The database is already up to date» — **подтверждённый no-op**, схема не менялась.
- Агрегатные отпечатки данных до и после совпали: Users=4, Roles=3, UserRoles=6, Classrooms=2,
  Equipment=1, Tickets=3, Attachments=1, WorkTasks=1, таблиц в схеме 18.
- Контейнер PostgreSQL, данные, тома (`schoolcrm_postgres-data`, `schoolcrm_data-protection-keys`)
  и пользователи сохранены; обновлён только сервис API (новый образ), сервис web не пересоздавался:
  отдаваемые `index.html`, CSS и JS побайтно совпадают с текущим `frontend/dist`.
- Проверки после доставки: `/api/health/live` и `/api/health/ready` — healthy (PostgreSQL healthy),
  `node scripts/smoke.mjs` на 8080 — 15 PASS / 0 FAIL, OpenAPI — 42 маршрута на месте.

### Что осталось открытым

- Согласование пилота со школой (внешний gate) — Stage 7 не завершён.
- Регулярное автоматическое резервное копирование и носитель вне диска сервера — решение
  владельца окружения (`docs/development/BACKUP_RESTORE.md`).
- Production-HTTPS, сертификаты рабочих станций, firewall и LAN-развёртывание — Stage 8.

## 43. Исправление макета панели работы `/` — 15.11.2026

**Статус:** реализовано, проверено, **независимо reviewed архитектором (фактический diff: containment CSS,
локальная обёртка, сетка счётчиков и обёртки таблиц приняты; замечание по клавиатурной обработке
исправлено и перепроверено), доставлено на основной localhost:8080 и опубликовано** в
`kartavy4/school-crm:main` (код — commit `194fb01`, документация — отдельный коммит).
Итерация не является этапом: Stage 7 (согласование пилота со школой) и Stage 8 (не авторизован)
не меняются.

### Симптом (сообщение владельца со скриншотом)

На `/` панель администратора прокручивалась по горизонтали: таблица «Критические и срочные»
выходила за пределы своей карточки и за правый край окна. На скриншоте также видны счётчики
разной высоты, причём седьмой счётчик («Критические поручения») переносился на отдельную строку.

### Причина (измерена в реальном Chrome, до правки)

1. **Основная причина — `Ant Space` как inline-flex.** `Space` в Ant Design — `display: inline-flex`,
   поэтому его ширина вычисляется по содержимому (shrink-to-fit). Вертикальный `Space` внутри карточки
   «Критические и срочные» получил ширину таблицы (`scroll.x = 720` → 720 px) вместо ширины тела
   карточки (564 px при 1440 px): стек вышел за карточку на 153 px, таблица не получила
   внутренней прокрутки (`.ant-table-content` = 720/720), а `document.scrollWidth` вырос на
   147 px при 1440 px. В панелях руководителя и преподавателя такой стек внутри карточки отсутствует,
   поэтому дефект проявлялся только в панели администратора (и во вкладке «Администратор»
   много-ролевого пользователя) — это подтверждено замерами всех трёх ролей.
2. **Длинные неразрывные строки.** Название без пробелов (200 символов) и имя автора растягивали
   таблицу до 2447 px внутри прокручиваемой области (вместо 760 px по `scroll.x`) — прокрутка
   оставалась внутри карточки, но её диапазон был нечитаемым.
3. **Счётчики.** Ant `Row`/`Col` давали 6 карточек в строке + 1 отдельно, а карточки не
   растягивались до высоты строки (90 px против 112 px).

### Изменения (только frontend, локальные правила, без глобальных переопределений Ant Design)

- `frontend/src/styles.css`: `.dashboard-card .ant-space-vertical { width: 100%; max-width: 100% }`
  (стек внутри карточки получает ширину карточки), `.dashboard-card .ant-card-body,
  .dashboard-card .ant-space-item { min-width: 0 }`, `.dashboard-card .ant-table-wrapper
  .ant-table-cell { overflow-wrap: anywhere }` (селектор длиннее правила Ant Design, иначе
  библиотека перебивает перенос), `.dashboard-stats { display: grid; grid-template-columns:
  repeat(auto-fit, minmax(120px, 1fr)); gap: 16px }`, `.dashboard-table-scroll { max-width: 100%;
  overflow-x: auto }` и видимый фокус области прокрутки. `overflow-x: hidden` для body/html
  не применяется — дефект устранён по причине, а не скрыт.
- `frontend/src/features/dashboard/components/StatCards.tsx`: `Row`/`Col` → CSS-сетка
  (равная высота карточек строки, седьмой счётчик не остаётся один на широком экране).
- `frontend/src/features/dashboard/components/ScrollableTable.tsx` (новый): область прокрутки
  таблицы — `role="region"`, `tabindex="0"`, русская подпись; `ArrowLeft`/`ArrowRight`/`Home`/`End`
  передаются в прокрутку таблицы, чтобы широкая таблица читалась с клавиатуры.
- Таблицы панели (последние обращения, критические и срочные, мои заявки, изменения статусов,
  единый список, история) обёрнуты в `ScrollableTable`; `WorkItemTable` получил необязательный
  `label` для подписи области.

Backend, API, схема БД, cookie-сессия, CSRF, права доступа и зависимости не менялись;
новых пакетов, миграций и бизнес-логики нет.

### Доказательства (реальный Chrome, сборка `frontend/dist`, вымышленные данные)

Фикстура: локальный статический сервер со сборкой и подменённым транспортом (`/api/*` отдаёт
вымышленные данные: русские названия, имя без пробелов из 200 символов, номер из 60 символов).
Роли проверялись отдельно: администратор, руководитель, преподаватель, много-ролевая учётная запись.

| Область просмотра | До: `scrollWidth`/`clientWidth` | После | Ключевые границы |
|---|---|---|---|
| 1440×900 | 1587/1440 (**+147 px**) | 1440/1440 (0) | стек карточки 720→516 px; таблица «Последние обращения» 2447→760 px; счётчики 7×151 px, высота 112 px |
| 1280×860 | 1507/1280 (**+227 px**) | 1280/1280 (0) | счётчики 7×128 px, высота 112 px |
| 1024×820 | 1379/1024 (**+355 px**) | 1024/1024 (0) | счётчики 5+2, высота 112 px |
| 768×900 | 777/768 (**+9 px**) | 768/768 (0) | счётчики 5+2, высота 112 px |
| 390×844 | 761/390 (**+371 px**) | 390/390 (0) | счётчики 2+2+2+1, высота 90/112 px |
| 320×760 | 761/320 (**+441 px**) | 320/320 (0) | счётчики 2+2+2+1, высота 90/112 px |

После правки `.ant-table-content` всех карточек имеет `overflow-x: auto` и прокручивает таблицу
внутри карточки (например, 516/720 px при 1440 px). Клавиатура (после замечания review): область
прокрутки обрабатывает клавиши **только когда сфокусирована сама** (`event.target ===
event.currentTarget`) и без модификаторов (ctrl/meta/alt/shift не перехватываются). Фокус на области:
`ArrowRight` — сдвиг на 244 px (весь доступный диапазон), `End` — конец диапазона, переход страницы
по умолчанию отменён; фокус на ссылке внутри таблицы: `End` не перехватывается
(`defaultPrevented: false`), обработчик область не прокручивает. Панели руководителя и
преподавателя до правки не имели горизонтального переполнения (0 px) — измеренные значения
не изменились.

### Фактически выполненные проверки

| Проверка | Результат |
|---|---|
| `cd frontend && npm ci` | Passed — lockfile не изменён, 0 уязвимостей (прежнее предупреждение fsevents) |
| `npm run typecheck` | Passed |
| `npm test` | **454 passed / 0 failed / 0 skipped** (443 прежних + 11 новых в `DashboardLayout.test.tsx`) |
| `npm run build` | Passed — JS 1487.03 kB / 458.28 kB gzip (прежнее предупреждение о размере чанка) |
| `docker compose config --quiet` | Passed |
| `git diff --check` | Passed |
| Реальный Chrome (CDP), 6 областей просмотра × 4 роли | `document.scrollWidth === clientWidth` во всех случаях; геометрия карточек, таблиц и счётчиков снята |
| Клавиатурная прокрутка таблицы в реальном Chrome | фокус на области: `ArrowRight`/`End` прокручивают таблицу, страница не прокручивается; фокус на ссылке: `End` не перехватывается |
| Существующие тесты панели (`Dashboard.test.tsx`) | Passed без изменений |

Новые тесты `frontend/src/features/dashboard/components/DashboardLayout.test.tsx` (11): правила
containment в `styles.css`, запрет `overflow-x: hidden` для body/html, наличие focusable-области
(`role="region"`, `tabindex="0"`, подпись) у каждой таблицы панели, счётчики в одной сетке,
передача горизонтальных клавиш в прокрутку таблицы только при фокусе самой области (включая
`ArrowLeft` и `Home`), сохранение нативных клавиш сфокусированной ссылки внутри области
(`End` не перехватывается, прокрутки нет) и нетронутые модификаторы (ctrl/meta/alt/shift),
одинаковая разметка панелей руководителя и преподавателя. jsdom не считает размеры, поэтому
измерения выполнены в реальном браузере.

**Замечание независимого review (архитектор, 15.11.2026) и исправление.** Приняты: containment CSS,
локальная обёртка, сетка счётчиков, обёртки таблиц. Исправлено: обработчик клавиатуры области
прокрутки перехватывал всплывающие события потомков и сочетания с модификаторами. Теперь клавиши
прокрутки обрабатываются только при `event.target === event.currentTarget` (сфокусирована сама
область) и без ctrl/meta/alt/shift; сфокусированная ссылка, ячейка или элемент управления сохраняют
свои нативные `Home`/`End`/стрелки. Новых хуков и библиотек не добавлено; ограничение диапазона
прокрутки сохранено. После правки повторно выполнены `npm test` (454 passed), typecheck и build,
а также измерения в реальном Chrome по обновлённой сборке.

### Доставка на localhost:8080 и публикация — 15.11.2026

Выполнено по AGENTS §16.1 после одобрения архитектором фактического diff и allowlist из 12 путей.

**Публикация.** Remote `https://github.com/kartavy4/school-crm`, ветка `main`. Коммит кода:
`194fb0151d94587e329c4d9627ccb65ad9eaab23` — `fix: contain dashboard tables and align summary cards`
(10 путей: 8 изменённых компонентов и `styles.css`, 2 новых файла — `ScrollableTable.tsx` и
`DashboardLayout.test.tsx`); документация — отдельный коммит с двумя путями
(`docs/project/PROJECT_STATE.md`, `docs/project/NEXT_STEPS.md`). Локальный пользовательский
`opencode.jsonc` не индексировался, не менялся и не опубликован. До публикации: remote main =
`8631036`, расхождение 0/0; после публикации remote main совпадает с локальным HEAD, ahead/behind 0/0.

**Резервная копия до доставки** (вне Git, каталог 0700, файлы 0600):
`~/.local/share/schoolcrm/backups/20261115-185042-before-dashboard-layout-8631036/schoolcrm.dump`.
`pg_dump -Fc` — код 0; `pg_restore --list` — код 0, 141 запись, в архиве есть `TABLE DATA`;
размер 348 KB. Каталог и файлы проверены: `drwx------`, `-rw-------`.

**Миграции: ожидающих нет (проверено только на чтение).** В исходниках 11 файлов миграций, в БД
`__EFMigrationsHistory` — 11 применённых, наборы идентичны (сверка списков, `SELECT` — только чтение).
Команда `--migrate-database` **не выполнялась**: миграций для применения нет, лишняя миграция
не создавалась. Это verified no pending, а не executed no-op.

**Обновлён только веб-сервис.** `docker compose build schoolcrm-web` +
`docker compose up -d --no-deps --wait schoolcrm-web`: контейнер `schoolcrm-web` пересоздан
(`73449dde4a23` → `416e022edecb`, новый образ). Контейнеры API (`0dd1bc2452ee`) и PostgreSQL
(`5d5d3793cacd`) не пересоздавались: тот же образ и то же время запуска. Тома
`schoolcrm_postgres-data` и `schoolcrm_data-protection-keys` сохранены; key ring по-прежнему
смонтирован в `/var/lib/schoolcrm/keys`. Данные не менялись: отпечатки количества строк до и после
совпали (Users=4, Roles=3, UserRoles=6, Classrooms=2, Equipment=1, EquipmentMaintenanceRecords=1,
Tickets=3, TicketAttachments=1, TicketComments=0, TicketHistoryEntries=1, WorkTasks=1,
TaskComments=0, TaskHistoryEntries=0, `__EFMigrationsHistory`=11).

**Проверки после доставки.** Все три сервиса healthy; `/api/health/live` — 200,
`/api/health/ready` — `{"serviceStatus":"healthy","checks":{"postgresql":"healthy"}}`;
`node scripts/smoke.mjs` на `http://localhost:8080` — 15 PASS / 0 FAIL (health, 404, OpenAPI,
анонимные auth и CSRF, 405, SPA-fallback). Отдаваемые `index.html`, `assets/index-DocoRmta.js` и
`assets/index-D69IsWRI.css` побайтно совпадают и с текущим `frontend/dist`, и с `/srv` образа;
в отдаваемом CSS присутствуют новые правила `.dashboard-card .ant-space-vertical`,
`.dashboard-card .ant-table-wrapper .ant-table-cell`, `.dashboard-stats`, `.dashboard-table-scroll`,
в отдаваемом JS — код `ScrollableTable`. Учётные записи владельца и его данные не использовались:
поведение в браузере проверено на вымышленной фикстуре.

### Ограничения

- Ручная проверка владельцем не выполнялась и не является условием завершения (AGENTS §16.1).
- Проверки выполнены на вымышленных данных в локальной фикстуре с подменённым транспортом:
  рабочая БД, учётные записи владельца и cookies не использовались и не менялись.
- Горизонтальная прокрутка широких таблиц внутри карточек сохранена как осознанное поведение
  (`scroll.x` 700–820 px, определения колонок не менялись); изменилась только ширина самой таблицы
  при неразрывных строках и появилась клавиатурная доступность области прокрутки.
- На экранах до 576 px седьмой счётчик остаётся один в последней строке — при неделимом числе
  карточек это ожидаемо; на 1440/1280 px все семь счётчиков стоят в одной строке.
- `AGENTS.md`, `REQUIREMENTS.md`, `ARCHITECTURE.md`, `ROADMAP.md` не менялись; этап не продвигался.
