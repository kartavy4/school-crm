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
// Search remains the existing GET, with server filters and literal wildcard semantics.
for (const search of ['ТЕСТОВЫЙ ПРИНТЕР', 'kyocera', 'p3150', '192.168.10.103', '00123', input.inventoryNumber]) {
  const page = await admin.request('/api/equipment?search=' + encodeURIComponent(search), 200);
  assert.equal(page.totalCount, 1); assert.equal(page.items[0].id, equipment.id);
  assert.equal(page.items[0].ipAddress, input.ipAddress); assert.equal(page.items[0].serialNumber, input.serialNumber);
}
const combined = `search=Kyocera&type=Printer&status=Active&classroomId=${classroom.id}&sortBy=name&sortDirection=desc&pageSize=1`;
assert.equal((await admin.request('/api/equipment?' + combined, 200)).items[0].id, equipment.id);
assert.equal((await admin.request('/api/equipment?withoutClassroom=true', 200)).totalCount, 0);
for (const search of ['%', '_', '\\', "' OR 1=1 --"])
  assert.equal((await admin.request('/api/equipment?search=' + encodeURIComponent(search), 200)).totalCount, 0);
for (const query of ['type=Unknown', 'status=Broken', 'classroomId=bad', 'withoutClassroom=bad',
  `classroomId=${classroom.id}&withoutClassroom=true`, 'sortBy=passwordHash', 'sortDirection=random']) {
  const problem = await admin.request('/api/equipment?' + query, 400); assert.ok(problem.errors);
}
console.log('PASS Equipment six-field search/Cyrillic/literal wildcards/combined filters/filtered count/sort/ValidationProblem');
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
assert.equal(operations.reduce((sum, [, methods]) => sum + Object.keys(methods).filter(m => ['get', 'post', 'put', 'delete', 'patch'].includes(m)).length, 0), 7);
assert.deepEqual(operations.find(([path]) => path.replace(/\/$/, '') === '/api/equipment')[1].get.parameters.map(p => p.name.toLowerCase()).sort(),
  ['page', 'pagesize', 'search', 'type', 'status', 'classroomid', 'withoutclassroom', 'sortby', 'sortdirection'].sort());
