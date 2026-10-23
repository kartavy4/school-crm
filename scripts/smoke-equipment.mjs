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
    if (path.startsWith('/api/classrooms') || path.startsWith('/api/equipment')) assert.equal(response.headers.get('cache-control'), 'no-store');
    return response.status === 204 ? null : response.json();
  }
  csrf() { return this.request('/api/auth/csrf', 200); }
  async login(account) { await this.request('/api/auth/login', 200, 'POST', account, await this.csrf()); }
  async write(path, body, expected = 200, method = 'POST') { return this.request(path, expected, method, body, await this.csrf()); }
}

const admin = new Browser();
await admin.login(credentials);
const suffix = randomBytes(4).toString('hex');
const classroom = await admin.write('/api/classrooms', { number: `EQ-${suffix}`, name: 'Тестовый кабинет 207' }, 201);
const input = { name: `Тестовый принтер ${suffix}`, manufacturer: 'Kyocera', model: 'P3150dn', type: 'Printer',
  serialNumber: '00123', inventoryNumber: `ИНВ-${suffix}`, ipAddress: '192.168.10.103', macAddress: '00-11-22-aa-bb-cc',
  classroomId: classroom.id, locationDescription: 'У окна', status: 'Active', notes: '<b>Обычный текст</b>\nВторая строка' };
const equipment = await admin.write('/api/equipment', input, 201);
assert.equal(equipment.macAddress, '00:11:22:AA:BB:CC');
assert.equal(equipment.classroomNumber, classroom.number);
assert.equal((await admin.request(`/api/equipment/${equipment.id}`, 200)).id, equipment.id);
assert.ok((await admin.request('/api/equipment?pageSize=1', 200)).totalCount >= 1);
for (const status of ['Repair', 'Retired']) {
  const changed = await admin.write(`/api/equipment/${equipment.id}`, { ...input, status }, 200, 'PUT');
  assert.equal(changed.status, status);
}
for (const method of ['POST', 'PUT', 'DELETE']) {
  await admin.request(method === 'POST' ? '/api/equipment' : `/api/equipment/${equipment.id}`, 400, method, method === 'DELETE' ? undefined : input);
}
await admin.write('/api/equipment', { ...input, classroomId: '00000000-0000-0000-0000-000000000001' }, 400);
await admin.write('/api/equipment', { ...input, type: 'Unknown' }, 400);
await admin.write('/api/equipment', { ...input, status: 'Online' }, 400);
const openapi = await admin.request('/api/openapi/v1.json', 200);
const operations = Object.entries(openapi.paths).filter(([path]) => path.startsWith('/api/equipment'));
assert.equal(operations.reduce((sum, [, methods]) => sum + Object.keys(methods).filter(m => ['get', 'post', 'put', 'delete'].includes(m)).length, 0), 5);
console.log('PASS Admin Equipment create/read/update Repair+Retired/pagination/classroom/validation/CSRF/no-store/OpenAPI');
const browserAccounts = {};
for (const [key, roles] of [['teacher', ['Teacher']], ['manager', ['Manager']], ['teacherManager', ['Teacher', 'Manager']]]) {
  const credential = await admin.write('/api/users', { userName: `equipment-${key}-${suffix}`, displayName: `Вымышленный ${key}`, roles }, 201);
  const browser = new Browser();
  await browser.login({ userName: credential.user.userName, password: credential.temporaryPassword });
  const required = await browser.request('/api/equipment', 403);
  assert.equal(required.code, 'password_change_required');
  const password = randomBytes(24).toString('hex') + '!aA1';
  await browser.write('/api/auth/change-password', { currentPassword: credential.temporaryPassword, newPassword: password }, 204);
  const account = { userName: credential.user.userName, password };
  await browser.login(account);
  await browser.request('/api/equipment', 200); await browser.request(`/api/equipment/${equipment.id}`, 200);
  await browser.write('/api/equipment', input, 403);
  await browser.write(`/api/equipment/${equipment.id}`, input, 403, 'PUT');
  await browser.write(`/api/equipment/${equipment.id}`, undefined, 403, 'DELETE');
  await browser.write('/api/auth/logout', undefined, 204);
  await browser.request('/api/equipment', 401);
  browserAccounts[key] = account;
  console.log(`PASS ${roles.join('+')} read/POST+PUT+DELETE403/required-change/logout`);
}
await admin.write(`/api/equipment/${equipment.id}`, undefined, 204, 'DELETE');
await admin.request(`/api/equipment/${equipment.id}`, 404);
assert.equal((await admin.request(`/api/classrooms/${classroom.id}`, 200)).id, classroom.id);
await admin.write('/api/auth/logout', undefined, 204); await admin.request('/api/equipment', 401);
const output = join(dirname(credentialsPath), 'equipment-browser-credentials.json');
await writeFile(output, JSON.stringify(browserAccounts), { mode: 0o600 });
console.log('PASS DELETE 204/detail404/classroom preserved/logout');
console.log(`Browser role credentials (fixture only, 0600): ${output}`);
