# SchoolCRM

SchoolCRM — локальная система для IT-заявок, учёта оборудования и поручений руководителя.

**Foundation:** принят владельцем и загружен на GitHub.
**Stage 2.1:** Backend Authentication принят владельцем.
**Stage 2.2:** Frontend Authentication принят владельцем (подтверждено в задании 2.3.1).
**Текущий этап:** Stage 2.3.1 — Backend User Management: реализован, ожидает Code Review владельца.
**Stage 2.3.2:** не начат и не разрешён.

## Реализовано

- .NET 10: Api → Application/Infrastructure, Infrastructure → Application/Domain, Application → Domain.
- ASP.NET Core Identity, PostgreSQL/EF Core, миграция семи таблиц Identity.
- Пользователь: Guid, логин, отображаемое имя сотрудника; несколько ролей на пользователя.
- Роли Admin, Manager, Teacher и отдельные серверные политики с такими же именами.
- Cookie authentication, CSRF для login/logout/Users API/смены пароля, lockout и ограничение частоты входа.
- Admin-only Users API: поиск, пагинация, роли Teacher/Manager, disable/enable, временный пароль и reset.
- Обязательная смена временного пароля; отзыв cookies при следующем запросе после изменения stamp.
- Явные CLI-команды миграции и первоначального создания администратора.
- Постоянные ключи Data Protection; в Production обязательно шифрование сертификатом.
- Serilog, безопасные ProblemDetails, OpenAPI только в Development, health endpoints.
- React `/login`: Ant Design Form, валидация, показ пароля, состояния загрузки и ошибки на русском.
- Единый текущий пользователь через TanStack Query `/me`, защищённые маршруты и безопасный возврат после входа.
- Имя/роли и выход в Header; очистка приватного query cache после logout. Навигационные заглушки сохранены.
- Docker Compose: PostgreSQL, API, Caddy; наружу опубликован только localhost-порт Caddy.

Заявки, оборудование, кабинеты, поручения и Dashboard со статистикой не реализованы.
Ученики, оценки, посещаемость и управление учебным процессом не входят в SchoolCRM.

## Окружение и зависимости

Проверенное окружение Foundation: .NET SDK 10.0.402, Node.js 24.22.0 LTS, npm 11.19.1,
Docker 29.9.1, Compose 5.6.0. Нужен работающий Docker Engine.

SDK закреплён в global.json, NuGet — в csproj/packages.lock.json, npm — в package-lock.json.
Identity/EF Core 10.0.13, Npgsql provider 10.0.3. Локальный dotnet-ef 10.0.13 закреплён
в .config/dotnet-tools.json. Major-версии существующих зависимостей не менялись.
Для первой сборки нужны реестры пакетов/образов или готовые кеши. Обычная работа не требует
интернета; внешних CDN нет.

## Локальный запуск

```bash
node scripts/create-local-env.mjs
docker compose config --quiet
docker compose build
docker compose up -d --wait schoolcrm-db
docker compose run --rm --no-deps schoolcrm-api --migrate-database
docker compose up -d --wait
docker compose ps
```

