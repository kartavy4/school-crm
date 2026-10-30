// Disposable real-API browser fixture. Never connects to the working Compose database.
import { spawn } from 'node:child_process';
import { randomBytes } from 'node:crypto';
import { mkdtemp, rm, writeFile } from 'node:fs/promises';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { fileURLToPath } from 'node:url';

const root = fileURLToPath(new URL('../', import.meta.url));
const project = `schoolcrm-browser-${randomBytes(8).toString('hex')}`;
const directory = await mkdtemp(join(tmpdir(), project + '-'));
const environmentFile = join(directory, 'test.env');
const overrideFile = join(directory, 'compose.yml');
const passwordFile = join(directory, 'password');
const userName = 'fictional-browser';
const password = 'Browser-test-' + randomBytes(24).toString('hex') + '!9aA';
const port = Number(process.env.SCHOOLCRM_BROWSER_PORT ?? 18080);
if (!Number.isInteger(port) || port < 1024 || port > 65535) throw new Error('Некорректный тестовый порт.');

const composeArgs = ['compose', '--project-name', project, '--project-directory', root,
  '--env-file', environmentFile, '-f', join(root, 'docker-compose.yml'), '-f', overrideFile];

function run(args, { quiet = false, allowFailure = false } = {}) {
  return new Promise((resolve, reject) => {
    const child = spawn('docker', args, { cwd: root, stdio: quiet ? 'ignore' : 'inherit',
      env: { ...process.env, COMPOSE_ANSI: 'never', COMPOSE_PROGRESS: 'plain' } });
    child.on('error', reject);
    child.on('close', code => code === 0 || allowFailure ? resolve() : reject(new Error(`Docker завершился с кодом ${code}.`)));
  });
}

let stop;
const stopped = new Promise(resolve => { stop = resolve; });
process.once('SIGINT', stop);
process.once('SIGTERM', stop);
// A pending Promise alone does not keep Node alive while the browser is being tested.
const keepAlive = setInterval(() => {}, 60_000);

try {
  await writeFile(environmentFile, [
    'POSTGRES_DB=schoolcrm_browser', 'POSTGRES_USER=schoolcrm_browser',
    `POSTGRES_PASSWORD=${randomBytes(32).toString('hex')}`, '',
  ].join('\n'), { mode: 0o600, flag: 'wx' });
  await writeFile(passwordFile, password, { mode: 0o600, flag: 'wx' });
  await writeFile(join(directory, 'credentials.json'), JSON.stringify({ userName, password }), { mode: 0o600, flag: 'wx' });
  await writeFile(overrideFile, `services:
  schoolcrm-db:
    volumes: !reset []
    tmpfs:
      - /var/lib/postgresql/data:rw,mode=0700
    restart: "no"
  schoolcrm-api:
    image: schoolcrm-schoolcrm-api
    volumes: !reset []
    tmpfs:
      - /var/lib/schoolcrm/keys:rw,uid=1654,gid=1654,mode=0700
    restart: "no"
  schoolcrm-web:
    image: schoolcrm-schoolcrm-web
    ports: !override
      - "127.0.0.1:${port}:80"
    restart: "no"
`, { mode: 0o600, flag: 'wx' });

  await run([...composeArgs, 'config', '--quiet']);
  await run([...composeArgs, 'up', '-d', '--no-build', '--wait', 'schoolcrm-db']);
  await run([...composeArgs, 'run', '--rm', '--no-deps', 'schoolcrm-api', '--migrate-database'], { quiet: true });
  // Root is used only by this disposable CLI container to read the 0600 bind-mounted password.
  await run([...composeArgs, 'run', '--rm', '--no-deps', '--user', '0',
    '--volume', `${passwordFile}:/run/secrets/browser-password:ro`,
    '-e', `BootstrapAdmin__UserName=${userName}`, '-e', 'BootstrapAdmin__DisplayName=Тестовый сотрудник',
    '-e', 'BootstrapAdmin__PasswordFile=/run/secrets/browser-password',
    'schoolcrm-api', '--initialize-auth'], { quiet: true });
  await run([...composeArgs, 'exec', '-T', 'schoolcrm-db', 'psql', '-U', 'schoolcrm_browser', '-d', 'schoolcrm_browser',
    '-v', 'ON_ERROR_STOP=1', '-c', `INSERT INTO "AspNetUserRoles" ("UserId", "RoleId")
      SELECT u."Id", r."Id" FROM "AspNetUsers" u CROSS JOIN "AspNetRoles" r
      WHERE u."UserName" = '${userName}' AND r."Name" = 'Teacher';`], { quiet: true });
  // Extra fictional Admin identities exist only in this disposable tmpfs database.
  // The production Users API deliberately cannot grant Admin; do not weaken it for tests.
  await run([...composeArgs, 'exec', '-T', 'schoolcrm-db', 'psql', '-U', 'schoolcrm_browser', '-d', 'schoolcrm_browser',
    '-v', 'ON_ERROR_STOP=1', '-c', `INSERT INTO "AspNetUsers"
      ("Id","UserName","NormalizedUserName","DisplayName","IsActive","MustChangePassword","CreatedAt",
       "PasswordHash","SecurityStamp","ConcurrencyStamp","EmailConfirmed","PhoneNumberConfirmed","TwoFactorEnabled","LockoutEnabled","AccessFailedCount")
      SELECT gen_random_uuid(), v.name, upper(v.name), v.label, true, false, now(), u."PasswordHash",
        gen_random_uuid()::text, gen_random_uuid()::text, false, false, false, true, 0
      FROM "AspNetUsers" u CROSS JOIN (VALUES ('fictional-task-admin2','Вымышленный второй Admin'),
        ('fictional-task-both','Вымышленный Manager Admin')) v(name,label) WHERE u."UserName" = '${userName}';
      INSERT INTO "AspNetUserRoles" ("UserId","RoleId") SELECT u."Id",r."Id" FROM "AspNetUsers" u CROSS JOIN "AspNetRoles" r
        WHERE u."UserName" IN ('fictional-task-admin2','fictional-task-both') AND r."Name"='Admin'
          OR u."UserName"='fictional-task-both' AND r."Name"='Manager';`], { quiet: true });
  await writeFile(join(directory, 'work-task-admins.json'), JSON.stringify({
    admin2: { userName: 'fictional-task-admin2', password }, both: { userName: 'fictional-task-both', password },
  }), { mode: 0o600, flag: 'wx' });
  await run([...composeArgs, 'up', '-d', '--no-build', '--wait']);
  // localhost has a separate cookie host from the working app on 127.0.0.1.
  console.log(`Browser fixture ready: http://localhost:${port}/equipment`);
  console.log(`Тестовые реквизиты (0600, вне Git): ${join(directory, 'credentials.json')}`);
  console.log('Ctrl+C завершает только этот временный проект; рабочая БД и volumes не используются.');
  await stopped;
} catch (error) {
  console.error(error.message);
  process.exitCode = 1;
} finally {
  clearInterval(keepAlive);
  await run([...composeArgs, 'down', '--remove-orphans'], { quiet: true, allowFailure: true });
  await rm(directory, { recursive: true, force: true });
  process.removeListener('SIGINT', stop);
  process.removeListener('SIGTERM', stop);
}
