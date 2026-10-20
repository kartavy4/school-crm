# SchoolCRM — Project State

**Версия документа:** 1.2
**Статус проекта:** In Progress
**Текущий этап:** Stage 2.1 — Backend Authentication: реализован и проверен, ожидает приёмки владельцем
**Foundation:** Completed — принят владельцем и загружен на GitHub
**Stage 2.2:** Not Authorized
**Последнее документированное состояние:** 20.10.2026

## 1. Область работ

SchoolCRM остаётся инструментом для IT-заявок, оборудования и поручений руководителя.
Stage 0 и Foundation завершены. Владелец явно разрешил только первую итерацию Authentication —
серверную аутентификацию. Новые бизнес-модули и frontend-страницы не добавлены.
AGENTS.md и REQUIREMENTS.md не изменены; зависимости четырёх backend-проектов сохранены.
В ARCHITECTURE.md изменена только запись текущего этапа; архитектурные решения сохранены.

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

Миграция применена отдельной CLI-командой к локальной Development-БД; повторный запуск подтвердил
актуальную схему. Проверены одна запись миграции и **0 пользователей**. Агент не создавал Admin
в этой БД и не назначал владельцу пароль. Роли появятся при явном --initialize-auth владельцем.

scripts/test-backend.mjs запускает отдельную временную PostgreSQL с tmpfs и случайным паролем,
без опубликованных портов и постоянных volumes. Тесты создают собственные случайные БД с реальной
миграцией; удаляются только созданные ими ресурсы. Рабочий Compose тестами не используется.

## 5. Выполненные проверки

Все результаты ниже получены фактическим запуском 20.10.2026.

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

## 6. Ограничения

1. Stage 2.1 ожидает приёмки владельцем; Stage 2 целиком не завершён. Страница входа, frontend auth,
   управление пользователями/паролями и защищённая навигация не реализованы. Frontend-код сохранён,
   включая прежние подписи Foundation на заглушках.
2. Production HTTPS/Caddy, точные KnownProxies, сертификаты рабочих станций, firewall, backup/restore
   и реальное внедрение требуют отдельного согласованного этапа. Это не production-развёртывание.
3. Windows ACL каталога ключей настраиваются оператором; проверена Unix-платформа/macOS+Linux Docker.
4. Ротация сертификатов Data Protection не автоматизирована. Нужно сохранять key ring и закрытый
   сертификат; Development volume не переносить в Production. Без них старые cookies не восстановить.
5. Rate limiter хранится в памяти одного процесса и сбрасывается при рестарте. Account lockout сохраняется.
6. Logout удаляет cookie текущего браузера; отдельного отзыва украденных сессий/управления сессиями нет.
7. Readiness проверяет соединение с PostgreSQL, а не актуальность схемы.
8. Прежнее предупреждение Vite о chunk ~816 kB (265 kB gzip) и npm/macOS fsevents остаются.
9. Alpine/Npgsql при CLI-подключении сообщает об отсутствии libgssapi_krb5.so.2; password authentication
   и обе команды миграции завершаются успешно. Kerberos/GSSAPI в текущей конфигурации не используется.
   На первом применении EF также залогировал отсутствие ещё не созданной __EFMigrationsHistory,
   затем успешно создал схему; повторное применение прошло без изменений.

## 7. Git и следующие действия

Исходное состояние Git было чистым, Foundation — commit e44c761. Коммиты и push в этой итерации
не выполнялись. Обновлены PROJECT_STATE, NEXT_STEPS, README, ROADMAP и текущий статус ARCHITECTURE.

Владелец проверяет результат и создаёт первоначальный Admin со своим паролем по README.
Предлагаемый коммит: feat: add secure backend authentication with Identity.
Stage 2.2 и следующие бизнес-этапы не разрешены. После отчёта работа останавливается.
