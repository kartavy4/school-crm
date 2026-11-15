// Stage 7: клиентская часть проверки офлайн-окружения. Запускается внутри одноразового
// контейнера в той же внутренней сети, что и приложение: внешний маршрут отсутствует.
// В stdout выводятся только строки PASS/FAIL: ответы сервера, токены и пароли не печатаются.
import { readFile, writeFile } from 'node:fs/promises';
import https from 'node:https';
import net from 'node:net';
import dns from 'node:dns/promises';

const base = process.env.SCHOOLCRM_BASE_URL;
const resultsDirectory = process.env.SCHOOLCRM_RESULTS;
const passwordFile = process.env.SCHOOLCRM_PASSWORD_FILE;
const mode = process.argv[2] ?? 'scenario';
const failures = [];
const check = (name, ok, detail = '') => {
  console.log(`${ok ? 'PASS' : 'FAIL'} ${name}${detail ? ` — ${detail}` : ''}`);
  if (!ok) failures.push(name);
};

const ca = await readFile(process.env.NODE_EXTRA_CA_CERTS, 'utf8');
const jar = new Map();
function applyCookies(cookies) {
  for (const value of cookies ?? []) {
    const pair = value.split(';')[0];
    const index = pair.indexOf('=');
    if (index > 0) jar.set(pair.slice(0, index), pair.slice(index + 1));
  }
}
function cookieHeader() {
  return [...jar].map(([key, value]) => `${key}=${value}`).join('; ');
}

function request(path, { method = 'GET', body, token } = {}) {
  const url = new URL(path, base);
  const headers = {};
  if (body !== undefined) headers['Content-Type'] = 'application/json';
  if (token) headers[token.headerName] = token.requestToken;
  const cookie = cookieHeader();
  if (cookie) headers.Cookie = cookie;
  return new Promise((resolve, reject) => {
    const call = https.request({ hostname: url.hostname, port: url.port, path: url.pathname + url.search, method, headers, ca, timeout: 15_000 }, response => {
      const chunks = [];
      response.on('data', chunk => chunks.push(chunk));
      response.on('end', () => {
        applyCookies(response.headers['set-cookie']);
        resolve({ status: response.statusCode, headers: response.headers, body: Buffer.concat(chunks).toString('utf8'), cookies: response.headers['set-cookie'] ?? [] });
      });
    });
    call.on('timeout', () => call.destroy(new Error('timeout')));
    call.on('error', reject);
    if (body !== undefined) call.write(JSON.stringify(body));
    call.end();
  });
}

// The session cookie must be present, nonempty and protected exactly as the cookie policy requires.
function checkSessionCookie(cookies) {
  const auth = (cookies ?? []).filter(value => value.startsWith('SchoolCRM.Auth='));
  check('ровно одна сессионная cookie SchoolCRM.Auth', auth.length === 1, `найдено ${auth.length}`);
  if (auth.length !== 1) return;
  const value = auth[0];
  const body = value.split(';')[0].split('=')[1] ?? '';
  check('значение сессионной cookie непустое', body.length > 0);
  check('сессионная cookie имеет флаг Secure', /;\s*secure/i.test(value));
  check('сессионная cookie имеет флаг HttpOnly', /;\s*httponly/i.test(value));
  check('сессионная cookie имеет SameSite=Strict', /;\s*samesite=strict/i.test(value));
}

// The canary collector must find every secret in a log, and must not report a leak for a clean log.
function findLeak(logText, canaries) {
  return Object.entries(canaries).filter(([, value]) => typeof value === 'string' && value.length > 0 && logText.includes(value)).map(([name]) => name);
}

