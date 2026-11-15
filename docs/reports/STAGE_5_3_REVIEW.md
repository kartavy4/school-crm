# Stage 5.3 — независимый review и проверка

**14.11.2026 · Completed — Independent Review Passed / Verified / Locally Delivered / Published.**

Итоговый просмотр актуального diff и финальные проверки пройдены: **309 unit + 264 PostgreSQL
integration + 419 frontend tests**, без падений и пропусков. Блокирующие замечания устранены.
Доставка по AGENTS §16.1 прошла с backup/migration/preservation/health/HTTP/assets; реализация
опубликована commit `1fcdb4dbda4d553758fa1e25b0e838c60e50f13e`. Начальные замечания и неуспешные
прогоны ниже сохранены как история. Ручная проверка optional, не выполнялась.

Владелец разрешил следующую итерацию после 5.2: контроль руководителя, отмена поручения,
комментарии и история. Разработчик — прямой `minimax/MiniMax-M3.1-Flash`, основной агент —
архитектор и reviewer. Stage 6 не входит в задание. Исходный commit —
`cfd6fc2ca614836b75b140fe37d2d104f97d062c`.

## Первоначальное состояние реализации (история до исправлений)

В рабочем дереве появились backend/API/domain/persistence и frontend Tasks, новые тесты,
аддитивная миграция `20261114055509_TaskCommentsAndHistory`. Это не принятая поставка:
исправления и независимая проверка ещё не завершены. Новая миграция к основной БД не применялась.
Основной `http://localhost:8080` остаётся на 5.2 и десяти прежних миграциях.
Изменения 5.3 не закоммичены и не опубликованы.

## Первичные замечания, переданные разработчику

Ниже результаты **первичного** review. Исправление каждого пункта требует повторного просмотра
актуального diff и применимых тестов; список не утверждает, что замечания уже устранены.

1. **Блокер сборки:** девять ошибок в новых integration tests — конфликт helper `Status` с
   enum alias, а также возврат `Task<HttpResponseMessage>` из async-методов без `await`.
2. **Целостность истории:** ветки Completed/Cancelled в `CK_TaskHistoryEntries_Values`
   не требуют `NewStatus IS NOT NULL`. PostgreSQL CHECK пропускает UNKNOWN, поэтому проверка
   не исключает событие с отсутствующим новым статусом. Нужны исправление новой ещё не применённой
   миграции/модели и настоящие PostgreSQL regression tests.
3. **Достоверность CSRF-тестов:** новые request helpers подменяют явно переданный null свежим
   CSRF; missing-token cases фактически отправляют валидный токен. В двух activity tests
   переназначение, наоборот, отправляется без CSRF при ожидании 200.
4. **Тестовые данные:** self-assignment создаётся на Manager-only, хотя исполнитель должен иметь
   Admin. Сценарий следует проверять через Manager+Admin, не ослабляя правила назначения.
5. **Пагинация и SQL:** activity services делают visibility + count + paginated DTO projection
   (три SQL-запроса), новые tests ошибочно ожидают два. Нужны содержательные проверки постоянного
   числа запросов, SQL-пагинации/JOIN и отсутствия N+1.
6. **Конкурентность и атомарность:** последовательные cancel/complete и reassignment/comment
   не заменяют управляемые конкурентные проверки. Требуются проверки обеих очередностей,
   candidate-user activity/role race, отсутствия лишней истории при stale/rollback, upgrade
   с десяти миграций с сохранением старых данных/xmin/sequence и повторного применения.
   Порядок status UPDATE/history INSERT также требует проверки на совместимость с parent locks;
   гипотеза о deadlock не выдаётся за воспроизведённый дефект.
7. **Текущие имена:** тест переименовывает исполнителя, но проверяет только неизменённого автора
   Created. Требуется реальное событие AssigneeChanged и проверки подписей прежнего/нового
   исполнителя, инициатора и автора комментария при стабильных UUID.
8. **Frontend mutations:** отдельные active refs трёх hooks не являются общим синхронным guard
   для разных parent actions. Открытый cancel dialog также должен учитывать pending/block.
9. **Версия manager draft:** сохранение старого dirty draft с новой версией фонового GET может
   перезаписать чужое изменение без 409. Версия должна соответствовать снимку редактируемых полей.
