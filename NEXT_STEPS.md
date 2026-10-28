# SchoolCRM — Next Steps

**Дата:** 28.10.2026
**Текущий этап:** Stage 4.4 — Secure Ticket Attachments: Implemented / Pending Independent Code Review
**Последний принятый этап:** Stage 4.3 — Completed / Accepted по подтверждению владельца в задании4.4.
Локальный main/HEAD/origin/main и GitHub main на старте совпали: `abfa6669b004eed44d375684f5e2432e8a40c2e3`.

## Следующее действие владельца

1. Передать Stage4.4 на независимый Code Review. Полный отчёт, результаты и список файлов — PROJECT_STATE §24.
2. Пройти ручную приёмку README «Безопасные вложения — Stage 4.4» на disposable окружении:
   Teacher создаёт заявку с JPG+PNG, проверяет список и скачивание; Admin читает, скачивает,
   добавляет фотографию и меняет статус/комментирует; Teacher видит ответ и историю.
3. Проверить foreign Teacher404, Teacher+Manager только свои, Manager-only403, anonymous401,
   logout/identity/required-change, ошибки файла/лимит5/10МиБ/unknown upload + failed/success refresh.
4. Принять результат либо вернуть замечания. Stage4 целиком пока не Completed / Accepted.
5. По отдельному поручению28.10.2026 основная Development БД и localhost:8080 обновлены до4.4:
   защищённый backup, migrate/repeat, сохранность13 прежних таблиц/sequence/xmin/keys/mounts,
   health/HTTP/OpenAPI/current assets проверены — PROJECT_STATE §25. Открыть /tickets, обновить ⌘⇧R.
   Commit `feat: add secure ticket attachments` и fast-forward публикация main в kartavy4/school-crm
   разрешены тем же поручением. Это не заменяет независимый review/приёмку4.4.
6. Следующий план по ROADMAP после приёмки Stage4 — **Stage5.1 — Базовые поручения**.
   Он не начат и автоматически не разрешён. После завершения4.4 работа остановлена.

## Реализовано

TicketAttachment: Guid/parent/uploader/name/type/actual size/bytea/UTC, одна существующая PostgreSQL.
Аддитивная20261027052222_TicketAttachments: одна таблица, два RESTRICT FK/два secondary indexes,
required/length/name/type/positive-max-size/octet_length/nonempty UUID/finite date checks.
GET/POST /api/tickets/{id}/attachments и GET /api/tickets/{id}/attachments/{attachmentId}/download.
TicketReader + серверный ownership родителя. Список только DTO metadata; bytea отдельно при download.
MultipartReader без temp files, один file part, fresh header CSRF, Kestrel/Caddy10551296-byte request
limit и bounded actual read10MiB+1. JPEG/PNG extension+MIME+magic+container structure; filename до180,
без controls/path components/двойных расширений. Download attachment/octet-stream/nosniff/no-store.
Count+insert под Ticket FOR NO KEY UPDATE одной транзакцией: не более5 при concurrent POST,
не меняются Ticket xmin/UpdatedAt/Status и история4.3. Метаданные и байты атомарны.

React: отдельные metadata query с ticketId+identity/roles scope/AbortSignal, временные File/Blob,
без binary cache/storage, existing auth cleanup и late response guards. Нет automatic POST retry;
double submit guard. Unknown upload/5xx/409 блокируют повтор до успешного explicit attachments
refresh; failed refresh оставляет предупреждение. Создание JSON Ticket201 → sequential uploads,
ошибка останавливает очередь, показываются сохранённый номер/результаты файлов/переход в карточку.

## Проверки и ограничения

Финальные проверки: **210 unit /198 PostgreSQL integration /319 frontend passed,0 failed/skipped**.
Locked restore/build/model validation/npm ci/typecheck/production build/audit0/Compose config/build,
Caddy validate/health и HTTP/browser проверены — детали и первые failures в PROJECT_STATE §24.
Основные Users/Classrooms/Equipment/Maintenance/Tickets/comments/history regression suites сохранены.

Нет удаления/замены/public links/inline preview/OCR/thumbnails/новых сервисов/новых business modules.
Структура контейнера не заменяет pixel decode, re-encoding или malware scanning. Даже валидные
изображения остаются недоверенными. Текущие имена участников не исторические snapshots.
Exactly-once нет: потерянный ответ требует сначала refresh, затем осознанный ручной повтор.
Backup PostgreSQL включает bytea и растёт до50МиБ на заявку плюс служебные данные; планировать
ёмкость/retention и отдельно проверить полное восстановление перед реальными данными.
Production HTTPS/сертификаты/firewall/сеть/нагрузка/full restore основной backup/login владельца
и независимый review/ручная приёмка4.4 — Not Verified. Прежние Vite chunk/fsevents warnings сохранены.
Предлагаемый commit после разрешения: `feat: add secure ticket attachments`.
