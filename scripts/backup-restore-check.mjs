// Stage 7: резервное копирование и проверенное восстановление на одноразовой PostgreSQL.
// Скрипт работает только с вымышленной фикстурой в отдельной внутренней сети Docker.
// Основная БД, ключи и пользователи рабочего окружения не используются и не изменяются.
// Наружу выходят только коды возврата, количества и цифровые отпечатки: строки, пароли и
// хеши паролей не выводятся.
import { execFileSync } from 'node:child_process';
import { mkdtemp, mkdir, rm, writeFile } from 'node:fs/promises';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { randomBytes } from 'node:crypto';
import { syntheticPng } from './ticket-images.mjs';
import { createResourceRegistry, protectedDirectory, randomName, runDocker, startDisposablePostgres } from './lib/disposable-environment.mjs';

const apiImage = 'schoolcrm-stage7-api:check';
const registry = createResourceRegistry();
registry.installSignalHandlers();
const network = registry.ownNetwork(randomName('schoolcrm-stage7-backup'));
const databaseContainer = registry.ownContainer(randomName('schoolcrm-stage7-backup-db'));
const migrateContainer = registry.ownContainer(randomName('schoolcrm-stage7-backup-migrate'));
const initContainer = registry.ownContainer(randomName('schoolcrm-stage7-backup-init'));
const keysVolume = registry.ownVolume(randomName('schoolcrm-stage7-backup-keys'));
const restoreDatabase = 'schoolcrm_check_restore';
const repeatDatabase = 'schoolcrm_check_repeat';
const failures = [];
const check = (name, ok, detail = '') => {
  console.log(`${ok ? 'PASS' : 'FAIL'} ${name}${detail ? ` — ${detail}` : ''}`);
  if (!ok) failures.push(name);
};

