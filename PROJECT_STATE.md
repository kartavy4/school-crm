# SchoolCRM — Project State

**Версия:** 1.5
**Статус проекта:** In Progress
**Текущий этап:** Stage 2.3.2 — React User Management: Implemented / Pending Independent Code Review
**Foundation / Stage 2.1 / Stage 2.2 / Stage 2.3.1:** Completed / Accepted
**Stage 2.3.1:** Code Review, commit и push подтверждены владельцем в задании 2.3.2
**Дата:** 21.10.2026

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

## 8. Stage 2.3.2 — React User Management, 21.10.2026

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
