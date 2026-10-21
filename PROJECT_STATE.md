# SchoolCRM — Project State

**Версия документа:** 1.3
**Статус проекта:** In Progress
**Текущий этап:** Stage 2.2 — Frontend Authentication: технически реализован и проверен, ожидает приёмки владельцем
**Foundation:** Completed — принят владельцем и загружен на GitHub
**Stage 2.1:** Completed / Accepted — подтверждено владельцем в задании Stage 2.2
**Stage 2.3:** Not Authorized
**Последнее документированное состояние:** 20.10.2026

## 1. Область работ

SchoolCRM остаётся инструментом для IT-заявок, оборудования и поручений руководителя.
Stage 0, Foundation и Stage 2.1 приняты. Владелец отдельно разрешил Stage 2.2: React login,
интеграцию существующего cookie/CSRF API, защищённые маршруты, меню пользователя и тесты.
Новые бизнес-модули и управление пользователями не добавлены. Backend и инфраструктура
приложения не переписаны. AGENTS.md, REQUIREMENTS.md и ARCHITECTURE.md не изменены.
В ARCHITECTURE.md остаётся устаревшая статусная строка Stage 2.1 «ожидает приёмки»;
текущие статусы определяются этим документом и явным заданием владельца. Архитектурных расхождений нет.

## 2. Реализованный backend

- ASP.NET Core Identity с PostgreSQL и EF Core 10; общий AppDbContext наследует IdentityDbContext.
- ApplicationUser с Guid, логином и обязательным DisplayName до 200 символов.
  Лишние персональные поля не добавлены; стандартные внутренние поля Identity не выдаются в API.
- Миграция 20261020152335_InitialIdentity: семь стандартных таблиц Identity, уникальные индексы,
  внешние ключи, ограничение непустого DisplayName. Design-time factory получает подключение из окружения.
- Роли Admin, Manager, Teacher; несколько ролей одному пользователю.
- Три независимые серверные политики. Admin не получает права Manager автоматически.
- GET /api/auth/csrf: токен в JSON и HttpOnly CSRF cookie, Cache-Control:no-store.
- POST /api/auth/login: JSON {userName,password}, реальная серверная проверка CSRF, cookie-сессия,
  DTO {id,userName,displayName,roles}. Неверные реквизиты/неизвестный пользователь/lockout дают общую 401.
- POST /api/auth/logout: авторизация + реальная CSRF-проверка, 204 и удаление cookie браузера.
- GET /api/auth/me: авторизация, безопасный DTO; без входа 401 ProblemDetails, без HTML redirect.
- Явная валидация обязательности/длины; неправильный JSON даёт безопасный 400 ProblemDetails.
- Cookie HttpOnly/SameSite=Strict/host-only, Secure всегда вне Development, в Development по схеме запроса.
  Сессия до 8 часов без sliding/remember-me; security stamp проверяется каждые 5 минут.
- Password policy: минимум 12 символов/4 различных, цифра/нижний/верхний регистр/спецсимвол.
- Account lockout: 5 ошибок → 15 минут; состояние в PostgreSQL. Login limiter: 20 запросов/минуту/IP,
  429 ProblemDetails и Retry-After; неизвестные логины тоже ограничиваются и выполняют hashing work.
- Нет публичной регистрации, JWT, localStorage, API управления пользователями или бизнес-probe endpoints.
- Health live/ready и безопасные API 404/405 сохранены. OpenAPI доступен только в Development.

## 3. Инициализация и ключи

- --migrate-database: отдельная явная CLI-команда. При штатном startup Migrate/EnsureCreated не вызываются.
- --initialize-auth: владелец передаёт логин, отображаемое имя и путь к файлу пароля вне Git.
  Нет default/demo паролей. Роли и первоначальный Admin создаются в одной транзакции с advisory lock.
- Повторная инициализация того же пользователя не создаёт дубликаты и не меняет пароль.
  Занятый логин не повышается до Admin; новый первоначальный Admin при существующем Admin не создаётся.
- Data Protection: фиксированное имя SchoolCRM, persistent key ring, Unix-каталог 0700,
  отказ для небезопасных путей/символической ссылки на каталог.
- Production требует внешний постоянный KeysPath и сертификат с закрытым RSA-ключом от 2048 бит.
  Ключи шифруются сертификатом; plaintext Development key ring при Production startup отклоняется.
