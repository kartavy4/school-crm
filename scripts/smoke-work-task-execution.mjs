// Mutating Stage 5.2 smoke. Credentials and host are restricted to the disposable fixture.
import assert from 'node:assert/strict';
import { readFile, writeFile } from 'node:fs/promises';
import { basename, dirname, join } from 'node:path';
const base = new URL(process.env.SCHOOLCRM_URL ?? 'http://localhost:18080');
const credentialsPath = process.env.SCHOOLCRM_TEST_CREDENTIALS;
assert.ok(credentialsPath && basename(credentialsPath) === 'credentials.json' && basename(dirname(credentialsPath)).startsWith('schoolcrm-browser-'));
assert.ok(base.hostname === 'localhost' && Number(base.port) >= 1024 && base.port !== '8080');
const fixture = JSON.parse(await readFile(join(dirname(credentialsPath), 'work-tasks-credentials.json'), 'utf8'));
const primary = JSON.parse(await readFile(credentialsPath, 'utf8'));
class Browser {
  cookies = new Map();
  async request(path, expected = 200, method = 'GET', body, csrf) {
    const response = await fetch(new URL(path, base), { method, redirect: 'manual', signal: AbortSignal.timeout(10000),
      headers: { Cookie: [...this.cookies].map(([k,v]) => `${k}=${v}`).join('; '), ...(body === undefined ? {} : { 'Content-Type': 'application/json' }), ...(csrf ? { [csrf.headerName]: csrf.requestToken } : {}) },
      body: body === undefined ? undefined : JSON.stringify(body) });
    for (const value of response.headers.getSetCookie()) { const pair = value.split(';')[0]; const i = pair.indexOf('='); this.cookies.set(pair.slice(0,i), pair.slice(i+1)); }
    assert.equal(response.status, expected, `${method} ${path}`);
    if (path.startsWith('/api/work-tasks')) assert.equal(response.headers.get('cache-control'), 'no-store');
    return response.status === 204 ? undefined : response.json();
  }
  csrf() { return this.request('/api/auth/csrf'); }
  async login(account) { await this.request('/api/auth/login', 200, 'POST', account, await this.csrf()); }
  async write(path, body, expected = 200, method = 'PUT') { return this.request(path, expected, method, body, await this.csrf()); }
}
const browsers = {};
for (const [key, account] of Object.entries({ admin: primary, manager: fixture.accounts.manager, admin2: fixture.accounts.admin2, both: fixture.accounts.both, teacher: fixture.accounts.teacher })) {
  const browser = new Browser(); await browser.login(account); browsers[key] = browser;
}
const { admin, manager, admin2, both, teacher } = browsers;
const make = (title, overrides = {}) => manager.write('/api/work-tasks', { title, description: 'Вымышленные данные Stage 5.2', assignedToId: fixture.task.assignedTo.id, priority: 'High', dueDate: '2000-01-01', equipmentId: null, ...overrides }, 201, 'POST');
let task = await make('Выполнение поручения HTTP'); const path = `/api/work-tasks/${task.id}/status`;
assert.ok(task.isOverdue); assert.ok(task.version > 0);
await new Browser().request(path, 401, 'PUT', { status: 'Completed', version: task.version });
await manager.write(path, { status: 'Completed', version: task.version }, 403);
await teacher.write(path, { status: 'Completed', version: task.version }, 403);
await admin2.write(path, { status: 'Completed', version: task.version }, 404);
await both.write(path, { status: 'Completed', version: task.version }, 404);
await admin.request(path, 400, 'PUT', { status: 'Completed', version: task.version });
await admin.request(path, 400, 'PUT', { status: 'Completed', version: task.version }, { headerName: 'X-CSRF-TOKEN', requestToken: 'invalid' });
await admin.request(path, 400, 'PUT', { status: 'Completed', version: task.version }, await manager.csrf());
for (const status of ['cancelled', 'Cancelled', '0', null, '', 3]) await admin.write(path, { status, version: task.version }, 400);
await admin.write(path, { status: 'Completed', version: task.version, dueDate: '2099-01-01' }, 400);
assert.deepEqual(await admin.write(path, { status: 'New', version: task.version }), task);
for (const status of ['InProgress', 'Blocked', 'InProgress', 'Completed']) {
  const old = task; task = await admin.write(path, { status, version: old.version });
  assert.equal(task.status, status); assert.notEqual(task.version, old.version); assert.equal(task.dueDate, old.dueDate); assert.equal(task.priority, 'High');
  assert.equal(task.createdAt, old.createdAt); assert.ok(task.updatedAt); assert.deepEqual(await manager.request(`/api/work-tasks/${task.id}`), task);
  const stale = await admin.write(path, { status, version: old.version }, 409); assert.equal(stale.code, 'work_task_stale_version');
}
assert.ok(task.completedAt); assert.equal(task.completedAt, task.updatedAt); assert.equal(task.isOverdue, false);
assert.deepEqual(await admin.write(path, { status: 'Completed', version: task.version }), task);
const invalid = await admin.write(path, { status: 'InProgress', version: task.version }, 409); assert.equal(invalid.code, 'work_task_invalid_transition');
let self = await both.request(`/api/work-tasks/${fixture.self.id}`); self = await both.write(`/api/work-tasks/${self.id}/status`, { status: 'Completed', version: self.version }); assert.equal(self.status, 'Completed');
const overdue = await make('Просроченное поручение для браузера'); const upcoming = await make('Проверить принтер — браузер', { dueDate: '2099-11-04' });
for (const scope of ['created', 'assigned']) {
  const client = scope === 'created' ? manager : admin;
  const page = await client.request(`/api/work-tasks?scope=${scope}&priority=High&dueFrom=2000-01-01&dueTo=2000-01-01&overdueOnly=true&sort=urgency&pageSize=100`);
  assert.ok(page.items.some(t => t.id === overdue.id)); assert.ok(!page.items.some(t => t.id === task.id || t.id === upcoming.id)); assert.ok(page.items.every(t => t.isOverdue && t.priority === 'High'));
  const sorted = await client.request(`/api/work-tasks?scope=${scope}&sort=urgency&pageSize=100`);
  assert.ok(sorted.items.findIndex(t => t.id === overdue.id) < sorted.items.findIndex(t => t.id === upcoming.id));
  assert.ok(sorted.items.findIndex(t => t.id === upcoming.id) < sorted.items.findIndex(t => t.id === task.id));
}
for (const query of ['priority=normal', 'dueFrom=2026-02-30', 'dueFrom=2026-11-02&dueTo=2026-11-01', 'overdueOnly=yes', 'sort=bad']) await admin.request('/api/work-tasks?' + query, 400);
const openapi = await admin.request('/api/openapi/v1.json'); assert.ok(openapi.paths['/api/work-tasks/{id}/status'].put);
assert.deepEqual(Object.keys(openapi.components.schemas.ChangeWorkTaskStatusRequest.properties).sort(), ['status', 'version']);
await writeFile(join(dirname(credentialsPath), 'work-task-execution.json'), JSON.stringify({ task, overdue, upcoming }), { mode: 0o600 });
console.log('PASS Task execution: RBAC/ownership/CSRF/strict body/status matrix/xmin/no-op/stale409/CompletedAt/server overdue/combined filters/urgency/OpenAPI');
