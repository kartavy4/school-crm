# SchoolCRM

SchoolCRM — локальная система для IT-заявок, учёта оборудования и поручений руководителя.

**Текущий этап:** Stage 1 — Foundation (In Progress).  
**Stage 0:** Completed — первоначальный аудит принят, семь документов проверены, статусные неточности исправлены.  
**Следующий этап:** Authentication — не разрешён.

## Что входит в Foundation

- .NET 10 solution: Api, Application, Domain, Infrastructure.
- ASP.NET Core API: DI, Serilog, обработка исключений и ProblemDetails.
- Пустой EF Core AppDbContext и PostgreSQL provider. Бизнес-таблиц и миграций пока нет.
- `GET /api/health/live` — работа API без проверки БД.
- `GET /api/health/ready` — реальное подключение к PostgreSQL; 503 при отказе БД.
- React, TypeScript, Ant Design, React Router, TanStack Query, Axios.
- Русский интерфейс: главная со статусами и заглушки «Заявки», «Оборудование», «Кабинеты», «Поручения».
- Docker Compose: PostgreSQL, API и Caddy со статическими файлами React.
- UnitTests и IntegrationTests; HTTP smoke script.

Авторизация, пользователи, оборудование, заявки, поручения и статистика ещё **не реализованы**.
SchoolCRM не включает учеников, оценки, посещаемость, расписания и управление учебным процессом.

## Требования к окружению

Проверенные локальные инструменты:

| Инструмент | Версия |
|---|---|
| .NET SDK | 10.0.402 |
| Node.js | 24.22.0 LTS |
| npm | 11.19.1 |
| Docker | 29.9.1 |
| Docker Compose | 5.6.0 |
| Git | 2.54.0 |

Docker Engine должен быть запущен. На macOS используется уже установленный Docker Desktop.
Системные инструменты проект автоматически не устанавливает.

Версии .NET-пакетов закреплены в csproj и packages.lock.json; SDK — в global.json.
Frontend-зависимости закреплены в package.json и package-lock.json.

Основные зависимости: EF Core 10.0.13, Npgsql provider 10.0.3, Serilog.AspNetCore 10.0.0;
React 19.3.1, TypeScript 7.0.2, Vite 8.3.4, Ant Design 6.6.7, React Router 7.18.4,
TanStack Query 5.104.5, Axios 1.20.0.

Образы: .NET SDK 10.0.402 / ASP.NET Core 10.0.13 (Alpine 3.24), PostgreSQL 17.11,
Node.js 24.22.0, Caddy 2.11.7.

При первой сборке нужны доступ к NuGet/npm/реестрам образов или заранее подготовленные кеши.
Для обычной работы собранного приложения внешний интернет не требуется; CDN не используются.

## Структура

```text
schoolcrm/
├── backend/
│   ├── SchoolCRM.slnx
│   ├── Directory.Build.props
│   ├── Dockerfile
│   ├── src/
│   │   ├── SchoolCRM.Api/
│   │   ├── SchoolCRM.Application/
│   │   ├── SchoolCRM.Domain/
│   │   └── SchoolCRM.Infrastructure/
│   └── tests/
│       ├── SchoolCRM.UnitTests/
│       └── SchoolCRM.IntegrationTests/
├── frontend/
│   ├── src/{app,api,pages}/
│   ├── Dockerfile
│   ├── Caddyfile
│   └── package-lock.json
├── scripts/
│   ├── create-local-env.mjs
│   └── smoke.mjs
├── docker-compose.yml
├── global.json
├── .env.example
├── .gitignore
├── .dockerignore
└── семь Markdown-документов проекта
```

Domain не зависит от других проектов; Application зависит от Domain;
Infrastructure — от Application/Domain; Api — от Application/Infrastructure.
Неиспользуемые бизнес-папки и абстракции заранее не создаются.

## Локальный запуск

В корне проекта:

```bash
node scripts/create-local-env.mjs
docker compose config --quiet
docker compose build
docker compose up -d --wait
docker compose ps
```

