// Stage 7: параллельное применение миграций двумя независимыми процессами.
// Скрипт работает только с одноразовой PostgreSQL во внутренней сети Docker.
// Основная БД рабочего окружения не используется и не изменяется.
//
// Исходный дефект (параллельные миграции без advisory-блокировки) исследован и сохранён как
// доказательство: базовый commit 8edd87c, минимальный журнал PostgreSQL и выдержки из EF Core 10
// и Npgsql 10 — в /Users/maksimbarannikov/.local/share/schoolcrm/backups/stage7-evidence/
// (файлы f02-pre-fix-postgres-trace.log и f02-ef-lock-investigation.md). Это расследование не
// повторяется здесь: рутинная проверка тестирует только текущий исходный код.
import { execFileSync } from 'node:child_process';
import { mkdtemp, mkdir, rm, writeFile } from 'node:fs/promises';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { randomBytes } from 'node:crypto';
import { createResourceRegistry, randomName, runDocker, startDisposablePostgres } from './lib/disposable-environment.mjs';

const apiImage = 'schoolcrm-stage7-api:check';
const registry = createResourceRegistry();
registry.installSignalHandlers();
const network = randomName('schoolcrm-stage7-migration');
const databaseContainer = registry.ownContainer(randomName('schoolcrm-stage7-migration-db'));
const keysVolume = registry.ownVolume(randomName('schoolcrm-stage7-migration-keys'));
const failures = [];
const check = (name, ok, detail = '') => {
  console.log(`${ok ? 'PASS' : 'FAIL'} ${name}${detail ? ` — ${detail}` : ''}`);
  if (!ok) failures.push(name);
};

