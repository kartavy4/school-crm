# SchoolCRM — Next Steps

**Версия:** 1.6
**Текущий этап:** Stage 3.2 — Equipment Management: Implemented / Pending Independent Code Review
**Stage 1 / 2.1 / 2.2 / 2.3.1 / 2.3.2 / 3.1:** Completed / Accepted
**Дата:** 22.10.2026

## Выполненная область

Реестр `/equipment`: 8 типов, 4 статуса, все согласованные поля, optional IP/MAC/Classroom,
серверная пагинация и стабильный CreatedAt→Id. Equipment/Create/Update и серверная валидация,
один AppDbContext, аддитивная `20261022095243_Equipment`, строковые enums/checks и FK RESTRICT
к существующим Classrooms. GET list/detail, POST/PUT/DELETE; чтение сотрудникам, изменения Admin.
React: список, create/edit, карточка с переходом к прежнему Classroom Drawer, поиск/страницы
кабинетов при выборе, подтверждение удаления и рекомендация Retired. Cookie/CSRF/auth cache сохранены.
Stage 3.1 принят согласно заданию владельца; исходный чистый main/HEAD и локальный origin/main — bc088af.

## Следующее действие владельца

1. Независимый Code Review Stage 3.2: инварианты/валидация и строковые контракты; nullable FK и
   гонка Classroom; migration/snapshot; отсутствие каскадов; DELETE semantics/409; RBAC/CSRF/
   HTTPS/no-store; формы/lookup/invalidation/cancellation/identity и auth regression.
2. Открыть [основной реестр](http://localhost:8080/equipment), обновить страницу. Основной Compose
   уже обновлён; миграция применена явно с backup и проверкой сохранности Identity/Classrooms
   (PROJECT_STATE §12). Учётные записи/кабинеты владельца сохранены.
3. Для пробных записей использовать disposable fixture из README. Пройти checklist оборудования:
   принтер с моделью/IP/кабинетом; detail; edit; Repair/Retired; отмена/удаление ошибочной записи;
   устройство без IP/MAC/Classroom; Teacher/Manager только читают; logout/reload; 320×760 и 1280×800.
4. Повторить основные сценарии Users/Classrooms/required password change. Не изменять рабочие
   пароли и роли ради проверки. Принять результат либо вернуть конкретные замечания.
5. 23.10.2026 владелец прямо разрешил commit `feat: add equipment management` и публикацию
   текущего Stage 3.2 в `kartavy4/school-crm`, ветка `main`. Это разрешение заменяет прежнее
   ожидание отдельного решения о публикации; подтверждение независимого review остаётся отдельным.
6. Следующий запланированный этап — **Stage 3.3 — Equipment Search**. Не начинать автоматически.
   Stage 3.4 (история обслуживания) также не начат; Stage 3 целиком не завершён.

## Проверки и ограничения

- 88 unit + 82 настоящих PostgreSQL integration passed, 0 failed/skipped; 163 frontend passed.
- Locked restore/build, npm ci/typecheck/build/audit (0 vulnerabilities), Compose config/build,
  disposable и основной health/HTTP/OpenAPI/assets прошли. Все команды и сценарии — PROJECT_STATE §12.
- Upgrade со схемы 3.1, repeat/snapshot/checks/FK/RESTRICT и сохранение Identity/Classrooms проверены
  отдельно в тестах и при безопасной основной миграции. Backup (0700/0600) вне Git; проверен список
  архива, full restore этого backup не выполнялся.
- Настоящий браузер: Admin+Teacher CRUD/статусы/кабинет, Switch без адресов, Teacher/Manager/
  Teacher+Manager read-only, reload/logout, оба размера экрана. Длинное имя на узком Header исправлено.
- Независимый review, ручная приёмка владельца, вход рабочей identity, Production и школьная сеть
  остаются Not Verified. Production HTTP rejection проверен интеграционно.
- Last-write-wins без версии записи. При потере ответа проверить результат перед повтором;
  abort не гарантирует отмену действия на сервере, automatic retry mutations отсутствует.
- Прежние Vite chunk (~1264 kB / 399 kB gzip) и npm/macOS fsevents warnings не блокируют сборку.
- Нет Equipment Search/filter/sort UI, обслуживания, Tickets/Tasks, сетевого сканирования.