Открыть [SchoolCRM](http://127.0.0.1:8080). Без сессии приложение перенаправляет на `/login`.
Скрипт создаёт .env с правами 0600 и случайным
паролем PostgreSQL; существующий файл не перезаписывает и пароль не выводит.
Переменные описаны в .env.example. Не меняйте пароль существующей БД простым редактированием .env.

Compose предназначен **для localhost Development через HTTP**. Образ API по умолчанию использует
Production; переключение сделано явно только в локальном Compose. Благодаря этому HTTP localhost
работает, а production-требования cookies и ключей остаются строгими.

Миграции не запускаются автоматически. Применить их отдельной командой после сборки:

```bash
docker compose run --rm --no-deps schoolcrm-api --migrate-database
```

Команда применяет Identity-миграции в настроенной БД; она не создаёт администратора.
Миграция 20261021052133_UserManagement добавляет IsActive=true, MustChangePassword=false,
CreatedAt и UpdatedAt, сохраняя пользователей, пароли и роли. CreatedAt прежних пользователей
равен времени миграции: прежняя схема не хранила эту дату. Применяйте миграции до запуска нового API.
Перед применением к БД с ценными данными необходимы резервная копия и просмотр миграции.
Readiness пока проверяет подключение к PostgreSQL, а не актуальность схемы.

```bash
docker compose stop
docker compose up -d --wait
docker compose logs --tail=100 schoolcrm-api schoolcrm-web
```

Остановка и пересоздание контейнеров сохраняют volumes. Не удаляйте volumes при обычном обновлении.
Не публикуйте вывод полного docker compose config/docker inspect: там могут быть секреты.
Используйте docker compose config --quiet.

## Первоначальный администратор

Автоматических, стандартных и демонстрационных учётных записей нет. Пароль выбирает владелец.
CLI не принимает пароль аргументом командной строки или значением переменной окружения — только
путь к отдельному файлу. Создание выполняется один раз; повторный запуск для того же логина и
отображаемого имени ничего не меняет, включая пароль. Занятый логин другого пользователя и попытка
создать ещё одного первоначального Admin завершаются ошибкой. Роли и пользователь создаются
атомарно, параллельные инициализации сериализуются блокировкой PostgreSQL.

Создайте временный файл пароля **вне репозитория**, доступный только владельцу. Например, в терминале
с Python 3 (ввод скрыт, файл не перезаписывается):

```bash
mkdir -p "$HOME/.config/schoolcrm"
chmod 700 "$HOME/.config/schoolcrm"
python3 - <<'PY'
# -*- coding: utf-8 -*-
import getpass, os
password = getpass.getpass('Первоначальный пароль Admin: ')
if password != getpass.getpass('Повторите пароль: '):
    raise SystemExit('Пароли не совпадают')
path = os.path.expanduser('~/.config/schoolcrm/bootstrap-password')
fd = os.open(path, os.O_WRONLY | os.O_CREAT | os.O_EXCL, 0o600)
with os.fdopen(fd, 'w') as secret:
    secret.write(password)
PY
```

Пароль: минимум 12 символов, минимум четыре различных символа, заглавная и строчная буква,
цифра и специальный символ; максимум для bootstrap — 128 символов.

Замените значения логина и имени своими; **это не готовая учётная запись**:

```bash
docker compose run --rm --no-deps \
  --volume "$HOME/.config/schoolcrm/bootstrap-password:/run/secrets/bootstrap-password:ro" \
  -e BootstrapAdmin__UserName='<логин-владельца>' \
  -e BootstrapAdmin__DisplayName='<отображаемое-имя>' \
  -e BootstrapAdmin__PasswordFile=/run/secrets/bootstrap-password \
  schoolcrm-api --initialize-auth
```

API-контейнер работает от непривилегированного пользователя. На Linux файл должен быть доступен
UID контейнера (по умолчанию 1654); настройте владельца/ACL адресно, не открывайте чтение всем.
После успешной инициализации удалите временный файл пароля и снимите mount из своих конфигураций.
Не добавляйте пароль в .env, Git, shell history, образ или логи. В этой итерации агент не создаёт и не меняет
Admin в рабочей БД; существующая учётная запись владельца сохраняется. Автотесты создают только случайные вымышленные аккаунты в отдельном сервере БД.

## Контракт API

| Endpoint | Доступ / результат |
|---|---|
| GET /api/auth/csrf | Анонимно; 200 {requestToken, headerName}, CSRF cookie |
| POST /api/auth/login | JSON {userName,password} и CSRF; 200 текущий пользователь с mustChangePassword + session cookie |
| POST /api/auth/logout | Авторизация и свежий CSRF; 204, удаление cookie текущего браузера |
| GET /api/auth/me | Авторизация; 200 {id,userName,displayName,roles,mustChangePassword} |
| POST /api/auth/change-password | Ограниченная сессия, CSRF, JSON {currentPassword,newPassword}; 204 + logout |
| GET /api/health/live | Анонимно; 200, без обращения к БД |
| GET /api/health/ready | Анонимно; 200 при соединении с БД, иначе безопасный 503 |

Для браузерного клиента: запросить csrf, сохранить cookies браузером и передать requestToken в
заголовке X-CSRF-TOKEN при login. После входа **получить новый токен**, привязанный к пользователю;
он нужен для logout и последующих изменений. После logout снова получить анонимный токен перед
новым входом. Токен другого браузера, неверный/отсутствующий токен или анонимный токен после входа
отклоняется. Cookies и токен передаются в рамках одного origin; CORS не включён.

Ошибки: 400 — валидация/CSRF, 401 — вход не выполнен или общая ошибка входа, 403 — роль не допускает
операцию, 429 — частота входа превышена (Retry-After). Ответы — ProblemDetails, auth — no-store.
Неверный пароль, отсутствующий логин и блокировка дают одинаковую ошибку без раскрытия аккаунта.
Неверный JSON получает безопасный 400. Пароли, хеши, security stamps и внутренние исключения не
включаются в API. Публичной регистрации нет. Users API доступен только Admin.

React получает CSRF перед **каждым** login/logout и использует `headerName` из ответа сервера.
Токен живёт только в рамках операции и не кешируется; поэтому logout после login автоматически
получает токен текущей identity. При CSRF 400 форма предлагает повторить действие с новым токеном,
без автоматического повторения POST. Браузер сам передаёт same-origin HttpOnly cookies.
В localStorage/sessionStorage не сохраняются ни сессия, ни CSRF, ни пароль.

Пользователь хранится в одной Query `['auth','current-user']`, источник — `/api/auth/me`.
После login выполняется новый `/me`. При logout отменяются незавершённые query и удаляется
приватный кеш, текущий пользователь становится null. Уже истёкшая сессия (logout 401) также
очищается; остальные ошибки выхода сохраняют текущего пользователя и позволяют повторить операцию.
Сетевая ошибка `/me` показывает повторную проверку, не выдавая её за logout. 403 не означает 401.
Автоматического polling/retry auth нет; повторная проверка возможна при фокусе/восстановлении сети.

Пять неуспешных попыток блокируют аккаунт на 15 минут. Дополнительно допускается суммарно 20 запросов login/change-password
в минуту на IP без очереди. Счётчик аккаунта хранится в PostgreSQL; IP limiter работает в памяти
одного процесса и сбрасывается при перезапуске. В текущей архитектуре один экземпляр API.
Cookies HttpOnly, SameSite=Strict, host-only, Path=/; срок ticket 8 часов, без sliding expiration
и remember-me. Secure включён всегда вне Development, в Development — при HTTPS-запросе.
Активность и SecurityStamp проверяются в БД при каждом запросе с cookie: после disable, изменения
профиля/ролей или reset старые cookies дают 401 уже на следующем запросе. Дополнительно сохранён
штатный Identity validator раз в 5 минут для обновления principal. Уже начавшийся запрос не прерывается. Logout удаляет cookie текущего браузера;
он не является механизмом отзыва украденной копии cookie.

Политики Admin, Manager и Teacher требуют одноимённую роль. Admin **не** проходит Manager-политику
без отдельно назначенной роли Manager. Проверки владельца конкретной заявки/поручения будут
добавлены вместе с этими модулями. Тестовые endpoints проверки ролей отсутствуют в production API.
При добавлении будущих изменяющих endpoints обязательны backend-авторизация и CsrfValidationFilter.

## Users API — Stage 2.3.1

Все маршруты ниже требуют Admin, ответы — `Cache-Control: no-store`. Каждый POST/PUT требует
свежий CSRF-токен из `/api/auth/csrf` в указанном сервером `headerName`, с теми же cookies.
В Production требуется HTTPS. Manager/Teacher получают 403, анонимный клиент — 401.

| Endpoint | Запрос / результат |
|---|---|
| GET /api/users | `{items,page,pageSize,totalCount}`; page=1, pageSize=20 по умолчанию |
| GET /api/users/{id} | Публичная карточка пользователя |
| POST /api/users | `{userName,displayName,roles}` → 201 `{user,temporaryPassword}`, Location карточки |
| PUT /api/users/{id} | `{userName,displayName}` → обновлённая карточка |
| PUT /api/users/{id}/roles | `{roles:["Teacher","Manager"]}` → обновлённая карточка |
| POST /api/users/{id}/disable | Отключить → карточка; прежние cookies отозваны |
| POST /api/users/{id}/enable | Включить → карточка; требуется новый login |
| POST /api/users/{id}/reset-password | Новый `{user,temporaryPassword}`; прежний пароль/cookies отозваны |

Фильтры GET: `search` (до 256 символов; подстрока логина или имени без учёта регистра), `role`
(Admin/Manager/Teacher), `isActive` (true/false). Пагинация: page 1–1000000, pageSize 1–100.
Порядок фиксирован: NormalizedUserName, затем Id. Пустой результат — items=[], totalCount=0.
Карточка: `{id,userName,displayName,roles,isActive,mustChangePassword,createdAt,updatedAt}`.
Email не обязателен; DTO не раскрывают внутренние поля Identity и не позволяют их изменять.

Логин: до 256 символов, латинские буквы/цифры/`-._@+`, уникальность без учёта регистра.
Имя: непустое, до 200 символов, без управляющих символов. Допустимы Teacher, Manager или обе
роли без повторов. Назначение Admin запрещено. Все изменения любого аккаунта, уже имеющего
Admin (включая текущего и несколько ролей), запрещены через Users API. Bootstrap CLI сохранена.
Изменения атомарны и используют Identity, EF transaction и блокировку строки пользователя.

400 — данные/UUID/CSRF; 404 — нет пользователя; 409 — занятый логин, конкурентное изменение
или недопустимый переход. Повторное disable/enable — 409; reset отключённого пользователя — 409.
IsActive отделён от временного lockout: enable/reset не снимают lockout после неверных паролей.

Сервер генерирует временный пароль из 32 случайных байтов; стандартных паролей нет.
Он выдаётся Admin **один раз** в ответе создания/reset и не сохраняется открытым текстом.
Получайте его только в защищённом ответе и передавайте сотруднику лично безопасным способом.
Не сохраняйте ответ в логах, shell history, URL, репозитории или документах; не пересылайте его
через email/Telegram. При потере ответа выполните новый reset. В реальной сети используйте HTTPS.

После login с временным паролем `mustChangePassword=true`. Сервер разрешает только csrf/me/logout
и POST `/api/auth/change-password`; остальные `/api` запросы получают 403 с `code=password_change_required`.
React автоматически показывает обязательную форму вместо защищённых страниц, в том числе после reload.
POST change-password принимает `{currentPassword,newPassword}`, требует свежий CSRF и ограниченную
сессию. Новый пароль отличается от временного и соответствует прежней Identity policy:
12–256 символов, минимум 4 разных, оба регистра, цифра и спецсимвол. Ошибочные попытки учитывают lockout,
а запросы используют общий auth rate limiter. Успех — 204, завершение сессии и повторный login.
Для аккаунта без флага обязательной смены операция возвращает 409. Это не общий UI профиля.

Ручная проверка API (используйте вымышленных сотрудников в disposable fixture ниже):

1. Войти существующим Admin, сохранив cookies; запросить новый `/api/auth/csrf`.
2. POST `/api/users` с собственным вымышленным логином, именем и `roles:["Teacher"]`.
   Проверить 201/Location/no-store; временный пароль прочитать только в этом ответе.
3. GET `/api/users?search=<логин>&role=Teacher&isActive=true&page=1&pageSize=10`, GET карточки.
   Проверить состав полей и отсутствие секретов. Повторить создание с тем же логином: 409.
4. В отдельном браузерном профиле войти созданным сотрудником: должна появиться форма смены.
   До смены `/api/users` и другие закрытые `/api` недоступны; csrf/me/logout разрешены.
   Сменить пароль, войти заново, проверить `mustChangePassword=false`.
5. Под Admin изменить имя/логин через PUT, затем роли на Teacher+Manager. Проверить сохранённые
   роли и 401 на старой cookie сотрудника; после нового login он по-прежнему не управляет Users.
6. Disable сотрудника: старый `/me` и новый login дают 401. Enable: новый login работает,
   прежняя cookie не восстанавливается. Повторные переходы дают 409.
7. Reset: старые пароль/cookies больше не работают; новый временный пароль снова требует смены.
8. Повторить изменяющий запрос без CSRF/с неверным токеном: 400 и отсутствие изменений.
   Любое изменение Admin через Users API: 403; назначение роли Admin сотруднику: 400.
9. Завершить временное окружение. Не изменять рабочую учётную запись владельца ради проверки.

Запросы можно отправлять из same-origin браузерного клиента или HTTP-клиента с cookie jar;
не помещайте реальные пароли в аргументы командной строки. Frontend Users UI на этом этапе отсутствует.
Контракты доступны в Development OpenAPI `/api/openapi/v1.json`.

## Ключи Data Protection и Production

Compose сохраняет ключи в named volume schoolcrm_data-protection-keys по пути
/var/lib/schoolcrm/keys. В Linux/macOS каталог имеет права 0700; в Development ключи защищены
правами каталога, без шифрования сертификатом. Не коммитьте и не публикуйте ключи. Фиксированное
имя приложения SchoolCRM и сохранённый key ring позволяют читать cookies после пересоздания API.

В Production запуск требует:

- DataProtection__KeysPath — абсолютный постоянный каталог вне приложения, доступный только API.
- DataProtection__CertificatePath — read-only PFX с закрытым RSA-ключом от 2048 бит.
- DataProtection__CertificatePasswordFile — read-only файл пароля PFX, если он защищён паролем.
- ASPNETCORE_ENVIRONMENT=Production, доверенный HTTPS и закрытый от пользователей backend.
- При TLS termination: ReverseProxy__KnownProxies__0 (и последующие индексы) — точные IP доверенных
  proxy. Принимается один переход X-Forwarded-Proto/X-Forwarded-For только от этих адресов.

Используйте отдельный production key ring: незашифрованные ключи Development при запуске Production отклоняются.
Без конфигурации ключей/сертификата Production не стартует; auth-запросы по HTTP отклоняются с 400.
Произвольный X-Forwarded-Proto не включает HTTPS. Health остаётся доступен внутренним проверкам.
Файлы сертификата и пароля монтируются отдельно, не копируются в образ. На Windows требуется
ограничить ACL каталога служебной учётной записью; Unix permissions там не применяются.

Сохраняйте резервные копии key ring **и** сертификата с закрытым ключом, с ограниченным доступом.
Пересоздание контейнера сохраняет cookies, удаление volume или потеря сертификата — нет.
Ротация сертификата требует сохранения доступа к старым ключам и отдельной процедуры; эта итерация
не реализует управление сертификатами. HTTPS/Caddy production, firewall, backup/restore остаются
задачами отдельного согласованного развёртывания; локальный Compose для школы не предназначен.

## Сеть

Только Caddy публикует 127.0.0.1:${WEB_PORT:-8080}:80. API и PostgreSQL не имеют host ports.
Сеть web: только Caddy/API, bridge для localhost-публикации; database: только API/PostgreSQL,
internal:true. Web-контейнер не подключён к database. Caddy сохраняет /api при проксировании,
неизвестные API-маршруты возвращают ProblemDetails, SPA fallback обслуживает frontend-маршруты.

## Проверки

```bash
dotnet restore backend/SchoolCRM.slnx --locked-mode
dotnet build backend/SchoolCRM.slnx --no-restore
dotnet test backend/SchoolCRM.slnx --no-build
node scripts/test-backend.mjs
```

Последняя команда собирает Docker test target, создаёт отдельную временную сеть и PostgreSQL
без published ports и volumes, использует случайный пароль в временном файле 0600, запускает
все тесты и удаляет только свои контейнеры/сеть. Рабочий Compose и его БД не используются.
Каждый auth-тест дополнительно создаёт собственную случайную БД и применяет реальную миграцию.
Для внешнего тестового PostgreSQL можно задать SCHOOLCRM_TEST_CONNECTION_STRING: сервер должен
быть выделен для тестов, пользователь — иметь CREATEDB. Без подключения PostgreSQL-тесты явно
Skipped; это не считается проверкой аутентификации. InMemory не используется.

```bash
cd frontend
npm ci
npm run typecheck
npm test
npm run build
```

После запуска Compose из корня:

```bash
node scripts/smoke.mjs
```

Smoke проверяет live/ready, auth без учётных данных, отказ login без CSRF, API 404/405, OpenAPI,
локальные JS/CSS и SPA fallback. Для Production задайте SCHOOLCRM_OPENAPI=false и HTTPS SCHOOLCRM_URL.
Скрипт не заменяет браузерную проверку React. OpenAPI /api/openapi/v1.json доступен только в Development.

Frontend-тесты используют Vitest 5 (совместим с Vite 8/Node 24), Testing Library и jsdom,
только как dev dependencies. Компоненты работают с реальными Form/Router/Query и заменённым
Axios transport. Проверяется 41 сценарий формы, обязательной смены пароля, ошибок, CSRF, текущего пользователя,
защиты/возврата маршрутов, восстановления и logout с отменой незавершённых приватных query.
Это не заменяет браузерную интеграцию с настоящим API.

Для повторения браузерной проверки с вымышленным пользователем и отдельной временной БД:

```bash
docker compose build
node scripts/auth-browser-environment.mjs
```

Скрипт использует уже собранные образы стандартного Compose-проекта `schoolcrm`, создаёт отдельные
сети/контейнеры, PostgreSQL и key ring в tmpfs, применяет миграцию и создаёт вымышленного
сотрудника Admin + Teacher со случайным паролем. API/БД не публикуются, Caddy — только localhost:18080.
Он печатает URL и путь к временному файлу реквизитов (0600, вне Git), но не пароль.
Откройте этот файл локально для входа; не добавляйте его содержимое в Git или отчёт.
Используйте именно `http://localhost:18080`, чтобы отделить cookie host от рабочего `127.0.0.1`.
При занятом порте задайте `SCHOOLCRM_BROWSER_PORT=18081`. Ctrl+C останавливает и удаляет только
этот временный проект и его реквизиты. Рабочий Compose/БД/volumes не используются.
Это воспроизводимое окружение; браузерные действия не запускаются скриптом автоматически.

Ручная проверка Stage 2.2 (в fixture либо со своей рабочей учётной записью):

1. Открыть `/equipment` без сессии: появляется `/login`, защищённого Layout нет.
2. Отправить пустую форму, проверить обязательные поля и переключатель видимости пароля.
3. Один раз проверить неверный пароль: общее сообщение без раскрытия аккаунта. Не делать серию
   ошибок на рабочей учётной записи — действует lockout.
4. Войти: откроется исходный `/equipment`, Header покажет имя и фактически назначенные роли.
5. Обновить страницу, открыть `/login`: действующая сессия сохраняется, login перенаправляет на главную.
6. На главной проверить API/БД и «Обновить», пройти пункты меню и вложенный URL.
7. Через меню сотрудника нажать «Выйти»: появляется login, перезагрузка `/tasks` снова требует входа.
8. При необходимости повторить login/logout; после смены identity не должно быть CSRF-ошибки.

Вход владельца рабочей учётной записью и Production HTTPS в этой итерации — **Not Verified**.
Фактически проверены настоящий браузер/Caddy/API/PostgreSQL во временном localhost fixture,
включая ошибку соединения при остановке только тестового Caddy и успешный повтор после запуска.

Для Vite при работающем Compose:

```bash
cd frontend
SCHOOLCRM_API_PROXY_TARGET=http://127.0.0.1:8080 npm run dev
```

dotnet-ef для разработчика: dotnet tool restore; затем миграционные команды с
--project backend/src/SchoolCRM.Infrastructure и ConnectionStrings__SchoolCrm из защищённого окружения.
Секрет не подставлять в текст команды или исходники. Для Docker штатно используйте CLI выше.

## Ограничения и Git

Результаты проверок и ограничения фиксируются в PROJECT_STATE.md. Прежнее предупреждение Vite
о JS chunk примерно 881 kB (285 kB gzip) и предупреждение npm/macOS о fsevents не мешают сборке.

Stage 2.3.1 реализован и ожидает Code Review владельца. Stage 2.3.2 (Users UI) не начат и требует
отдельного разрешения. Production-внедрение и реальные данные не разрешены.
Коммит и push — только по команде владельца. Предлагаемый коммит:
feat: add secure backend user management and required password change.
