// Stage 7: проверка работы без внешнего интернета и гигиены технических логов.
// Одноразовое окружение: внутренняя сеть Docker без внешнего маршрута и без опубликованных портов,
// одноразовая PostgreSQL, production-образы API и web, эфемерный сертификат Caddy и
// вымышленная учётная запись. Рабочее окружение, его БД, ключи и пользователи не используются.
import { execFileSync } from 'node:child_process';
import { mkdtemp, mkdir, readFile, rm, writeFile } from 'node:fs/promises';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { randomBytes } from 'node:crypto';
import { fileURLToPath } from 'node:url';
import { createResourceRegistry, randomName, runDocker, startDisposablePostgres } from './lib/disposable-environment.mjs';

const apiImage = 'schoolcrm-stage7-api:offline';
const webImage = 'schoolcrm-stage7-web:offline';
const clientImage = 'node:24.22.0-alpine';
const subnet = '172.31.253.0/24';
const proxyAddress = '172.31.253.10';
const apiAddress = '172.31.253.20';
const siteName = 'stage7.internal';
const registry = createResourceRegistry();
registry.installSignalHandlers();
const network = randomName('schoolcrm-stage7-offline');
const databaseContainer = registry.ownContainer(randomName('schoolcrm-stage7-offline-db'));
const apiContainer = registry.ownContainer(randomName('schoolcrm-stage7-offline-api'));
const webContainer = registry.ownContainer(randomName('schoolcrm-stage7-offline-web'));
const migrateContainer = registry.ownContainer(randomName('schoolcrm-stage7-offline-migrate'));
const initContainer = registry.ownContainer(randomName('schoolcrm-stage7-offline-init'));
const noCertificateContainer = registry.ownContainer(randomName('schoolcrm-stage7-offline-nocert'));
const clientContainer = registry.ownContainer(randomName('schoolcrm-stage7-offline-client'));
const keysVolume = registry.ownVolume(randomName('schoolcrm-stage7-offline-keys'));
const dataVolume = registry.ownVolume(randomName('schoolcrm-stage7-offline-caddy'));
const failures = [];
const check = (name, ok, detail = '') => {
  console.log(`${ok ? 'PASS' : 'FAIL'} ${name}${detail ? ` — ${detail}` : ''}`);
  if (!ok) failures.push(name);
};
const scriptDirectory = fileURLToPath(new URL('.', import.meta.url));