- Пароль PFX читается из отдельного файла. Ключи, PFX, env и локальные секреты исключены из Git/build context.
- HTTP auth вне Development отклоняется. Forwarded Headers принимаются на один переход только от явно
  заданных KnownProxies; неизвестный/отсутствующий непосредственный адрес и подмена заголовков не дают HTTPS.

## 4. Инфраструктура и фактическое локальное состояние

Compose по-прежнему содержит только PostgreSQL/API/Caddy; API и БД не публикуют host ports.
Caddy привязан к 127.0.0.1:8080. Топология web/database и изоляция БД сохранены.

Локальный HTTP Compose теперь явно Development. Образ API по умолчанию Production и сохраняет
строгие требования HTTPS/шифрования. Поэтому в локальном Compose OpenAPI теперь доступен;
smoke script учитывает это. Production-конфигурацию развёртывания эта итерация не создаёт.

Добавлен named volume schoolcrm_data-protection-keys по /var/lib/schoolcrm/keys, владелец —
непривилегированный UID API. PostgreSQL volume не удалялся/не сбрасывался.

В Stage 2.1 миграция применена отдельной CLI-командой к локальной Development-БД; повторный запуск подтвердил
актуальную схему. Проверены одна запись миграции и **0 пользователей**. Агент не создавал Admin
в этой БД и не назначал владельцу пароль. Роли появятся при явном --initialize-auth владельцем.

scripts/test-backend.mjs запускает отдельную временную PostgreSQL с tmpfs и случайным паролем,
без опубликованных портов и постоянных volumes. Тесты создают собственные случайные БД с реальной
миграцией; удаляются только созданные ими ресурсы. Рабочий Compose тестами не используется.

## 5. Выполненные проверки

Таблица ниже сохраняет результаты Stage 2.1 от 20.10.2026. Проверки текущей итерации приведены отдельно в §5.2.

| Проверка | Результат |
|---|---|
| dotnet restore --locked-mode | Passed |
| dotnet build на хосте | Passed — 0 ошибок, 0 предупреждений |
| Release build/test target в Docker | Passed — 0 ошибок, 0 предупреждений |
| Локальные тесты без PostgreSQL | Passed для доступных тестов; PostgreSQL cases явно Skipped |
| Заключительный node scripts/test-backend.mjs | **Passed: 9 unit + 40 integration, 0 failed, 0 skipped** |
| EF has-pending-model-changes | Passed — модель соответствует миграции |
| CLI --migrate-database и повторный запуск | Passed — миграция применена, повторный запуск без изменений |
| npm ci / typecheck / production build | Passed; npm audit: 0 vulnerabilities |
| docker compose config --quiet | Passed |
| docker compose build | Passed для API и frontend |
| docker compose up -d --wait / ps | Passed — три сервиса healthy |
| node scripts/smoke.mjs | Passed — health, auth/CSRF, API 404/405, OpenAPI, assets, SPA fallback |
| Browser frontend smoke | Passed — API работает/БД подключена, refresh, меню, /tasks и reload вложенного URL |
| Data Protection после реального пересоздания API-контейнера | Passed — старый CSRF cookie/token принят новым контейнером |
| Cookie после нового экземпляра приложения с тем же key ring | Passed — интеграционный тест me возвращает пользователя |
| Production certificate encryption / key persistence | Passed — unit/integration, plaintext key ring отклоняется |
| Production trust proxy matrix | Passed — доверенный/посторонний/отсутствующий proxy и null peer |
| Git diff --check, неизменность AGENTS/REQUIREMENTS, отсутствие локального DB-пароля в Git-кандидатах | Passed |

Интеграционные проверки охватывают все запрошенные сценарии: успешный/неуспешный вход,
неавторизованный доступ, logout/me, несколько ролей/403, CSRF отсутствующий/неверный/чужой/устаревший
после входа, PostgreSQL persistence, idempotent role/admin bootstrap, lockout и rate limit.
Тестовые аккаунты вымышлены и существуют только во временных тестовых БД. InMemory не применялся.

