// Mutating HTTP smoke for scripts/auth-browser-environment.mjs ONLY, with fictional records.
import assert from 'node:assert/strict';
import { readFile, writeFile } from 'node:fs/promises';
import { basename, dirname, join } from 'node:path';
import { randomBytes } from 'node:crypto';

const base = new URL(process.env.SCHOOLCRM_URL ?? 'http://localhost:18080');
const credentialsPath = process.env.SCHOOLCRM_TEST_CREDENTIALS;
assert.ok(credentialsPath && basename(credentialsPath) === 'credentials.json' &&
  basename(dirname(credentialsPath)).startsWith('schoolcrm-browser-'), 'Use the disposable browser fixture credentials file');
assert.ok(base.hostname === 'localhost' && Number(base.port) >= 1024 && base.port !== '8080', 'Only the disposable localhost fixture is allowed');
const credentials = JSON.parse(await readFile(credentialsPath, 'utf8'));

class Browser {
  cookies = new Map();
  async request(path, expected, method = 'GET', body, token) {
    const response = await fetch(new URL(path, base), { method, redirect: 'manual', signal: AbortSignal.timeout(10000),
      headers: { Cookie: [...this.cookies].map(([key, value]) => `${key}=${value}`).join('; '),
        ...(body === undefined ? {} : { 'Content-Type': 'application/json' }),
        ...(token ? { [token.headerName]: token.requestToken } : {}) },
      body: body === undefined ? undefined : JSON.stringify(body) });
    for (const cookie of response.headers.getSetCookie()) {
      const pair = cookie.split(';')[0];
      const index = pair.indexOf('=');
      this.cookies.set(pair.slice(0, index), pair.slice(index + 1));
    }
    assert.equal(response.status, expected, `${method} ${path}`);
    if (path.startsWith('/api/classrooms')) assert.equal(response.headers.get('cache-control'), 'no-store');
    return response.status === 204 ? null : response.json();
  }
  csrf() { return this.request('/api/auth/csrf', 200); }
  async login(account) { await this.request('/api/auth/login', 200, 'POST', account, await this.csrf()); }
  async write(path, body, expected = 200, method = 'POST') { return this.request(path, expected, method, body, await this.csrf()); }
}

const admin = new Browser();
await admin.login(credentials);
await admin.request('/api/auth/me', 200);
const suffix = randomBytes(4).toString('hex');
const number = `ТЕСТ-${suffix}`;
const classroom = await admin.write('/api/classrooms', { number, name: 'Тестовая лаборатория', floor: -1, description: '<b>Обычный текст</b>' }, 201);
assert.equal(classroom.number, number);
await admin.write('/api/classrooms', { number: ` ${number.toLowerCase()} ` }, 409);
const changed = await admin.write(`/api/classrooms/${classroom.id}`, { number, name: 'Обновлённое название', floor: 0 }, 200, 'PUT');
assert.equal(changed.floor, 0);
const list = await admin.request(`/api/classrooms?search=${encodeURIComponent(number.toLowerCase())}&pageSize=1`, 200);
assert.equal(list.totalCount, 1);
assert.equal(list.items[0].id, classroom.id);
await admin.request('/api/classrooms', 400, 'POST', { number: 'NoCsrf' });
await admin.request(`/api/classrooms/${classroom.id}`, 400, 'PUT', { number: 'NoCsrf' });
console.log('PASS Caddy/API Admin create/read/update/search/pagination/409/CSRF/no-store');

const browserAccounts = {};
for (const [key, roles] of [['teacher', ['Teacher']], ['manager', ['Manager']], ['teacherManager', ['Teacher', 'Manager']]]) {
  const credential = await admin.write('/api/users', { userName: `fixture-${key}-${suffix}`, displayName: `Вымышленный ${key}`, roles }, 201);
  const browser = new Browser();
  await browser.login({ userName: credential.user.userName, password: credential.temporaryPassword });
  const required = await browser.request('/api/classrooms', 403);
  assert.equal(required.code, 'password_change_required');
  const password = randomBytes(24).toString('hex') + '!aA1';
  await browser.write('/api/auth/change-password', { currentPassword: credential.temporaryPassword, newPassword: password }, 204);
  const account = { userName: credential.user.userName, password };
  await browser.login(account);
  await browser.request('/api/classrooms', 200);
  await browser.request(`/api/classrooms/${classroom.id}`, 200);
  await browser.write('/api/classrooms', { number: 'Denied' }, 403);
  await browser.write(`/api/classrooms/${classroom.id}`, { number: 'Denied' }, 403, 'PUT');
  await browser.write('/api/auth/logout', undefined, 204);
  await browser.request('/api/classrooms', 401);
  browserAccounts[key] = account;
  console.log(`PASS ${roles.join('+')} read/POST+PUT 403/required-change/logout`);
}
await admin.write('/api/auth/logout', undefined, 204);
await admin.request('/api/classrooms', 401);
const output = join(dirname(credentialsPath), 'classrooms-browser-credentials.json');
await writeFile(output, JSON.stringify(browserAccounts), { mode: 0o600 });
console.log(`Browser role credentials (fixture only, 0600): ${output}`);