10. **Неопределённый comment POST:** запрет повторной отправки должен проверяться в submit path,
    не только disabled-кнопкой, и сохраняться после неуспешной явной проверки списка.

## Фактически выполненные проверки

| Проверка | Результат на момент этого отчёта |
|---|---|
| `dotnet restore backend/SchoolCRM.slnx --locked-mode` | Passed |
| Первый `dotnet build backend/SchoolCRM.slnx --no-restore` | **Failed: 9 errors, 0 warnings** |
| Повторный независимый `dotnet build backend/SchoolCRM.slnx --no-restore` после backend fixes | **Passed: 0 errors / warnings** |
| `dotnet test backend/tests/SchoolCRM.UnitTests --no-build --no-restore` | **309 passed, 0 failed / skipped**; unit assembly собрана в первом запуске, не подтверждает последующие исправления |
| `npm ls --depth=0` из `frontend` | Passed; не новый `npm ci` |
| `npm run build` из `frontend` | Passed: TypeScript и Vite; прежний chunk warning, JS 1465.23 kB / gzip 453.63 kB |
| `npm test -- src/features/tasks` | **89 passed / 3 failed**, 4 файла, 92 tests; failures в новом WorkTaskManagement.test.tsx (invalidation assertion и два comment cases), не полный suite |
| Независимый `npm test` после исправлений и удаления debug state | **417 passed / 0 failed / skipped**, 23 файла, 88.03 sec; последующая правка сохранности draft при GET error требует повторного прогона |
| Финальный независимый `npm test` после сохранения draft при GET error | **419 passed / 0 failed / skipped**, 23 файла, 86.04 sec |
| Независимый `npm run build` после удаления debug state | Passed: JS 1465.76 kB / gzip 453.85 kB, прежний chunk warning |
| `npm audit` | 0 vulnerabilities |
| `docker compose build schoolcrm-web` | Passed; образ собран, основной контейнер не обновлялся; после последующих frontend fixes потребуется пересборка |
| `docker compose config --quiet` | Passed; без обновления сервисов |
| `git diff --check` | Passed на момент проверки |
| Отпечаток локального `opencode.jsonc` и исходный HEAD | Совпали с сохранённым baseline |
| PostgreSQL harness разработчика, прогон 1 | 309 unit passed; **260 integration passed / 4 failed / 0 skipped**, всего 264 |
| PostgreSQL harness разработчика, прогон 2 | 309 unit passed; **262 integration passed / 2 failed / 0 skipped**, всего 264 |
| PostgreSQL harness разработчика, прогон 3 | 309 unit passed; **263 integration passed / 1 failed / 0 skipped**, всего 264; ещё не успешный полный прогон |
| Финальный независимый PostgreSQL harness / HTTP suites | **309 unit + 264 integration passed**; четыре HTTP suites Passed, без обращения к основной БД |
| Миграция основной БД / доставка | Passed: 10→11 migrations, repeat no-op, old data/xmin/sequence/keys/volumes preserved; health/HTTP/assets passed |
| Commit / push 5.3 | **Passed:** `1fcdb4d`, fast-forward `cfd6fc2..1fcdb4d main -> main`; полный SHA подтверждён Git и GitHub API |

Успешные наборы 5.2 (292 unit / 231 PostgreSQL integration / 383 frontend) — исторические результаты,
а не проверка новой реализации. Первый неуспешный build нельзя выдавать за успешный.

## Сбой делегирования

Первые два больших запуска MiniMax оставили изменения, но завершились без текстового отчёта.
Следующие вызовы frontend review и smoke/docs завершились соответственно
`Timed out waiting for response data` и `Timed out waiting for response headers`.
Отдельные уменьшенные docs-only и frontend-fix вызовы также завершились `Timed out waiting for response data`.
Частично сохранённые файлы не являются доказательством завершения или успешных тестов.
Повторные frontend/backend исправления переданы отдельными ограниченными подзадачами;
их результат ещё должен пройти независимый review.

### Полученные backend fixes

