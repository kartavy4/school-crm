# SchoolCRM — Next Steps

**Версия:** 2.0
**Дата:** 24.10.2026
**Текущий этап:** Stage 4.1 — IT Tickets: Implemented / Pending Independent Code Review
**Stage 1 / 2.1 / 2.2 / 2.3.1 / 2.3.2 / 3.1 / 3.2 / 3.3 / 3.4:** Completed / Accepted

## Реализовано

Teacher-only POST /api/tickets и React /tickets: Title/Description/Category, optional Classroom/Equipment,
серверные Guid/Identity author/UTC/New/Normal, номер IT-000001 через PostgreSQL sequence + unique index.
Один AppDbContext, аддитивная Tickets migration, четыре RESTRICT FK; Equipment DELETE → 409 сохраняет ссылки.
Fresh CSRF/cookies/no-store/Production HTTPS/MustChangePassword сохранены. Search/page 20/abort selectors,
подтверждение из 201 response, отсутствие retry, защита submit/identity/logout/late response.
Нет списка/карточки/обработки/истории/комментариев/вложений. Отчёт и файлы — PROJECT_STATE §15.

Stage 3.4 принят по заданию 4.1: независимый review и ручная приёмка подтверждены владельцем.
Git main/HEAD 9a389da, начальное дерево чистое; GitHub remote identical/ahead 0/behind 0 проверен connector.

## Следующее действие владельца

1. Независимый Code Review 4.1: DTO allowlist/Identity author, nextval+unique/рост номера/rollback,
   миграция/RESTRICT, field validation/FK races/DELETE → 409, Teacher policy/CSRF/no-store/HTTPS.
2. Выполнить checklist README «Создание заявок — Stage 4.1» в disposable fixture: Teacher с/без ссылок,
   поисковые selectors/clear/pages, server confirmation, errors/network/double submit, Manager/Admin 403,
   Teacher+Manager/Admin+Teacher 201, logout/required change,320×760/1280×800, регрессии.
3. Основной Development Compose остался остановлен, migration к рабочей БД не применена.
   После review обновить его по безопасному README workflow: pending migrations, защищённый проверенный
   backup, явный migrate/repeat, сравнение сохранности прежних данных, health/HTTP smoke.
4. Принять результат либо вернуть замечания. Владелец выполняет commit/push после review:
   `feat: implement ticket creation`. Codex не выполнял фиксацию/публикацию.
5. Следующий план — **Stage 4.2 «Просмотр и обработка»**. Не начинать автоматически.

## Проверки / ограничения

- 142 unit + 126 настоящих PostgreSQL integration + 232 frontend passed, 0 failed/skipped в финальных
  полных прогонах. Locked restore/build/typecheck/npm ci/build/audit(0 vulnerabilities)/Compose build/config passed.
- Upgrade со схемы 3.4/repeat/HasPendingModelChanges=false/старые данные, unique/DB checks/FK,
  8 одновременных POST/рост через 999999 и детерминированные create/delete races passed.
- Disposable DB/API/Caddy healthy; общий/Tickets/Equipment+Maintenance/Classrooms HTTP smoke passed.
  Реальный browser: Teacher/Admin+Teacher create, Manager/Admin-only без формы, network/no retry,
  reload/logout/оба размера passed. Временные ресурсы/реквизиты удалены, viewport сброшен.
- Not Verified: независимый review/приёмка 4.1, основная Development migration/рабочий login,
  Production TLS/сертификаты/firewall/сеть, representative load и full restore основного backup.
- Sequence допускает пропуски; unknown POST outcome требует проверки у IT-администратора.
  Exactly-once нет, abort не отменяет уже принятое изменение. После reload подтверждение исчезает;
  чтение заявок будет в 4.2. Прежние Vite chunk/fsevents warnings остаются.