let postgres;
let workingDirectory;
try {
  console.log('Сборка production-образа API с текущим исходным кодом (используется кэш слоёв).');
  await runDocker(['build', '--target', 'runtime', '-t', apiImage, '-f', 'backend/Dockerfile', '.'], { inheritStdout: true });

  process.umask(0o077);
  workingDirectory = await mkdtemp(join(tmpdir(), 'schoolcrm-stage7-migration-'));
  const certificateDirectory = join(workingDirectory, 'certificate');
  await mkdir(certificateDirectory, { recursive: true, mode: 0o700 });
  execFileSync('openssl', ['req', '-x509', '-newkey', 'rsa:2048', '-keyout', join(certificateDirectory, 'key.pem'),
    '-out', join(certificateDirectory, 'cert.pem'), '-days', '1', '-nodes', '-subj', '/CN=schoolcrm-stage7-check.invalid'], { stdio: 'ignore' });
  const passwordFile = join(certificateDirectory, 'password.txt');
  await writeFile(passwordFile, randomBytes(16).toString('hex'), { mode: 0o600 });
  execFileSync('openssl', ['pkcs12', '-export', '-out', join(certificateDirectory, 'protection.pfx'),
    '-inkey', join(certificateDirectory, 'key.pem'), '-in', join(certificateDirectory, 'cert.pem'),
    '-passout', `file:${passwordFile}`], { stdio: 'ignore' });

  const created = await runDocker(['network', 'create', '--internal', network], { allowFailure: true });
  if (created.code !== 0) throw new Error('Не удалось создать внутреннюю сеть проверки.');
  registry.ownNetwork(network);
  postgres = await startDisposablePostgres({ network, name: databaseContainer, networkExists: true, registry });
  await runDocker(['volume', 'create', keysVolume]);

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

  async function migrate(name, environment = apiEnvironment) {
    registry.ownContainer(name);
    return runDocker(['run', '--name', name, '--network', network, ...environment, apiImage, '--migrate-database'], { allowFailure: true });
  }

  async function history(database = postgres.database) {
    const result = await postgres.sql('SELECT count(*)::text || \'|\' || count(DISTINCT "MigrationId")::text FROM "__EFMigrationsHistory"', { database });
    return result.stdout.trim();
  }

  console.log('Случай 1: две независимые команды миграции на пустой базе.');
  const [first, second] = await Promise.all([
    migrate(randomName('schoolcrm-stage7-migration-a')),
    migrate(randomName('schoolcrm-stage7-migration-b'))
  ]);
  check('обе команды завершились успешно', first.code === 0 && second.code === 0, `коды ${first.code} и ${second.code}`);
  const appliedAfterFresh = await history();
  check('каждая миграция применена ровно один раз', appliedAfterFresh === '11|11', `строк и разных: ${appliedAfterFresh}`);

  console.log('Случай 2: две независимые команды миграции на уже мигрированной базе.');
  const [third, fourth] = await Promise.all([
    migrate(randomName('schoolcrm-stage7-migration-c')),
    migrate(randomName('schoolcrm-stage7-migration-d'))
  ]);
  check('обе команды завершились успешно', third.code === 0 && fourth.code === 0, `коды ${third.code} и ${fourth.code}`);
  const appliedAfterRepeat = await history();
  check('история миграций не изменилась', appliedAfterRepeat === appliedAfterFresh, `строк и разных: ${appliedAfterRepeat}`);

  console.log('Случай 3: миграция падает — команда обязана дать ненулевой код и безопасное сообщение.');
  await postgres.sql('DROP DATABASE IF EXISTS "schoolcrm_check_broken"', { database: 'postgres' });
  await postgres.sql('CREATE DATABASE "schoolcrm_check_broken"', { database: 'postgres' });
  await postgres.sql('CREATE TABLE "AspNetUsers" ("Id" uuid)', { database: 'schoolcrm_check_broken' });
  const brokenEnvironment = apiEnvironment.map(value => value.includes('Database=schoolcrm_check')
    ? value.replace('Database=schoolcrm_check', 'Database=schoolcrm_check_broken')
    : value);
  const broken = await migrate(randomName('schoolcrm-stage7-migration-broken'), brokenEnvironment);
  const output = `${broken.stdout}\n${broken.stderr}`;
  check('упавшая миграция даёт ненулевой код выхода', broken.code !== 0, `код ${broken.code}`);
  check('оператор получает безопасное сообщение без трассировки стека',
    output.includes('Database migration failed') && !output.includes('Unhandled exception') && !output.includes('   at SchoolCRM'),
    output.includes('Database migration failed') ? 'безопасное сообщение' : 'неожиданный вывод');
  check('в выводе нет пароля базы', !output.includes(postgres.password));

  console.log('Случай 4: обычный запуск приложения не применяет миграции.');
  await postgres.sql('DROP DATABASE IF EXISTS "schoolcrm_check_plain"', { database: 'postgres' });
  await postgres.sql('CREATE DATABASE "schoolcrm_check_plain"', { database: 'postgres' });
  const plainEnvironment = apiEnvironment.map(value => value.includes('Database=schoolcrm_check')
    ? value.replace('Database=schoolcrm_check', 'Database=schoolcrm_check_plain')
    : value);
  const plainContainer = registry.ownContainer(randomName('schoolcrm-stage7-migration-plain'));
  await runDocker(['run', '--detach', '--name', plainContainer, '--network', network, ...plainEnvironment, apiImage]);
  // Приложение должно действительно работать: иначе проверка схемы прошла бы вхолостую.
  const readyDeadline = Date.now() + 60_000;
  let plainReady = false;
  while (Date.now() < readyDeadline) {
    const probe = await runDocker(['exec', plainContainer, 'wget', '-q', '-O', '-', 'http://127.0.0.1:8080/api/health/ready'], { allowFailure: true });
    if (probe.code === 0) { plainReady = true; break; }
    await new Promise(done => setTimeout(done, 1_000));
  }
  check('приложение без команды миграции запустилось и отвечает health/ready', plainReady);
  const plainTables = await postgres.sql(`SELECT count(*)::text FROM information_schema.tables WHERE table_schema = 'public' AND table_name <> '__EFMigrationsHistory'`, { database: 'schoolcrm_check_plain' });
  check('запуск приложения не создаёт схему', plainReady && plainTables.stdout.trim() === '0', `таблиц: ${plainTables.stdout.trim()}`);
} catch (error) {
  failures.push(error?.message || String(error));
  console.error(`ОШИБКА: ${error?.message || String(error)}`);
} finally {
  await registry.cleanup();
  if (workingDirectory) await rm(workingDirectory, { recursive: true, force: true });
}

console.log(failures.length === 0 ? 'ИТОГ: все проверки пройдены' : `ИТОГ: не пройдено (${failures.length} проверок)`);
process.exitCode = failures.length === 0 ? 0 : 1;