Следующий отдельный backend run вернул текстовый отчёт. Независимый просмотр подтвердил
исправление compile errors, перегрузок CSRF helpers, self-assignment fixture и текущих имён;
добавлен `TaskHistoryConstraintTests`. Новое ограничение Completed/Cancelled явно требует
непустой NewStatus. Для status change родитель сохраняется перед history INSERT двумя
SaveChanges **в одной транзакции**; узкие deadlock/serialization conflicts явно отображаются
в 409, а не 200/null. Это допустимая связанная корректировка, но фактическая конкурентность
и rollback ещё требуют PostgreSQL-проверки. Прежние 10 миграций и barriers 5.2 не менялись.

Разработчик сообщил 309 unit passed и запуск без тестового подключения с 12 доступными
integration passed / 152 PostgreSQL cases skipped. Эти skipped cases **не подтверждают**
поведение БД. Основной агент независимо повторил backend build успешно; новые concurrency/
migration tests и frontend fixes переданы отдельными ограниченными подзадачами.

### Полученные frontend fixes

Разработчик исправил общий синхронный parent guard и блокировку подтверждения отмены, связал
версию с manager draft и добавил проверку неопределённого comment POST непосредственно в submit
path. Причина двух comment failures оказалась в перемонтировании формы при изменении числа
детей внешнего Ant Space: динамический список вынесен в отдельный вложенный Space. Ошибочные
JSON-string prefix assertions заменены проверками элементов query keys. Разработчик сообщил
98 targeted Tasks tests и 417 full frontend tests passed, без skipped; эти результаты пока
не заменяют финальный независимый прогон актуальных исходников.

**Повторный review нашёл ещё один блокер:** в `useAddTaskComment.submit` оставлена временная
assignment `globalThis.__debugSubmit` с текстом комментария и данными identity. Она должна быть
удалена до поставки, отсутствие аналогичной instrumentation и финальные проверки — подтверждены.
Замечание передано разработчику. Создание disposable HTTP smoke также ещё не завершено.

**Следующая проверка:** debug assignment удалена, поиск аналогичной instrumentation по
`frontend/src` не дал совпадений. Независимые build/full frontend/audit прошли. Создан
`scripts/smoke-work-task-control.mjs`, `node --check` прошёл, исправлена передача `{ mode: 0o600 }`
в `writeFile` для его state artifact. Настоящий HTTP-прогон ещё не выполнен.

Дополнительно найдено: transient error фонового detail GET полностью удаляет manager panel из
DOM и теряет dirty draft. Передана узкая правка стабильного отображения ранее загруженных данных
при network/5xx (но не 401/403/404), с disabled actions и сохранением блокировки до явного
успешного refresh. Прежний успешный suite не выдаётся за проверку этой последующей правки.

### Конкурентность и миграция — результаты разработчика

Добавлены и прочитаны `WorkTaskControlConcurrencyTests.cs` и `WorkTaskActivityMigrationTests.cs`.
Восемь новых cases проверяют обе очередности cancel/complete, reassignment/comment и management/
execution, кандидат disabled/без Admin membership, rollback status/management при отказе записи
истории и upgrade/repeat/no-backfill. Операции действительно пересекаются: барьеры удерживают
транзакцию/row lock, ожидающий запрос проверяется через `pg_stat_activity`; bounded polling
проверяет состояние блокировки, а не подменяет гонку случайной задержкой. HTTP-маппинг исходов
проверяется отдельно после конкурентных сервисных операций.

В третьем реальном PostgreSQL-прогоне все новые cases прошли. Сохранены неуспешные первые прогоны:
исправлялись типы PostgreSQL metadata (`"char"` → text/rtrim), ожидаемая таблица candidate lock
и EF1002 warning. Оставшийся failure — SQL assertion в activity pagination test: при Manager-only
EF сворачивает Admin-ветку, поэтому WHERE содержит CreatedById, но не AssignedToId. Это не дефект
проверки доступа в сервисе. Передана корректировка tests для отдельных manager/admin/combined
сценариев, константы запросов и pagination без зависимости от регистра SQL keywords.

