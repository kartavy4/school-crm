# SchoolCRM — Next Steps

**Версия:** 1.5
**Текущий этап:** Stage 3.1 — Classrooms Management: Implemented / Pending Independent Code Review
**Stage 1 / 2.1 / 2.2 / 2.3.1 / 2.3.2:** Completed / Accepted
**Дата:** 22.10.2026

## Выполненная область

Реестр `/classrooms`: чтение для авторизованных сотрудников, создание/редактирование только Admin,
карточка, поиск по номеру/названию, серверная пагинация. Classroom, один AppDbContext,
аддитивная миграция `20261022080154_Classrooms`, уникальный индекс PostgreSQL на вычисляемый
`upper(btrim(Number))`. Номер — строка, ведущие нули сохраняются. Пределы 32/200/2000;
этаж — nullable int, включая 0 и отрицательные. Нет удаления, архивации, Equipment или Tickets.
Сохранены cookie auth, свежий CSRF, обязательная смена пароля, очистка приватных query.

Stage 2.3.2 принят после независимого review и ручной проверки — подтверждено владельцем
в задании 3.1. Перед началом: `main`, HEAD `ff9cf9c`, чистый status, HEAD совпадал с локальной
ссылкой `origin/main`. После подготовки review-архива владелец отдельно разрешил commit
`feat: add classroom management` и публикацию в `kartavy4/school-crm`, ветка `main`.

## Следующее действие владельца

1. Независимый Code Review Stage 3.1: инварианты/валидация, generated normalized number и индекс,
   фильтр unique violation, миграция без изменений Identity, матрица прав, CSRF/HTTPS/no-store,
   формы, cancellation/invalidation и auth regression.
2. Повторить checklist «Кабинеты — Stage 3.1» из README в disposable fixture с вымышленными
   данными. Проверить русский UX и длинные поля в используемом браузере.
3. Принять результат либо вернуть замечания. Владелец отдельно разрешил коммит
   `feat: add classroom management` и публикацию текущей итерации в GitHub до завершения review.
   Проверка создания пользователя подтверждена владельцем; review/приёмка всего этапа ещё ожидаются.
4. Основной Development Compose обновлён по последующему обращению владельца; новая миграция
   применена явно и повторно проверена. Все Identity-данные сохранены, backup находится вне Git
   (PROJECT_STATE §11). Открыть `http://localhost:8080/classrooms`, обновить страницу.
   Тестовый `18080` после cleanup закрыт.
5. Следующий этап по ROADMAP — **Stage 3.2 Equipment**. Он не начат; требуется отдельное разрешение.

## Проверки и Not Verified

- 46 unit + 66 PostgreSQL integration passed, 0 failed/skipped (Docker harness).
- Хостовый test: 46 unit + 12 integration passed, 38 DB cases skipped без подключения;
  этот прогон не заменяет реальную DB-проверку.
- 114 frontend tests passed, 0 failed/skipped; npm ci/typecheck/build/audit passed, 0 vulnerabilities.
- Compose config/build, disposable health, HTTP smoke/OpenAPI/Caddy passed.
- Браузер: Admin+Teacher create 101/101А/duplicate/edit/search/detail/logout; Teacher/Manager/
  Teacher+Manager только чтение, восстановление сессии после reload; 320×760 и 1280×800 без
  горизонтального переполнения страницы/формы. Прямой POST/PUT 403 проверен HTTP.
- Migration upgrade/repeat/snapshot и неизменность всех полей прежних пользователей/ролей
  проверены на изолированной PostgreSQL. Затем основная Development-БД получила только
  Classrooms-миграцию с backup и подтверждением неизменности всех семи Identity-таблиц (§11).
- **Not Verified:** независимый review и приёмка 3.1; вход рабочей учётной записью владельца; Production HTTPS/сертификаты/KnownProxies/
  firewall/backup/restore и эксплуатация в школьной сети.
- Одновременное редактирование без версии записи: последнее успешное сохранение побеждает.
  Конкурентное занятие номера гарантированно возвращает 409. Optimistic concurrency не добавлялась.
- Неопределённый ответ mutation требует обновить список перед повтором; abort не гарантирует
  отмену уже принятого сервером действия. Automatic mutation retry отсутствует.
- Прежний Vite chunk warning: JS ~1242 kB / 394 kB gzip; прежнее npm/macOS fsevents warning.
  ARCHITECTURE сохраняет историческую статусную строку 2.1; архитектура не изменялась.
