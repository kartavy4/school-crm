# SchoolCRM — Next Steps

**Дата:** 30.10.2026
**Текущий этап:** Stage5.1 — Basic Manager Tasks: Implemented / Pending Independent Code Review.
**Предыдущий review:** Stage4.4 — независимый статический review без блокирующих замечаний,
подтверждён владельцем в задании5.1. Переход к5.1 разрешён. Приёмка всего Stage4 отдельно не заявлена.

## Следующее действие владельца

1. Передать текущие source/docs/tests на независимый review. Полный отчёт и список файлов:
   [docs/STAGE_5_1_REPORT.md](docs/STAGE_5_1_REPORT.md); детали — PROJECT_STATE §26.
2. Пройти checklist ручной приёмки в README «Базовые поручения — Stage5.1» на disposable окружении:
   Manager создаёт поручение активному Admin с High/сроком/оборудованием; назначенный Admin видит
   карточку. Чужие Manager/Admin404; Teacher403; multi-role scopes, logout и отсутствие старых данных.
3. Принять результат либо вернуть замечания. Основной Development обновлён до5.1 30.10.2026 по
   отдельному поручению (PROJECT_STATE §27). Commit/push в kartavy4/school-crm разрешены владельцем текущим поручением30.10.2026 (PROJECT_STATE §28). Commit: `feat: implement basic manager tasks`.
4. Следующий план — Stage5.2 (выполнение); **не начат и автоматически не разрешён**.

Проверки:239 unit/219 PostgreSQL integration/353 frontend passed,0 failed/skipped.
Builds/EF model/audit0/Compose config/build/HTTP/browser passed; детали и первые failures — в отчёте.

## Текущее окружение и ограничения

main/HEAD/local origin/main и удалённый GitHub main на старте совпали:1ae643c7f7ef1697476862bd26de806fa944ffca.
Основной localhost:8080/БД обновлены до5.1 30.10.2026:10 migrations, включая20261028160510_WorkTasks.
Backup/migrate/repeat/сохранность14 прежних таблиц/sequence/xmin/keys/mounts/HTTP/assets Passed — §27.
Рабочий login владельца не выполнялся; функциональные mutations проверены на disposable PostgreSQL.
Рабочие пользователи/роли/пароли/Tickets/Attachments/volumes/keys не менялись. Публикация main разрешена30.10.2026; прежние записи об отсутствии commit/push относятся к исходным этапам.

Нет изменения статуса/срока/приоритета/исполнителя, удаления, комментариев, истории, уведомлений,
Dashboard или автоматической сортировки по срочности. Новые поручения всегда New.
Exactly-once нет: потерянный POST требует сначала проверить список перед ручным повтором.
DateOnly без timezone-конверсии/запрета прошлых дат. Текущие имена участников не исторические snapshots.
Производственные HTTPS/certificates/firewall/network/full restore остаются отдельными условиями пилота.