Во время проверки обнаружены и исправлены: несовместимость EphemeralKeySet с macOS (Linux сохраняет
EphemeralKeySet), обязательная тестовая конфигурация Data Protection для прежних health-тестов,
приём forwarded scheme при отсутствующем адресе соединения. После исправлений выполнен полный
успешный прогон; первоначальные неуспешные прогоны не засчитываются как успешные.

### 5.1. Реализованный frontend Stage 2.2

- Feature `frontend/src/features/auth`: типизированные API login/logout/me, обработка ошибок,
  hooks TanStack Query, форма входа, границы маршрутов и меню сотрудника.
- `/login`: русская форма Ant Design, обязательные поля до 256 символов, переключение пароля,
  блокировка повторной отправки, loading/error states, адаптивная светлая вёрстка.
- Единственный источник пользователя — query `['auth', 'current-user']`, GET `/api/auth/me`.
  После POST login выполняется новый `/me`; отсутствие подтверждённой сессии даёт ошибку.
  401 означает анонимную сессию, 403 — отказ доступа, транспортные/серверные ошибки — повторную
  проверку без объявления logout и без удаления известного пользователя. Автоматических retry/polling auth нет.
- До окончания начальной проверки защищённые страницы скрыты. Сохраняется исходный внутренний URL
  с query/hash; внешние адреса, обратные слеши и циклический возврат на login отбрасываются.
- Axios работает через существующий same-origin `/api`. Cookies остаются HttpOnly; пароли и
  session/CSRF tokens не сохраняются в localStorage/sessionStorage. AuthContext/interceptors/JWT не добавлены.
- CSRF `{requestToken,headerName}` получается перед каждым POST и живёт только в рамках запроса.
  После изменения identity следующая операция получает свежий токен, поэтому анонимный токен
  после входа не используется. При CSRF 400 пользователь повторяет действие с новым токеном;
  автоматического повторения login/logout нет.
- При logout сначала отменяются незавершённые query, затем удаляются все query кроме текущей
  сессии, которая устанавливается в null. Logout 401 также завершает локальную сессию;
  при network/403/CSRF ошибке пользователь и данные сохраняются для повторения операции.
- Header показывает displayName и все назначенные роли: Admin — IT-специалист, Manager —
  Руководитель, Teacher — Преподаватель. Admin не получает Manager автоматически.
  Sidebar и страницы-заглушки сохранены; подписи Foundation на Layout/заглушках актуализированы.
- Добавлены только dev dependencies Vitest 5, Testing Library и jsdom; совместимость с
  существующими Node 24/Vite 8 проверена. Production dependencies не менялись.

### 5.2. Проверки Stage 2.2 — фактический запуск 20.10.2026

| Проверка | Результат |
|---|---|
| npm ci | Passed; audit: 0 vulnerabilities |
| TypeScript / Vite production build | Passed; JS около 881 kB / 285 kB gzip |
| npm test | **Passed: 37 тестов**, форма, ошибки, CSRF, me, маршруты, возврат, восстановление, logout/cache/cancellation |
| dotnet restore --locked-mode / dotnet build | Passed; 0 ошибок и предупреждений |
| node scripts/test-backend.mjs | **Passed: 9 unit + 40 integration, 0 failed, 0 skipped**, настоящая изолированная PostgreSQL |
| docker compose config --quiet / build / up -d --wait | Passed; три рабочих сервиса healthy |
| node scripts/smoke.mjs | Passed; live/ready, auth/CSRF, API 404/405, OpenAPI, JS/CSS, SPA fallback включая `/login` |
| Настоящий браузер через Caddy и Identity | Passed: форма/валидация/показ пароля, неверный пароль, вход, возврат `/equipment`, обе роли, reload, redirect с login, logout, повторный вход |
| Настоящая сетевая ошибка | Passed: остановлен только тестовый Caddy, сообщение о соединении; после запуска повторный вход успешен |
| Responsive browser | Passed: 320×760 и 1280×800, нет горизонтальной прокрутки |
| Изоляция и очистка browser fixture | Passed: отдельный Compose/PostgreSQL в tmpfs, случайные реквизиты вне Git, удалены только его ресурсы |

