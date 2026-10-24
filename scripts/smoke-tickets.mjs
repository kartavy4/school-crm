// Mutating HTTP smoke: only the disposable auth-browser-environment fixture, with fictional data.
import assert from 'node:assert/strict';
import { readFile, writeFile } from 'node:fs/promises';
import { basename, dirname, join } from 'node:path';
import { randomBytes } from 'node:crypto';

const base = new URL(process.env.SCHOOLCRM_URL ?? 'http://localhost:18080');
const credentialsPath = process.env.SCHOOLCRM_TEST_CREDENTIALS;
assert.ok(credentialsPath && basename(credentialsPath) === 'credentials.json' &&
  basename(dirname(credentialsPath)).startsWith('schoolcrm-browser-'), 'Use disposable browser fixture credentials');
assert.ok(base.hostname === 'localhost' && Number(base.port) >= 1024 && base.port !== '8080', 'Only the disposable localhost fixture is allowed');
const credentials = JSON.parse(await readFile(credentialsPath, 'utf8'));
class Browser {
  cookies = new Map();
  async request(path, expected, method = 'GET', body, token) {
    const response = await fetch(new URL(path, base), { method, redirect: 'manual', signal: AbortSignal.timeout(10000),
      headers: { Cookie: [...this.cookies].map(([key, value]) => `${key}=${value}`).join('; '),
        ...(body === undefined ? {} : { 'Content-Type': 'application/json' }), ...(token ? { [token.headerName]: token.requestToken } : {}) },
      body: body === undefined ? undefined : JSON.stringify(body) });
    for (const cookie of response.headers.getSetCookie()) {
      const pair = cookie.split(';')[0]; const index = pair.indexOf('='); this.cookies.set(pair.slice(0, index), pair.slice(index + 1));
    }
    assert.equal(response.status, expected, `${method} ${path}`);
    if (path.startsWith('/api/tickets')) assert.equal(response.headers.get('cache-control'), 'no-store');
    if (path.startsWith('/api/tickets')) assert.equal(response.headers.get('location'), null);
    return response.status === 204 ? null : response.json();
  }
  csrf() { return this.request('/api/auth/csrf', 200); }
  async login(account) { return this.request('/api/auth/login', 200, 'POST', account, await this.csrf()); }
  async write(path, body, expected = 200, method = 'POST') { return this.request(path, expected, method, body, await this.csrf()); }
}
const admin = new Browser(); await admin.login(credentials);
const suffix = randomBytes(4).toString('hex');
const room = await admin.write('/api/classrooms', { number: `TK-${suffix}` }, 201);
const equipment = await admin.write('/api/equipment', { name: `Принтер заявки ${suffix}`, type: 'Printer', status: 'Active',
  model: 'P3150dn', ipAddress: '192.0.2.207', inventoryNumber: `TK-${suffix}`, classroomId: room.id }, 201);
const input = { title: ' Не работает принтер ', description: ' Ошибка печати\nПроверка <b>text</b> ', category: 'PrintersScanners', classroomId: null, equipmentId: null };
await new Browser().request('/api/tickets', 401, 'POST', input);
await admin.request('/api/tickets', 400, 'POST', input);
await admin.write('/api/tickets', { ...input, category: 'Unknown' }, 400);
for (const [field, value] of [['title', ' '], ['description', ' '], ['classroomId', 'bad'], ['equipmentId', 'bad']])
  await admin.write('/api/tickets', { ...input, [field]: value }, 400);
const accounts = {};
for (const [key, roles] of [['teacher', ['Teacher']], ['manager', ['Manager']], ['teacherManager', ['Teacher', 'Manager']]]) {
  const created = await admin.write('/api/users', { userName: `ticket-${key}-${suffix}`, displayName: `Вымышленный ${key}`, roles }, 201);
  const browser = new Browser(); await browser.login({ userName: created.user.userName, password: created.temporaryPassword });
  assert.equal((await browser.write('/api/tickets', input, 403)).code, 'password_change_required');
  const password = randomBytes(24).toString('hex') + '!aA1';
  await browser.write('/api/auth/change-password', { currentPassword: created.temporaryPassword, newPassword: password }, 204);
  accounts[key] = { userName: created.user.userName, password };
  await browser.login(accounts[key]);
  if (!roles.includes('Teacher')) await browser.write('/api/tickets', input, 403);
  else {
    const saved = await browser.write('/api/tickets', { ...input, classroomId: room.id, equipmentId: equipment.id,
      number: 'spoof', createdById: created.user.id, priority: 'Critical', status: 'Closed', assignedToId: created.user.id }, 201);
    assert.match(saved.number, /^IT-[0-9]{6,19}$/); assert.equal(saved.title, input.title.trim()); assert.equal(saved.description, input.description.trim());
    assert.equal(saved.status, 'New'); assert.equal(saved.priority, 'Normal'); assert.equal(saved.classroomNumber, room.number);
    assert.equal(saved.equipmentName, equipment.name); assert.ok(saved.createdAt.endsWith('Z'));
    assert.equal('createdById' in saved, false); assert.equal('passwordHash' in saved, false);
    const token = await browser.csrf();
    const concurrent = await Promise.all(Array.from({ length: 6 }, (_, i) => browser.request('/api/tickets', 201, 'POST', { ...input, title: `Параллельная ${i}` }, token)));
    assert.equal(new Set([saved.number, ...concurrent.map(ticket => ticket.number)]).size, 7);
    assert.equal(new Set(concurrent.map(ticket => ticket.id)).size, 6);
    console.log(`PASS ${roles.join('+')} creation/optional links/server defaults/6 parallel unique numbers`);
  }
  await browser.write('/api/auth/logout', undefined, 204); await browser.write('/api/tickets', input, 401);
}
await admin.write(`/api/equipment/${equipment.id}`, undefined, 409, 'DELETE');
assert.deepEqual(await admin.request(`/api/equipment/${equipment.id}`, 200), equipment);
await admin.request('/api/tickets', 405);
await admin.request('/api/tickets/00000000-0000-0000-0000-000000000001', 404);
const openapi = await admin.request('/api/openapi/v1.json', 200);
assert.deepEqual(Object.keys(openapi.paths).filter(path => path.startsWith('/api/tickets')), ['/api/tickets']);
assert.deepEqual(Object.keys(openapi.paths['/api/tickets']), ['post']);
await writeFile(join(dirname(credentialsPath), 'tickets-browser-credentials.json'), JSON.stringify(accounts), { mode: 0o600 });
await writeFile(join(dirname(credentialsPath), 'tickets-browser-state.json'), JSON.stringify({ room, equipment }), { mode: 0o600 });
console.log('PASS Ticket HTTP RBAC/CSRF/validation/no-store/OpenAPI/Equipment DELETE409/no read API/logout');