Открыть [SchoolCRM](http://127.0.0.1:8080).

Скрипт создаёт `.env` со случайным локальным паролем и правами 0600. Существующий файл
не перезаписывается. Пароль не выводится. `.env` исключён из Git и Docker build context.
Для ручной настройки используйте `.env.example`, заполнив POSTGRES_PASSWORD случайным значением.
Не меняйте пароль существующей БД простым редактированием `.env`: это не обновляет пароль в PostgreSQL.

Параметры: POSTGRES_DB, POSTGRES_USER, POSTGRES_PASSWORD и WEB_PORT (по умолчанию 8080).
Не используйте реальные школьные данные или рабочие пароли.

`docker compose config --quiet` проверяет конфигурацию без вывода секретов.
Обычный `docker compose config` и полный `docker inspect` могут раскрыть значения окружения;
не публикуйте их вывод.

Просмотр состояния и логов:

```bash
docker compose ps
docker compose logs --tail=100 schoolcrm-api schoolcrm-web
docker compose logs --tail=100 schoolcrm-db
```

Остановка с сохранением контейнеров и данных:

```bash
docker compose stop
```

Повторный запуск:

```bash
docker compose up -d --wait
```

PostgreSQL хранит данные в named volume `schoolcrm_postgres-data`.
Удалять этот volume для обычной остановки или обновления приложения не нужно.
Volume не заменяет резервное копирование; production backup и восстановление относятся к будущим этапам.

## Сеть и Caddy

- `schoolcrm_web`: только Caddy и API.
- `schoolcrm_database`: только API и PostgreSQL.
- Database network имеет `internal: true`; web — отдельная project bridge-сеть для публикации Caddy на localhost.
  Docker не публикует порт контейнера, подключённого только к `internal: true` сетям.
  Обе сети отдельны от других Compose-проектов; к web подключены только Caddy/API.
- Порт Caddy опубликован только как `127.0.0.1:${WEB_PORT}:80`.
- У API и PostgreSQL нет опубликованных host ports.
- Web-контейнер не подключён к сети БД.

Caddy сохраняет `/api` при проксировании. `/api` и `/api/*` обрабатываются отдельно от SPA fallback.
Неизвестный API-маршрут возвращает HTTP 404 ProblemDetails, а не HTML React.
Frontend использует относительный `/api` и тот же origin.

HTTP разрешён только для текущего запуска на localhost. Развёртывание в школьной сети
потребует отдельного разрешения, HTTPS, доверенных сертификатов, firewall и проверки безопасности.
Настройка доверенных Forwarded Headers понадобится при HTTPS termination на Caddy.

## Проверки

Backend:

```bash
dotnet restore backend/SchoolCRM.slnx --locked-mode
dotnet build backend/SchoolCRM.slnx --no-restore
dotnet test backend/SchoolCRM.slnx --no-build
```

UnitTests содержит проверку безопасного ответа обработчика исключений: внутренние детали
и чувствительное сообщение исключения не попадают в HTTP-ответ. Искусственные тесты доменных правил не добавлены.

IntegrationTests проверяет live без БД, safe readiness 503, 404 ProblemDetails, запрет POST
для health endpoints и OpenAPI только в Development. Тест с реальной PostgreSQL явно пропускается,
если не настроено тестовое подключение. Пропуск не означает успешную проверку БД.

### Полный прогон с настоящей PostgreSQL

Сначала запустите Compose. Создайте отдельную техническую тестовую БД без бизнес-таблиц:

```bash
docker compose exec -T schoolcrm-db sh -c 'psql -U "$POSTGRES_USER" -d "$POSTGRES_DB" -v ON_ERROR_STOP=1' <<'SQL'
SELECT 'CREATE DATABASE schoolcrm_foundation_test'
WHERE NOT EXISTS (SELECT FROM pg_database WHERE datname = 'schoolcrm_foundation_test')
\gexec
SQL
```

Соберите test target и запустите его во внутренней сети. Пароль берётся из `.env` и не выводится:

```bash
docker build --target test -t schoolcrm-tests -f backend/Dockerfile .
docker run --rm --network schoolcrm_database --env-file .env \
  -e SCHOOLCRM_TEST_DB_HOST=schoolcrm-db \
  -e POSTGRES_DB=schoolcrm_foundation_test schoolcrm-tests
```

Ожидаются 1 успешный unit test и 8 integration tests, без пропусков. Дополнительный постоянный Compose-сервис
для тестов не создаётся. Тест БД выполняет проверку соединения, а не создаёт бизнес-схему.
Для другого тестового окружения можно передать SCHOOLCRM_TEST_CONNECTION_STRING через окружение.

Frontend:

```bash
cd frontend
npm ci
npm run typecheck
npm run build
```

Из корня проекта после запуска Compose:

```bash
node scripts/smoke.mjs
```

Smoke script проверяет live/ready, API 404/405, локальные JS/CSS и SPA fallback для всех маршрутов.
Для другого web-порта задайте SCHOOLCRM_URL. Браузерную проверку React этот скрипт не заменяет.

Ручная проверка: открыть главную, дождаться статусов API/БД, нажать «Обновить», перейти по всем
пунктам меню, обновить вложенный URL и проверить страницу неизвестного frontend-маршрута.
Статус БД при недоступной проверке отображается как неизвестный, а не как подтверждённый отказ.

### Разработка frontend

При запущенном Compose:

```bash
cd frontend
SCHOOLCRM_API_PROXY_TARGET=http://127.0.0.1:8080 npm run dev
```

Vite привязан к localhost и проксирует `/api` через Caddy. По умолчанию target для отдельного
локального API — `http://127.0.0.1:5000`. Секреты БД во frontend не передаются.

OpenAPI JSON доступен только при ASPNETCORE_ENVIRONMENT=Development по адресу
`/api/openapi/v1.json`. В стандартном Compose используется Production, поэтому этот маршрут даёт 404.

## Ограничения и приёмка

- Foundation не является готовым школьным внедрением: авторизации и бизнес-функций нет.
- Пустой AppDbContext не требует миграций; автоматический Migrate/EnsureCreated не вызывается.
- Readiness проверяет соединение, а не будущую бизнес-схему или её актуальность.
- Vite сообщает о крупном JS chunk: примерно 816 kB до сжатия, 265 kB gzip. Сборка успешна;
  дальнейшая оптимизация загрузки не входит в текущий этап.
- npm ci на macOS может предупредить о необязательном install script fsevents; установка и сборка проходят.
- Реальные результаты проверок и ограничения записываются в PROJECT_STATE.md.
- Foundation остаётся In Progress до приёмки владельцем; Authentication автоматически не начинается.

## Документация и Git

AGENTS.md — постоянные инструкции; REQUIREMENTS.md — требования; ARCHITECTURE.md — архитектура;
ROADMAP.md — этапы; PROJECT_STATE.md — фактическое состояние; NEXT_STEPS.md — разрешённая задача.
AGENTS.md и REQUIREMENTS.md в Foundation не изменялись.

Git инициализирован в main. Коммиты и push выполняются только после явного разрешения владельца.
Предлагаемый первый коммит: `chore: initialize schoolcrm foundation`.