let postgres;
let workingDirectory;
try {
  console.log('Подготовка образов и проверка их наличия (до изоляции сети).');
  await runDocker(['build', '--target', 'runtime', '-t', apiImage, '-f', 'backend/Dockerfile', '.'], { inheritStdout: true });
  await runDocker(['build', '-t', webImage, '-f', 'frontend/Dockerfile', 'frontend'], { inheritStdout: true });
  const clientImagePresent = await runDocker(['image', 'inspect', clientImage], { allowFailure: true });
  if (clientImagePresent.code !== 0) {
    console.log(`Образ ${clientImage} отсутствует локально: загружается заранее, до включения изоляции.`);
    await runDocker(['pull', clientImage], { inheritStdout: true });
  }
  check('образы для проверки доступны локально', true, `${apiImage}, ${webImage}, ${clientImage}`);

  process.umask(0o077);
  workingDirectory = await mkdtemp(join(tmpdir(), 'schoolcrm-stage7-offline-'));
  const certificateDirectory = join(workingDirectory, 'certificate');
  const resultsDirectory = join(workingDirectory, 'results');
  await mkdir(certificateDirectory, { recursive: true, mode: 0o700 });
  await mkdir(resultsDirectory, { recursive: true, mode: 0o700 });
  execFileSync('openssl', ['req', '-x509', '-newkey', 'rsa:2048', '-keyout', join(certificateDirectory, 'key.pem'),
    '-out', join(certificateDirectory, 'cert.pem'), '-days', '1', '-nodes', '-subj', '/CN=schoolcrm-stage7-check.invalid'], { stdio: 'ignore' });
  const passwordFile = join(certificateDirectory, 'password.txt');
  await writeFile(passwordFile, randomBytes(16).toString('hex'), { mode: 0o600 });
  execFileSync('openssl', ['pkcs12', '-export', '-out', join(certificateDirectory, 'protection.pfx'),
    '-inkey', join(certificateDirectory, 'key.pem'), '-in', join(certificateDirectory, 'cert.pem'),
    '-passout', `file:${passwordFile}`], { stdio: 'ignore' });

  console.log('Создание внутренней сети без внешнего маршрута.');
  const created = await runDocker(['network', 'create', '--internal', '--subnet', subnet, network], { allowFailure: true });
  if (created.code !== 0) {
    // Занятая подсеть или существующая сеть: чужая сеть не удаляется, проверка останавливается.
    throw new Error('Не удалось создать внутреннюю сеть проверки (подсеть занята или сеть уже существует).');
  }
  registry.ownNetwork(network);
  const networkInternal = await runDocker(['network', 'inspect', network, '--format', '{{.Internal}}'], { allowFailure: true });
  check('сеть проверки внутренняя (Internal=true)', networkInternal.code === 0 && networkInternal.stdout.trim() === 'true',
    networkInternal.code === 0 ? `Internal=${networkInternal.stdout.trim()}` : `код ${networkInternal.code}`);

  postgres = await startDisposablePostgres({ network, name: databaseContainer, networkExists: true, registry });
  await runDocker(['volume', 'create', keysVolume]);
  await runDocker(['volume', 'create', dataVolume]);

  const apiEnvironment = [
    '--env', 'ASPNETCORE_ENVIRONMENT=Production',
    '--env', 'SchoolTimeZone=Asia/Yekaterinburg',
    '--env', `ConnectionStrings__SchoolCrm=${postgres.connectionString}`,
    '--env', 'DataProtection__KeysPath=/var/lib/schoolcrm/keys',
    '--env', 'DataProtection__CertificatePath=/run/secrets/protection.pfx',
    '--env', 'DataProtection__CertificatePasswordFile=/run/secrets/pfx-password.txt',
    '--env', `ReverseProxy__KnownProxies__0=${proxyAddress}`,
    '--network-alias', 'schoolcrm-api',
    '--mount', `source=${keysVolume},target=/var/lib/schoolcrm/keys`,
    '--mount', `type=bind,source=${join(certificateDirectory, 'protection.pfx')},target=/run/secrets/protection.pfx,readonly`,
    '--mount', `type=bind,source=${passwordFile},target=/run/secrets/pfx-password.txt,readonly`
  ];

  console.log('Применение миграций одноразовым production-образом.');
  const migrate = await runDocker(['run', '--name', migrateContainer, '--network', network, ...apiEnvironment,
    apiImage, '--migrate-database'], { allowFailure: true });
  check('миграции применены', migrate.code === 0, `код ${migrate.code}`);

  await runDocker(['run', '--detach', '--name', apiContainer, '--network', network, ...apiEnvironment, '--ip', apiAddress, apiImage]);
  const readyDeadline = Date.now() + 60_000;
  let apiReady = false;
  while (Date.now() < readyDeadline) {
    const probe = await runDocker(['exec', apiContainer, 'wget', '-q', '-O', '-', 'http://127.0.0.1:8080/api/health/ready'], { allowFailure: true });
    if (probe.code === 0) { apiReady = true; break; }
    await new Promise(done => setTimeout(done, 1_000));
  }
  check('production API запустился без внешнего интернета', apiReady);

  // Эфемерный Caddy с внутренним CA: клиент доверяет только корню этого одноразового экземпляра.
  const caddyfile = join(workingDirectory, 'Caddyfile');
  await writeFile(caddyfile, `{
  admin off
}
https://${siteName} {
  tls internal
  @api path /api /api/*
  handle @api {
    reverse_proxy schoolcrm-api:8080
  }
  handle {
    root * /srv
    route {
      try_files {path} /index.html
      header /index.html Cache-Control "no-cache"
      file_server
    }
  }
}
`, { mode: 0o600 });
  await runDocker(['run', '--detach', '--name', webContainer, '--network', network, '--ip', proxyAddress,
    '--network-alias', siteName, '--mount', `source=${dataVolume},target=/data`,
    '--mount', `type=bind,source=${caddyfile},target=/etc/caddy/Caddyfile,readonly`, webImage]);

  const rootCertificate = join(workingDirectory, 'caddy-root.crt');
  let rootReady = false;
  for (let attempt = 0; attempt < 60 && !rootReady; attempt += 1) {
    const copy = await runDocker(['cp', `${webContainer}:/data/caddy/pki/authorities/local/root.crt`, rootCertificate], { allowFailure: true });
    rootReady = copy.code === 0;
    if (!rootReady) await new Promise(done => setTimeout(done, 1_000));
  }
  check('Caddy выпустил эфемерный корневой сертификат', rootReady);

  console.log('Вымышленный администратор для сценария офлайн-проверки.');
  const adminPasswordFile = join(workingDirectory, 'admin-password.txt');
  await writeFile(adminPasswordFile, `Stage7-${randomBytes(12).toString('hex')}!aA1`, { mode: 0o600 });
  const initialize = await runDocker(['run', '--name', initContainer, '--network', network, ...apiEnvironment,
    '--user', '0', '--mount', `type=bind,source=${adminPasswordFile},target=/run/secrets/admin-password,readonly`,
    '--env', 'BootstrapAdmin__UserName=fictional-stage7-admin', '--env', 'BootstrapAdmin__DisplayName=Вымышленный администратор',
    '--env', 'BootstrapAdmin__PasswordFile=/run/secrets/admin-password', apiImage, '--initialize-auth'], { allowFailure: true });
  check('вымышленный администратор создан', initialize.code === 0, `код ${initialize.code}`);
  await postgres.sql(`INSERT INTO "AspNetUserRoles" ("UserId", "RoleId")
    SELECT u."Id", r."Id" FROM "AspNetUsers" u CROSS JOIN "AspNetRoles" r
    WHERE u."UserName" = 'fictional-stage7-admin' AND r."Name" IN ('Teacher', 'Manager');`);

  async function runClient(mode) {
    // Контейнер клиента зарегистрирован заранее: прерывание не оставляет его работающим.
    const result = await runDocker(['run', '--rm', '--name', clientContainer, '--network', network,
      '--env', `SCHOOLCRM_BASE_URL=https://${siteName}`,
      '--env', 'SCHOOLCRM_RESULTS=/results',
      '--env', 'SCHOOLCRM_PASSWORD_FILE=/run/secrets/admin-password',
      '--env', 'NODE_EXTRA_CA_CERTS=/run/secrets/caddy-root.crt',
      '--mount', `type=bind,source=${join(scriptDirectory, 'lib', 'offline-client.mjs')},target=/check/offline-client.mjs,readonly`,
      '--mount', `type=bind,source=${rootCertificate},target=/run/secrets/caddy-root.crt,readonly`,
      '--mount', `type=bind,source=${adminPasswordFile},target=/run/secrets/admin-password,readonly`,
      '--mount', `type=bind,source=${resultsDirectory},target=/results`,
      clientImage, 'node', '/check/offline-client.mjs', mode], { allowFailure: true });
    // Печатаются только строки PASS/FAIL клиента; его stderr может содержать ответы сервера и не выводится.
    process.stdout.write(result.stdout);
    return result;
  }

  console.log('Сценарий в одноразовой сети: вход, заявка, поручение, чтение.');
  const scenario = await runClient('scenario');
  check('клиентский сценарий пройден', scenario.code === 0, `код ${scenario.code}`);

  console.log('Безопасный перезапуск сервиса: данные должны сохраниться.');
  await runDocker(['restart', apiContainer]);
  const restartDeadline = Date.now() + 60_000;
  let restarted = false;
  while (Date.now() < restartDeadline) {
    const probe = await runDocker(['exec', apiContainer, 'wget', '-q', '-O', '-', 'http://127.0.0.1:8080/api/health/ready'], { allowFailure: true });
    if (probe.code === 0) { restarted = true; break; }
    await new Promise(done => setTimeout(done, 1_000));
  }
  check('API поднялся после перезапуска', restarted);
  const verify = await runClient('verify');
  check('данные сохранились после перезапуска', verify.code === 0, `код ${verify.code}`);

  console.log('Проверка сети: маршруты и внешние подключения изнутри изолированной сети.');
  const probe = await runClient('probe');
  check('сетевые пробы пройдены', probe.code === 0, `код ${probe.code}`);

  console.log('Проверка изоляции: сеть, подключения и опубликованные порты.');
  for (const container of [apiContainer, webContainer, databaseContainer]) {
    const inspect = await runDocker(['inspect', container, '--format', '{{json .NetworkSettings.Networks}}'], { allowFailure: true });
    let attached = [];
    if (inspect.code === 0) {
      try { attached = Object.keys(JSON.parse(inspect.stdout)); } catch { attached = []; }
    }
    check(`контейнер ${container.slice(-6)} подключён только к внутренней сети`,
      inspect.code === 0 && attached.length === 1 && attached[0] === network,
      inspect.code === 0 ? `сети: ${attached.join(', ') || 'нет'}` : `код ${inspect.code}`);
  }
  const published = await runDocker(['ps', '--filter', `network=${network}`, '--format', '{{.Names}} {{.Ports}}'], { allowFailure: true });
  check('в изолированной сети нет опубликованных портов', published.code === 0 && !published.stdout.includes('->'),
    published.code === 0 ? published.stdout.replace(/\n/g, ' ').trim() : `код ${published.code}`);

  console.log('Негативные проверки защиты production-конфигурации.');
  const insecure = await runDocker(['exec', apiContainer, 'wget', '-S', '-O', '/dev/null', 'http://127.0.0.1:8080/api/auth/csrf'], { allowFailure: true });
  check('обычный HTTP для auth-пути отклонён (400)', insecure.stderr.includes('400'), 'ожидается 400');
  const withoutCertificate = await runDocker(['run', '--name', noCertificateContainer, '--network', network,
    '--env', 'ASPNETCORE_ENVIRONMENT=Production', '--env', 'SchoolTimeZone=Asia/Yekaterinburg',
    '--env', `ConnectionStrings__SchoolCrm=${postgres.connectionString}`, '--env', 'DataProtection__KeysPath=/var/lib/schoolcrm/keys',
    apiImage], { allowFailure: true });
  const noCertificateOutput = `${withoutCertificate.stdout}\n${withoutCertificate.stderr}`;
  check('без сертификата Data Protection API не стартует', withoutCertificate.code !== 0, `код ${withoutCertificate.code}`);
  check('сообщение о сертификате безопасно', noCertificateOutput.includes('DataProtection:CertificatePath') && !noCertificateOutput.includes(postgres.password));

  console.log('Проверка гигиены технических логов.');
  let canaries = {};
  let canariesReadable = true;
  try {
    canaries = JSON.parse(await readFile(join(resultsDirectory, 'canaries.json'), 'utf8'));
  } catch {
    canariesReadable = false;
  }
  check('файл значений-кандидатов прочитан', canariesReadable);
  const requiredCanaries = ['scenario.password', 'scenario.csrfTokenBeforeLogin', 'scenario.csrfTokenAfterLogin', 'scenario.sessionCookie',
    'verify.password', 'verify.csrfTokenBeforeLogin', 'verify.csrfTokenAfterLogin', 'verify.sessionCookie'];
  const missingCanaries = requiredCanaries.filter(name => typeof canaries[name] !== 'string' || canaries[name].length === 0);
  check('все обязательные значения-кандидаты собраны', missingCanaries.length === 0,
    missingCanaries.length === 0 ? `${requiredCanaries.length} значений` : `отсутствуют: ${missingCanaries.join(', ')}`);
  const logCanaries = { ...canaries, connectionString: postgres.connectionString, databasePassword: postgres.password };
  const logSources = [['API', apiContainer], ['Caddy', webContainer], ['инициализация', initContainer], ['миграции', migrateContainer]];
  for (const [label, container] of logSources) {
    const logs = await runDocker(['logs', container], { allowFailure: true });
    check(`логи «${label}» прочитаны`, logs.code === 0, `код ${logs.code}`);
    const logText = `${logs.stdout}\n${logs.stderr}`;
    const found = Object.entries(logCanaries).filter(([, value]) => typeof value === 'string' && value.length > 0 && logText.includes(value)).map(([name]) => name);
    check(`в логах «${label}» нет пароля, строки подключения, CSRF-токенов и значения сессионной cookie`, found.length === 0,
      found.length === 0 ? 'ничего не найдено' : `найдено: ${found.join(', ')}`);
  }
} catch (error) {
  failures.push(error?.message || String(error));
  console.error(`ОШИБКА: ${error?.message || String(error)}`);
} finally {
  await registry.cleanup();
  if (workingDirectory) await rm(workingDirectory, { recursive: true, force: true });
}

console.log(failures.length === 0 ? 'ИТОГ: все проверки пройдены' : `ИТОГ: не пройдено (${failures.length} проверок)`);
process.exitCode = failures.length === 0 ? 0 : 1;