Дополнительно snapshot миграционного теста усиливается: все старые строки/поля/**xmin всех
старых таблиц** и прежние строки истории миграций, а не xmin только части бизнес-таблиц.
Независимый полный PostgreSQL-прогон актуальных исправлений ещё требуется. Основная БД и её
миграции не затронуты ни одним из этих тестов.

Последняя frontend-правка transient GET error получена и прочитана; разработчик получил
100 targeted Tasks tests passed и build. Первый запуск после неё имел failures новых селекторов
и один прежний DatePicker case; повторные targeted runs прошли, причина старого failure не
установлена. Этот первый запуск не считается успешным. Полный независимый suite актуальной
версии завершился успешно: **419/419**, без пропусков и падений. Прежний неуспешный targeted run
сохранён как отдельный результат, отсутствие воспроизведения не выдаётся за доказанную причину.

## Финальная независимая проверка

- `node scripts/test-backend.mjs` — **309 unit + 264 integration passed, 0 failed / skipped**,
  Release/Docker, настоящая изолированная PostgreSQL; integration duration 3 m 43 s.
- Актуальный `npm test` — **419/419**, 23 файла, без пропусков и падений, 86.04 sec.
- `npm run build` — TypeScript/Vite passed, JS 1466.01 kB / gzip 453.90 kB;
  известный chunk warning не скрывается. `npm audit` — 0 vulnerabilities.
- `docker compose build schoolcrm-api` и `docker compose build schoolcrm-web` — Passed;
  backend Release build — 0 warnings / errors. Основные контейнеры ещё не заменялись.
- Четыре настоящих HTTP suites в disposable localhost:18083 — Passed: `smoke-work-tasks.mjs`,
  `smoke-work-task-execution.mjs`, `smoke-work-task-control.mjs`, `smoke.mjs`. Auth-heavy suites
  разделены минутными окнами штатного лимита; автоматических повторов бизнес-мутаций нет.
  Проверено отсутствие известных fixture passwords в API logs. Evidence вне Git:
  `/private/var/folders/4n/n74833vx1fj_d3j09vjh14nh0000gn/T/opencode/schoolcrm-stage53-http-iggcb3nd`.
  Независимо подтверждено удаление контейнеров и сетей именно этого временного проекта.
- Повторный просмотр SQL assertions подтвердил отдельные manager/admin/combined scopes,
  непересечение страниц и константу 3 запросов. Snapshot теперь проверяет поля/xmin всех
  15 старых таблиц, прежних migration rows и состояние TicketNumbers агрегированно.
- `git diff --check`, неизменность прежних 10 миграций/постоянных инструкций и отпечаток
  локального `opencode.jsonc` — Passed. Сохранён manifest 288 runtime/build/test source files
  вне Git для сверки доставляемой версии. Frontend debug instrumentation отсутствует.
- Ресурсная авторизация, строгие DTO/CSRF, транзакции/history/no-op/stale, parent→candidate lock
  order, гонки обеих очередностей, rollback и аддитивная миграция проверены; runtime-код
  независимо просмотрен. **Неустранённых блокирующих findings нет.**

## Доставка и публикация 5.3 — выполнены

Доставка завершена. Backup 0700/0600 и его читаемость проверены, применена одна аддитивная
миграция, повтор — no-op; 15 старых таблиц, прежние migration rows, xmin/sequence, database
container/mounts и key ring сохранены. API/web healthy на текущих images, основной HTTP smoke,
новые API contracts и точное совпадение HTML/JS/CSS с dist прошли. Полные данные — PROJECT_STATE §35;
evidence вне Git: `~/.local/share/schoolcrm/backups/20261114-114450-before-stage53-c1wzxi1r/delivery.json`.

Focused commit **`1fcdb4dbda4d553758fa1e25b0e838c60e50f13e`** и обычный push в проверенный
`https://github.com/kartavy4/school-crm.git`, ветка `main`, выполнены. `git ls-remote` и
`gh api repos/kartavy4/school-crm/commits/main` подтвердили тот же SHA. В коммите 48 согласованных
файлов, локальный `opencode.jsonc` исключён и сохранён побайтно. Последующий documentation-only
commit записывает фактическое завершение, без изменения проверенного runtime-кода.

Ручная проверка владельцем необязательна и не является gate. Она не выполнялась. Browser tools
появились позднее в сессии, но в этом этапе ещё не использовались. Production/LAN/TLS, реальные
данные, репрезентативная нагрузка и полное восстановление backup не проверены.

Опционально после доставки: Manager меняет три поля и подтверждает отмену; назначенный Admin
видит комментарии/историю, но не manager controls; после переназначения прежний исполнитель теряет
доступ. Две вкладки с общей версией должны дать понятный 409 и требовать явного обновления.
Stage 6 начинается только по отдельному заданию владельца.