console.log('PASS Admin Equipment create/read/update Repair+Retired/pagination/classroom/validation/CSRF/no-store/OpenAPI');
const maintained = await admin.write('/api/equipment', { name: `История принтера ${suffix}`, type: 'Printer', status: 'Active' }, 201);
const historyPath = `/api/equipment/${maintained.id}/maintenance`;
const today = new Intl.DateTimeFormat('sv-SE').format(new Date());
const work = { performedOn: today, description: 'Замена картриджа\nТестовая печать <b>обычный текст</b>' };
assert.equal((await admin.request(historyPath, 200)).totalCount, 0);
await new Browser().request(historyPath, 401);
await admin.request(historyPath, 400, 'POST', work);
const current = await admin.request('/api/auth/me', 200);
await admin.write(historyPath, { performedOn: '2020-01-02', description: 'Ранее выполненная очистка' }, 201);
const added = await admin.write(historyPath, { ...work, createdByUserId: '00000000-0000-0000-0000-000000000001', createdAt: '2000-01-01T00:00:00Z' }, 201);
assert.equal(added.equipmentId, maintained.id); assert.equal(added.createdByDisplayName, current.displayName);
assert.equal(added.performedOn, today); assert.ok(added.createdAt.endsWith('Z'));
assert.deepEqual(await admin.request(`/api/equipment/${maintained.id}`, 200), maintained);
const history = await admin.request(historyPath + '?pageSize=1', 200);
assert.equal(history.totalCount, 2); assert.equal(history.items[0].id, added.id);
assert.equal((await admin.request(historyPath + '?page=2&pageSize=1', 200)).items[0].performedOn, '2020-01-02');
assert.equal((await admin.request(`/api/equipment/${equipment.id}/maintenance`, 200)).totalCount, 0);
for (const query of ['page=0', 'pageSize=101']) await admin.request(historyPath + '?' + query, 400);
await admin.write(historyPath, { ...work, description: ' ' }, 400);
await admin.write(historyPath, { ...work, performedOn: '2026-02-30' }, 400);
for (const method of ['PUT', 'PATCH', 'DELETE']) await admin.write(historyPath, work, 405, method);
const blocked = await admin.write(`/api/equipment/${maintained.id}`, undefined, 409, 'DELETE');
assert.equal(blocked.code, 'equipment_maintenance_exists');
await admin.write(`/api/equipment/${maintained.id}`, { name: maintained.name, type: 'Printer', status: 'Retired' }, 200, 'PUT');
assert.equal((await admin.request(historyPath, 200)).totalCount, 2);
await writeFile(join(dirname(credentialsPath), 'maintenance-browser-state.json'), JSON.stringify({ equipmentId: maintained.id, name: maintained.name, historyPath }), { mode: 0o600 });
console.log('PASS Maintenance append/read/date-only/server author/pagination/independent histories/CSRF/validation/append-only/DELETE409/Retired preserves history');
const browserAccounts = {};
for (const [key, roles] of [['teacher', ['Teacher']], ['manager', ['Manager']], ['teacherManager', ['Teacher', 'Manager']]]) {
  const credential = await admin.write('/api/users', { userName: `equipment-${key}-${suffix}`, displayName: `Вымышленный ${key}`, roles }, 201);
  const browser = new Browser();
  await browser.login({ userName: credential.user.userName, password: credential.temporaryPassword });
  const required = await browser.request('/api/equipment?search=Kyocera', 403);
  assert.equal(required.code, 'password_change_required');
  assert.equal((await browser.request(historyPath, 403)).code, 'password_change_required');
  await browser.write(historyPath, work, 403);
  const password = randomBytes(24).toString('hex') + '!aA1';
  await browser.write('/api/auth/change-password', { currentPassword: credential.temporaryPassword, newPassword: password }, 204);
  const account = { userName: credential.user.userName, password };
  await browser.login(account);
  await browser.request('/api/equipment?search=Kyocera&type=Printer&sortBy=name', 200); await browser.request(`/api/equipment/${equipment.id}`, 200);
  await browser.write('/api/equipment', input, 403);
  await browser.write(`/api/equipment/${equipment.id}`, input, 403, 'PUT');
  await browser.write(`/api/equipment/${equipment.id}`, undefined, 403, 'DELETE');
  assert.equal((await browser.request(historyPath, 200)).totalCount, 2);
  await browser.write(historyPath, work, 403);
  await browser.write('/api/auth/logout', undefined, 204);
  await browser.request('/api/equipment', 401);
  await browser.request(historyPath, 401);
  browserAccounts[key] = account;
  console.log(`PASS ${roles.join('+')} read/POST+PUT+DELETE403/required-change/logout`);
}
await admin.write(`/api/equipment/${equipment.id}`, undefined, 204, 'DELETE');
await admin.request(`/api/equipment/${equipment.id}`, 404);
assert.equal((await admin.request(`/api/classrooms/${classroom.id}`, 200)).id, classroom.id);
if (process.env.SCHOOLCRM_SEED_BROWSER === 'true') {
  for (let i = 0; i < 25; i++) await admin.write('/api/equipment', { ...input, name: `Устройство ${String(i).padStart(2, '0')}`,
    manufacturer: i === 0 ? 'Kyocera' : 'Fixture', model: i === 1 ? 'SwitchModel' : 'P3150dn',
    type: i === 1 ? 'Switch' : i === 2 ? 'Computer' : 'Printer', status: i % 3 === 0 ? 'Active' : 'Reserve',
    ipAddress: i === 0 ? '192.0.2.103' : null, serialNumber: `000${i}`, inventoryNumber: `INV-00${i}`,
    classroomId: i % 2 === 0 ? classroom.id : null }, 201);
  const first = await admin.request('/api/equipment?sortBy=name&pageSize=20', 200);
  const next = await admin.request('/api/equipment?sortBy=name&pageSize=20&page=2', 200);
  assert.equal(first.totalCount, 25); assert.equal(next.items.length, 5);
  assert.equal(new Set([...first.items, ...next.items].map(item => item.id)).size, 25);
  console.log('PASS 25 fictional browser records/server pages without duplicates');
}
await admin.write('/api/auth/logout', undefined, 204); await admin.request('/api/equipment', 401);
const output = join(dirname(credentialsPath), 'equipment-browser-credentials.json');
await writeFile(output, JSON.stringify(browserAccounts), { mode: 0o600 });
console.log('PASS DELETE 204/detail404/classroom preserved/logout');
console.log(`Browser role credentials (fixture only, 0600): ${output}`);