let postgres;
let workingDirectory;
try {
  console.log('Сборка production-образа API (используется кэш слоёв).');
  await runDocker(['build', '--target', 'runtime', '-t', apiImage, '-f', 'backend/Dockerfile', '.'], { inheritStdout: true });

  process.umask(0o077);
  workingDirectory = await mkdtemp(join(tmpdir(), 'schoolcrm-stage7-backup-'));
  const certificateDirectory = join(workingDirectory, 'certificate');
  await mkdir(certificateDirectory, { recursive: true, mode: 0o700 });
  execFileSync('openssl', ['req', '-x509', '-newkey', 'rsa:2048', '-keyout', join(certificateDirectory, 'key.pem'),
    '-out', join(certificateDirectory, 'cert.pem'), '-days', '1', '-nodes', '-subj', '/CN=schoolcrm-stage7-check.invalid'], { stdio: 'ignore' });
  const passwordFile = join(certificateDirectory, 'password.txt');
  await writeFile(passwordFile, randomBytes(16).toString('hex'), { mode: 0o600 });
  execFileSync('openssl', ['pkcs12', '-export', '-out', join(certificateDirectory, 'protection.pfx'),
    '-inkey', join(certificateDirectory, 'key.pem'), '-in', join(certificateDirectory, 'cert.pem'),
    '-passout', `file:${passwordFile}`], { stdio: 'ignore' });

  postgres = await startDisposablePostgres({ network, name: databaseContainer, registry });
  await runDocker(['volume', 'create', keysVolume], {});

  const apiEnvironment = [
    '--env', 'ASPNETCORE_ENVIRONMENT=Production',
    '--env', 'SchoolTimeZone=Asia/Yekaterinburg',
    '--env', `ConnectionStrings__SchoolCrm=${postgres.connectionString}`,
    '--env', 'DataProtection__KeysPath=/var/lib/schoolcrm/keys',
    '--env', 'DataProtection__CertificatePath=/run/secrets/protection.pfx',
    '--env', 'DataProtection__CertificatePasswordFile=/run/secrets/pfx-password.txt',
    '--mount', `source=${keysVolume},target=/var/lib/schoolcrm/keys`,
    '--mount', `type=bind,source=${join(certificateDirectory, 'protection.pfx')},target=/run/secrets/protection.pfx,readonly`,
    '--mount', `type=bind,source=${passwordFile},target=/run/secrets/pfx-password.txt,readonly`
  ];

  console.log('Применение миграций одноразовым production-образом.');
  const migrate = await runDocker(['run', '--rm', '--name', migrateContainer, '--network', network, ...apiEnvironment,
    apiImage, '--migrate-database'], { allowFailure: true });
  check('миграции применены одноразовым production-образом', migrate.code === 0, `код ${migrate.code}`);

  console.log('Вымышленная фикстура: сотрудник, роли, кабинет, оборудование, обслуживание, заявка, комментарий, вложение, история, поручение.');
  const adminPasswordFile = join(workingDirectory, 'admin-password.txt');
  await writeFile(adminPasswordFile, `Stage7-${randomBytes(12).toString('hex')}!aA1`, { mode: 0o600 });
  const initialize = await runDocker(['run', '--rm', '--name', initContainer, '--network', network, ...apiEnvironment,
    '--user', '0', '--mount', `type=bind,source=${adminPasswordFile},target=/run/secrets/admin-password,readonly`,
    '--env', 'BootstrapAdmin__UserName=fictional-stage7-admin', '--env', 'BootstrapAdmin__DisplayName=Вымышленный администратор',
    '--env', 'BootstrapAdmin__PasswordFile=/run/secrets/admin-password', apiImage, '--initialize-auth'],
    { allowFailure: true });
  check('первоначальный вымышленный администратор создан', initialize.code === 0, `код ${initialize.code}`);

  const attachmentHex = syntheticPng().toString('hex');
  const seeded = await postgres.sql(`
    INSERT INTO "AspNetUserRoles" ("UserId", "RoleId")
      SELECT u."Id", r."Id" FROM "AspNetUsers" u CROSS JOIN "AspNetRoles" r
      WHERE u."UserName" = 'fictional-stage7-admin' AND r."Name" IN ('Teacher', 'Manager');
    INSERT INTO "AspNetUserClaims" ("UserId","ClaimType","ClaimValue")
      VALUES ((SELECT "Id" FROM "AspNetUsers" WHERE "UserName"='fictional-stage7-admin'),'fictional-role','teacher');
    INSERT INTO "AspNetRoleClaims" ("RoleId","ClaimType","ClaimValue")
      SELECT r."Id", 'fictional-role', 'administrator' FROM "AspNetRoles" r WHERE r."Name" = 'Admin';
    INSERT INTO "Classrooms" ("Id","Number","Name","Floor","Description","CreatedAt")
      VALUES ('11111111-1111-1111-1111-111111111111','STAGE7-001','Вымышленный кабинет',7,'Фикстура проверки копии', now());
    INSERT INTO "Equipment" ("Id","Name","Manufacturer","Model","Type","SerialNumber","InventoryNumber","IpAddress","MacAddress","ClassroomId","LocationDescription","Status","Notes","CreatedAt")
      VALUES ('88888888-8888-8888-8888-888888888888','Вымышленный принтер','Вымышленный поставщик','Модель 1','Printer','SER-STAGE7','INV-STAGE7','192.0.2.10','00:11:22:33:44:55',
        '11111111-1111-1111-1111-111111111111','Кабинет 7','Active','Заметка фикстуры', now());
    INSERT INTO "EquipmentMaintenanceRecords" ("Id","EquipmentId","PerformedOn","Description","CreatedByUserId","CreatedAt")
      VALUES ('99999999-9999-9999-9999-999999999999','88888888-8888-8888-8888-888888888888','2026-11-01','Вымышленное обслуживание',
        (SELECT "Id" FROM "AspNetUsers" WHERE "UserName"='fictional-stage7-admin'), now());
    INSERT INTO "Tickets" ("Id","Number","Title","Description","Category","Status","Priority","CreatedById","AssignedToId","EquipmentId","ClassroomId","CreatedAt")
      VALUES ('22222222-2222-2222-2222-222222222222','IT-7000001','Вымышленная заявка','Фикстура проверки копии','Other','New','Normal',
        (SELECT "Id" FROM "AspNetUsers" WHERE "UserName"='fictional-stage7-admin'),
        (SELECT "Id" FROM "AspNetUsers" WHERE "UserName"='fictional-stage7-admin'),
        '88888888-8888-8888-8888-888888888888','11111111-1111-1111-1111-111111111111', now());
    INSERT INTO "TicketComments" ("Id","TicketId","AuthorId","Text","CreatedAt")
      VALUES ('33333333-3333-3333-3333-333333333333','22222222-2222-2222-2222-222222222222',
        (SELECT "Id" FROM "AspNetUsers" WHERE "UserName"='fictional-stage7-admin'),'Вымышленный комментарий', now());
    INSERT INTO "TicketHistoryEntries" ("Id","TicketId","EventType","ActorId","OldStatus","NewStatus","CreatedAt")
      VALUES ('aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa','22222222-2222-2222-2222-222222222222','StatusChanged',
        (SELECT "Id" FROM "AspNetUsers" WHERE "UserName"='fictional-stage7-admin'),'New','InProgress', now());
    INSERT INTO "TicketAttachments" ("Id","TicketId","UploadedById","OriginalFileName","ContentType","SizeBytes","Content","CreatedAt")
      VALUES ('44444444-4444-4444-4444-444444444444','22222222-2222-2222-2222-222222222222',
        (SELECT "Id" FROM "AspNetUsers" WHERE "UserName"='fictional-stage7-admin'),'Вымышленное фото.png','image/png',
        ${attachmentHex.length / 2},decode('${attachmentHex}','hex'), now());
    INSERT INTO "WorkTasks" ("Id","Title","Description","Priority","Status","DueDate","CreatedById","AssignedToId","EquipmentId","CreatedAt")
      VALUES ('55555555-5555-5555-5555-555555555555','Вымышленное поручение','Фикстура проверки копии','Normal','New','2026-12-01',
        (SELECT "Id" FROM "AspNetUsers" WHERE "UserName"='fictional-stage7-admin'),
        (SELECT "Id" FROM "AspNetUsers" WHERE "UserName"='fictional-stage7-admin'),
        '88888888-8888-8888-8888-888888888888', now());
    INSERT INTO "TaskComments" ("Id","TaskId","AuthorId","Text","CreatedAt")
      VALUES ('bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb','55555555-5555-5555-5555-555555555555',
        (SELECT "Id" FROM "AspNetUsers" WHERE "UserName"='fictional-stage7-admin'),'Вымышленный комментарий поручения', now());
    INSERT INTO "TaskHistoryEntries" ("Id","TaskId","EventType","ActorId","CreatedAt")
      VALUES ('66666666-6666-6666-6666-666666666666','55555555-5555-5555-5555-555555555555','Created',
        (SELECT "Id" FROM "AspNetUsers" WHERE "UserName"='fictional-stage7-admin'), now());
    SELECT setval('"TicketNumbers"', 7000000, true);`);
  check('вымышленная фикстура записана', seeded.code === 0, seeded.code === 0 ? '' : `код ${seeded.code}`);

  // Полный цифровой отпечаток: количество строк и агрегатный md5 по каждой таблице целиком.
  // Хеши паролей и stamps учитываются только внутри БД; наружу выходит только общий отпечаток.
  async function fingerprint(target) {
    const tables = await postgres.sql(`SELECT table_name FROM information_schema.tables
      WHERE table_schema = 'public' AND table_type = 'BASE TABLE' ORDER BY table_name`, { database: target });
    const names = tables.stdout.split('\n').map(line => line.trim()).filter(Boolean);
    if (names.length === 0) throw new Error('В базе нет ни одной таблицы.');
    const parts = [];
    for (const name of names) {
      const result = await postgres.sql(`SELECT count(*)::text || '|' || coalesce(md5(string_agg(t::text, E'\\n' ORDER BY t::text)), '') FROM "${name}" t`, { database: target });
      parts.push(`${name}=${result.stdout.trim()}`);
    }
    // Состояние последовательностей: last_value и признак is_called (pg_sequences отдаёт только last_value).
    const sequenceNames = await postgres.sql(`SELECT c.relname FROM pg_class c JOIN pg_namespace n ON n.oid = c.relnamespace
      WHERE c.relkind = 'S' AND n.nspname = 'public' ORDER BY c.relname`, { database: target });
    const sequenceParts = [];
    for (const name of sequenceNames.stdout.split('\n').map(line => line.trim()).filter(Boolean)) {
      const state = await postgres.sql(`SELECT last_value::text || '|' || is_called::text FROM "${name}"`, { database: target });
      sequenceParts.push(`${name}=${state.stdout.trim()}`);
    }
    parts.push(`Sequences=${sequenceParts.join(',')}`);
    return { text: parts.join('\n'), counts: new Map(parts.map(part => {
      const [table, rest] = part.split('=');
      return [table, Number.parseInt(rest.split('|')[0] ?? '0', 10)];
    })) };
  }

  const source = await fingerprint(postgres.database);
  const requiredTables = ['AspNetUsers', 'AspNetRoles', 'AspNetRoleClaims', 'AspNetUserRoles', 'AspNetUserClaims',
    'Classrooms', 'Equipment', 'EquipmentMaintenanceRecords', 'Tickets', 'TicketComments', 'TicketHistoryEntries',
    'TicketAttachments', 'WorkTasks', 'TaskComments', 'TaskHistoryEntries', '__EFMigrationsHistory'];
  const emptyTables = requiredTables.filter(table => (source.counts.get(table) ?? 0) === 0);
  check('в фикстуре заполнены все проверяемые таблицы', emptyTables.length === 0,
    emptyTables.length === 0 ? `${requiredTables.length} таблиц непустые` : `пустые: ${emptyTables.join(', ')}`);
  check('состояние последовательности номеров заявок ненулевое',
    /TicketNumbers=7000000\|true/.test(source.text), 'последовательность продвинута до 7000000');

  console.log('Защищённая копия вне Git (каталог 0700, файл 0600).');
  const protectedStore = await protectedDirectory('stage7-backup');
  await runDocker(['exec', postgres.name, 'pg_dump', '-U', postgres.user, '-d', postgres.database, '-Fc', '-f', '/tmp/stage7.dump'], {});
  await runDocker(['cp', `${postgres.name}:/tmp/stage7.dump`, join(protectedStore.directory, 'schoolcrm-stage7.dump')], {});
  await runDocker(['exec', postgres.name, 'rm', '-f', '/tmp/stage7.dump'], {});
  // docker cp создаёт файл с правами по умолчанию: права выставляются и проверяются явно.
  const { chmod } = await import('node:fs/promises');
  await chmod(join(protectedStore.directory, 'schoolcrm-stage7.dump'), 0o600);
  await chmod(protectedStore.directory, 0o700);
  const fileMode = await protectedStore.mode('schoolcrm-stage7.dump');
  const directoryMode = await protectedStore.directoryMode();
  check('файл копии имеет права 0600', fileMode === '0600', `фактический режим ${fileMode}`);
  check('каталог копии имеет права 0700', directoryMode === '0700', `фактический режим ${directoryMode}`);

  const list = await runDocker(['run', '--rm', '-v', `${protectedStore.directory}:/backup:ro`, 'postgres:17.11-alpine',
    'pg_restore', '--list', '/backup/schoolcrm-stage7.dump'], { allowFailure: true });
  const entries = (list.stdout.match(/^\d+;/gm) ?? []).length;
  check('архив читается (pg_restore --list)', list.code === 0 && entries > 0, `код ${list.code}, записей ${entries}`);

  console.log('Восстановление во вторую одноразовую базу.');
  await runDocker(['exec', postgres.name, 'createdb', '-U', postgres.user, restoreDatabase], {});
  await runDocker(['cp', join(protectedStore.directory, 'schoolcrm-stage7.dump'), `${postgres.name}:/tmp/restore.dump`], {});
  const restore = await runDocker(['exec', postgres.name, 'pg_restore', '-U', postgres.user, '-d', restoreDatabase, '--no-owner', '/tmp/restore.dump'],
    { allowFailure: true });
  check('восстановление выполнено (pg_restore)', restore.code === 0, `код ${restore.code}`);
  const restored = await fingerprint(restoreDatabase);
  check('восстановленные данные совпадают с источником', restored.text === source.text);
  const nextValue = await postgres.sql(`SELECT nextval('"TicketNumbers"')::text`, { database: restoreDatabase });
  check('состояние последовательности восстановлено', nextValue.stdout.trim() === '7000001',
    `следующее значение ${nextValue.stdout.trim()}`);

  console.log('Повторное восстановление в третью базу (детерминированность).');
  await runDocker(['exec', postgres.name, 'createdb', '-U', postgres.user, repeatDatabase], {});
  const repeat = await runDocker(['exec', postgres.name, 'pg_restore', '-U', postgres.user, '-d', repeatDatabase, '--no-owner', '/tmp/restore.dump'],
    { allowFailure: true });
  const repeated = await fingerprint(repeatDatabase);
  check('повторное восстановление даёт те же данные', repeat.code === 0 && repeated.text === source.text);

  console.log('Негативные проверки.');
  const mutated = await postgres.sql(`UPDATE "Classrooms" SET "Name" = 'Изменённое значение' WHERE "Id" = '11111111-1111-1111-1111-111111111111'`,
    { database: restoreDatabase });
  const afterMutation = await fingerprint(restoreDatabase);
  check('изменение данных после восстановления ломает сравнение', mutated.code === 0 && afterMutation.text !== source.text);
  await postgres.sql(`UPDATE "Classrooms" SET "Name" = 'Вымышленный кабинет' WHERE "Id" = '11111111-1111-1111-1111-111111111111'`,
    { database: restoreDatabase });

  let queryFailure = false;
  try { await postgres.sql('SELECT count(*) FROM "table_that_does_not_exist"', { database: restoreDatabase }); }
  catch { queryFailure = true; }
  check('ошибка SQL-запроса останавливает проверку (fail-closed)', queryFailure);

  await writeFile(join(protectedStore.directory, 'corrupt.dump'), 'not a pg archive', { mode: 0o600 });
  const corrupt = await runDocker(['run', '--rm', '-v', `${protectedStore.directory}:/backup:ro`, 'postgres:17.11-alpine',
    'pg_restore', '--list', '/backup/corrupt.dump'], { allowFailure: true });
  check('повреждённый архив отклонён с ненулевым кодом', corrupt.code !== 0, `код ${corrupt.code}`);
  await rm(join(protectedStore.directory, 'corrupt.dump'), { force: true });

  console.log(`Защищённая копия сохранена вне Git: ${protectedStore.directory}`);
} catch (error) {
  failures.push(error?.message || String(error));
  console.error(`ОШИБКА: ${error?.message || String(error)}`);
} finally {
  await registry.cleanup();
  if (workingDirectory) await rm(workingDirectory, { recursive: true, force: true });
}

console.log(failures.length === 0 ? 'ИТОГ: все проверки пройдены' : `ИТОГ: не пройдено (${failures.length} проверок)`);
process.exitCode = failures.length === 0 ? 0 : 1;
