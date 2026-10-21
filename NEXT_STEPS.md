# SchoolCRM — Next Steps

**Версия:** 1.4
**Текущий этап:** Stage 2.3.2 — React User Management: Implemented / Pending Independent Code Review
**Foundation / Stage 2.1 / Stage 2.2 / Stage 2.3.1:** Completed / Accepted
**Дата:** 21.10.2026

## Выполненная область

Admin-only `/users` в прежнем Layout: серверные список/поиск/фильтры/пагинация, карточка,
создание, редактирование профиля и ролей Teacher/Manager, disable/enable/reset с подтверждением.
Все Admin-аккаунты защищены. Временный пароль скрыт, показывается однократно, удаляется
при закрытии/уходе/logout, не возвращается из mutationFn и не попадает в query/mutation cache.
Сохранены единый `/me`, cookie auth, свежий CSRF, приоритет обязательной смены пароля.
Backend, миграции, зависимости и рабочая БД не изменены.

Stage 2.3.1 принят после Code Review, commit/push выполнены по подтверждению владельца
в задании Stage 2.3.2. Исходный HEAD текущей итерации — `f707ee0`.

## Следующее действие владельца

Основное приложение с обновлённым Users UI доступно на `http://127.0.0.1:8080/users`.
Тестовый порт `18080` после удаления disposable fixture недоступен и основной адрес не заменяет.

1. Независимый Code Review Stage 2.3.2: guard/Sidebar, contracts, mutation lifecycle,
   секрет вне обоих кешей, отмена/поздние ответы, 401/403, инвалидация и формы.
2. Повторить сценарий «Управление сотрудниками» из README в disposable fixture с вымышленными
   сотрудниками. Проверить UX на обычном и небольшом экране, clipboard в используемом браузере.
3. Принять результат либо вернуть замечания. Владелец отдельно разрешил фиксацию и публикацию
   Stage 2.3.2 в GitHub до завершения независимого review.
4. Следующий этап ROADMAP — Stage 3.1 «Кабинеты»; отдельно согласовать после приёмки 2.3.2.
   Он не разрешён и не начат автоматически.

## Проверки и ограничения

- 82 frontend tests passed; TypeScript/build/npm audit passed (0 vulnerabilities).
- Backend restore/build passed; Docker harness: 23 unit + 54 PostgreSQL integration passed,
  0 failed / 0 skipped. Хостовый прогон имел 31 skipped DB case и не заменяет harness.
- Compose config/build, health/HTTP smoke и browser lifecycle через Caddy passed в отдельной БД.
  Проверены 1280×800 и 320×760, обязательная смена и 403 для Teacher+Manager после reload.
- Создание пользователя вручную подтверждено владельцем. Независимый review, окончательная
  приёмка 2.3.2 и Production — Not Verified.
- Неопределённый ответ mutation требует обновить данные; abort не отменяет уже принятое сервером
  действие. Потерянный временный пароль нельзя прочитать заново: требуется новый reset.
- Enable/reset не снимают Identity Lockout. CreatedAt старых аккаунтов — время миграции.
- Production HTTPS/сертификаты/KnownProxies/firewall/backup остаются отдельной областью.
- Vite chunk ~1211 kB / 386 kB gzip и macOS fsevents warning не блокируют сборку;
  разделение загрузки UI можно обсудить отдельно. ARCHITECTURE хранит историческую строку 2.1.

Сообщение коммита: `feat: add admin employee management UI`.
По прямому указанию владельца разрешена публикация текущей итерации в `kartavy4/school-crm`,
ветка `main`. Следующий этап автоматически не разрешён.