Компонентные тесты заменяют только Axios transport; React Router, Ant Form и Query работают реально.
Они не заменяют интеграцию: браузерные сценарии выполнены с настоящим API, cookie и PostgreSQL.
Для повторения добавлен `scripts/auth-browser-environment.mjs`; это fixture, не автоматический E2E runner.
Временный вымышленный сотрудник имел Admin + Teacher; в рабочей БД пользователи не создавались
и не изменялись. Исправлена обнаруженная при первом запуске fixture проблема времени жизни Node:
ожидание сигнала само по себе не удерживало процесс. Повторный запуск и cleanup прошли успешно.
Браузерные screenshots сохранены локально в `.local/` (исключено из Git).

## 6. Ограничения

1. Stage 2.2 ожидает приёмки владельцем; Stage 2 целиком не завершён. Управление пользователями,
   редактирование профиля/смена пароля относятся к будущей отдельно разрешаемой итерации.
   Вход через рабочую учётную запись владельца — **Not Verified**: она не запрашивалась и не изменялась.
   Production HTTPS/cookies — **Not Verified в Stage 2.2**; проверен localhost Development через Caddy.
2. Production HTTPS/Caddy, точные KnownProxies, сертификаты рабочих станций, firewall, backup/restore
   и реальное внедрение требуют отдельного согласованного этапа. Это не production-развёртывание.
3. Windows ACL каталога ключей настраиваются оператором; проверена Unix-платформа/macOS+Linux Docker.
4. Ротация сертификатов Data Protection не автоматизирована. Нужно сохранять key ring и закрытый
   сертификат; Development volume не переносить в Production. Без них старые cookies не восстановить.
5. Rate limiter хранится в памяти одного процесса и сбрасывается при рестарте. Account lockout сохраняется.
6. Logout удаляет cookie текущего браузера; отдельного отзыва украденных сессий/управления сессиями нет.
7. Readiness проверяет соединение с PostgreSQL, а не актуальность схемы.
8. Предупреждение Vite о chunk ~881 kB (285 kB gzip) и npm/macOS fsevents остаются. Сборку не блокируют.
9. Alpine/Npgsql при CLI-подключении сообщает об отсутствии libgssapi_krb5.so.2; password authentication
   и обе команды миграции завершаются успешно. Kerberos/GSSAPI в текущей конфигурации не используется.
   На первом применении EF также залогировал отсутствие ещё не созданной __EFMigrationsHistory,
   затем успешно создал схему; повторное применение прошло без изменений.

## 7. Git и следующие действия

Новые файлы frontend:

- `src/features/auth/types.ts`, `safeReturnPath.ts`, `safeReturnPath.test.ts`.
- `src/features/auth/api/auth.ts`, `errors.ts`, `auth.test.ts`.
- `src/features/auth/hooks/useCurrentUser.ts`, `useAuthMutations.ts`.
- `src/features/auth/components/LoginPage.tsx`, `AuthRoutes.tsx`, `UserMenu.tsx`, `Authentication.test.tsx`.
- `src/test/setup.ts`, `src/test/authServer.ts`, `vitest.config.ts`.

Изменённые файлы frontend: `package.json`, `package-lock.json`, `tsconfig.json`, `src/styles.css`,
`src/app/router/AppRouter.tsx`, `src/app/layouts/AppLayout.tsx`, `src/pages/PlaceholderPage.tsx`.
Добавлен `scripts/auth-browser-environment.mjs`, изменён `scripts/smoke.mjs`.
Документация: PROJECT_STATE.md, NEXT_STEPS.md, README.md, ROADMAP.md, CHATGPT_HANDOFF.md.

Исходный HEAD Stage 2.2 — `6d6275c feat: add secure backend authentication with Identity`.
До изменений единственным untracked-файлом был CHATGPT_HANDOFF.md; он прочитан и обновлён по заданию
с сохранением истории. Коммиты и push не выполнялись. Обновлены PROJECT_STATE, NEXT_STEPS,
README, ROADMAP и CHATGPT_HANDOFF. Backend, AGENTS, REQUIREMENTS и ARCHITECTURE сохранены.

Владелец проверяет вход/выход по README и принимает либо возвращает Stage 2.2 на доработку.
При отсутствии рабочей учётной записи он создаёт первоначальный Admin со своим паролем через CLI.
Предлагаемый коммит: `feat: add React cookie authentication and protected routes`.
Stage 2.3 и бизнес-этапы не разрешены. После отчёта работа останавливается.