if (mode === 'probe') {
  // The client must have no external route at all: no default route in IPv4 and IPv6.
  // A missing route file is an error of the check, not an empty route table.
  let ipv4Routes;
  let ipv6Routes;
  try {
    ipv4Routes = await readFile('/proc/net/route', 'utf8');
    ipv6Routes = await readFile('/proc/net/ipv6_route', 'utf8');
  } catch (error) {
    check('таблицы маршрутов прочитаны', false, `код ${error.code ?? 'error'}`);
    ipv4Routes = '';
    ipv6Routes = '';
  }
  // A rejected default route (RTF_REJECT) is the kernel placeholder of a namespace without a route.
  const isRejected = flags => (Number.parseInt(flags ?? '0', 16) & 0x200) !== 0;
  const ipv4Default = ipv4Routes.split('\n').map(line => line.trim().split(/\s+/))
    .filter(fields => fields.length > 3 && fields[1] === '00000000' && !isRejected(fields[3]));
  const ipv6Default = ipv6Routes.split('\n').map(line => line.trim().split(/\s+/))
    .filter(fields => fields.length > 8 && fields[0] === '00000000000000000000000000000000' && fields[1] === '00' && !isRejected(fields[8]));
  check('в контейнере нет маршрута по умолчанию IPv4', ipv4Default.length === 0, `записей ${ipv4Default.length}`);
  check('в контейнере нет маршрута по умолчанию IPv6', ipv6Default.length === 0, `записей ${ipv6Default.length}`);

  const connect = (host, family) => new Promise(resolve => {
    const socket = net.connect({ host, port: 443, family });
    const done = code => { socket.destroy(); resolve(code); };
    socket.setTimeout(4_000, () => done('timeout'));
    socket.on('error', error => done(error.code ?? 'error'));
    socket.on('connect', () => done('connected'));
  });
  const ipv4Code = await connect('1.1.1.1', 4);
  check('внешнее соединение по IPv4 невозможно', ipv4Code !== 'connected', `результат ${ipv4Code}`);
  const ipv6Code = await connect('2606:4700:4700::1111', 6);
  check('внешнее соединение по IPv6 невозможно', ipv6Code !== 'connected', `результат ${ipv6Code}`);
  let dnsCode = 'resolved';
  try { await dns.lookup('example.com'); } catch (error) { dnsCode = error.code ?? 'error'; }
  check('внешний DNS не разрешается', dnsCode !== 'resolved', `результат ${dnsCode}`);

  // Negative self-test: the checker has to detect a synthetic secret in a synthetic log.
  const syntheticCanary = 'synthetic-canary-for-self-test';
  const detected = findLeak(`log line with ${syntheticCanary} inside`, { synthetic: syntheticCanary });
  check('проверка утечек обнаруживает синтетический секрет', detected.length === 1, `найдено ${detected.length}`);
  const clean = findLeak('log line without any secret', { synthetic: syntheticCanary });
  check('проверка утечек не даёт ложных срабатываний', clean.length === 0);
} else {
  const health = await request('/api/health/ready');
  check('health/ready через Caddy отвечает успехом', health.status === 200 && health.body.includes('healthy'), `код ${health.status}`);

  const index = await request('/');
  check('frontend отдаётся через Caddy', index.status === 200 && index.body.includes('<html'), `код ${index.status}`);
  const externalOrigins = [...index.body.matchAll(/(?:src|href)="(https?:\/\/[^"]+)"/g)].map(match => match[1]);
  check('в разметке нет внешних ресурсов (без CDN)', externalOrigins.length === 0, externalOrigins.join(', '));
  const scriptMatch = index.body.match(/src="(\/assets\/[^"]+\.js)"/);
  const styleMatch = index.body.match(/href="(\/assets\/[^"]+\.css)"/);
  check('в разметке есть локальный js-бандл', Boolean(scriptMatch));
  check('в разметке есть локальный css-бандл', Boolean(styleMatch));
  if (scriptMatch) {
    const bundle = await request(scriptMatch[1]);
    check('js-бандл отдаётся локально', bundle.status === 200 && bundle.body.length > 0, `код ${bundle.status}`);
  }
  if (styleMatch) {
    const style = await request(styleMatch[1]);
    check('css-бандл отдаётся локально', style.status === 200 && style.body.length > 0, `код ${style.status}`);
  }

  const password = (await readFile(passwordFile, 'utf8')).trim();
  const csrfBefore = JSON.parse((await request('/api/auth/csrf')).body);
  const csrfBeforeLogin = csrfBefore.requestToken;
  const login = await request('/api/auth/login', { method: 'POST', body: { userName: 'fictional-stage7-admin', password }, token: csrfBefore });
  check('вход по HTTPS выполнен', login.status === 200, `код ${login.status}`);
  checkSessionCookie(login.cookies);
  const csrfAfter = JSON.parse((await request('/api/auth/csrf')).body);
  const csrfAfterLogin = csrfAfter.requestToken;

  // Every secret of this run is stored under its own prefixed key, so the runs do not overwrite each other.
  const canaryFile = `${resultsDirectory}/canaries.json`;
  let existing = {};
  if (mode === 'verify') {
    try {
      existing = JSON.parse(await readFile(canaryFile, 'utf8'));
    } catch {
      check('значения-кандидаты предыдущего прогона прочитаны', false, 'файл кандидатов недоступен или повреждён');
    }
  }
  const canaries = {
    [`${mode}.password`]: password,
    [`${mode}.csrfTokenBeforeLogin`]: csrfBeforeLogin,
    [`${mode}.csrfTokenAfterLogin`]: csrfAfterLogin,
    [`${mode}.sessionCookie`]: jar.get('SchoolCRM.Auth') ?? ''
  };
  for (const [name, value] of Object.entries(canaries)) {
    check(`значение-кандидат ${name} собрано`, typeof value === 'string' && value.length > 0);
  }

  if (mode === 'scenario') {
    const createTicket = await request('/api/tickets', { method: 'POST', token: csrfAfter,
      body: { title: 'Вымышленная заявка офлайн-проверки', description: 'Проверка работы без внешнего интернета', category: 'Other' } });
    check('заявка создана', createTicket.status === 201, `код ${createTicket.status}`);
    const ticket = createTicket.status === 201 ? JSON.parse(createTicket.body) : null;
    const readTicket = ticket ? await request(`/api/tickets/${ticket.id}`) : { status: 0, body: '' };
    check('заявка прочитана обратно', readTicket.status === 200 && readTicket.body.includes('Вымышленная заявка офлайн-проверки'), `код ${readTicket.status}`);

    const createTask = await request('/api/work-tasks', { method: 'POST', token: csrfAfter,
      body: { title: 'Вымышленное поручение офлайн-проверки', description: 'Проверка работы без внешнего интернета',
        priority: 'Normal', dueDate: '2026-12-01', assignedToId: JSON.parse(login.body).id, equipmentId: null } });
    check('поручение создано', createTask.status === 201, `код ${createTask.status}`);
    const task = createTask.status === 201 ? JSON.parse(createTask.body) : null;
    await writeFile(`${resultsDirectory}/ids.json`, JSON.stringify({ ticketId: ticket?.id ?? null, taskId: task?.id ?? null }));
  } else {
    const ids = JSON.parse(await readFile(`${resultsDirectory}/ids.json`, 'utf8'));
    const ticket = ids.ticketId ? await request(`/api/tickets/${ids.ticketId}`) : { status: 0, body: '' };
    check('заявка сохранилась после перезапуска', ticket.status === 200 && ticket.body.includes('Вымышленная заявка офлайн-проверки'), `код ${ticket.status}`);
    const task = ids.taskId ? await request(`/api/work-tasks/${ids.taskId}`) : { status: 0, body: '' };
    check('поручение сохранилось после перезапуска', task.status === 200 && task.body.includes('Вымышленное поручение офлайн-проверки'), `код ${task.status}`);
  }

  await writeFile(canaryFile, JSON.stringify({ ...existing, ...canaries }), { mode: 0o600 });
}

console.log(failures.length === 0 ? 'ИТОГ КЛИЕНТА: все проверки пройдены' : `ИТОГ КЛИЕНТА: не пройдено (${failures.length} проверок)`);
process.exitCode = failures.length === 0 ? 0 : 1;
