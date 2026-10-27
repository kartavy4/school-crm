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
const createdTickets = {};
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
    createdTickets[key] = saved;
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
await admin.request('/api/tickets', 200);
await admin.request('/api/tickets/00000000-0000-0000-0000-000000000001', 404);
const openapi = await admin.request('/api/openapi/v1.json', 200);
assert.deepEqual(Object.keys(openapi.paths['/api/tickets']).sort(), ['get', 'post']);
for (const kind of ['status', 'priority', 'assignee']) assert.deepEqual(Object.keys(openapi.paths[`/api/tickets/{id}/${kind}`]), ['put']);
assert.ok(openapi.paths['/api/tickets/{id}'].get); assert.ok(openapi.paths['/api/tickets/assignees'].get);
const me = await admin.request('/api/auth/me', 200);
const candidates = await admin.request('/api/tickets/assignees', 200);
assert.ok(candidates.items.some(person => person.id === me.id));
assert.ok(candidates.items.every(person => Object.keys(person).sort().join(',') === 'displayName,id'));
const firstTeacher = new Browser(); await firstTeacher.login(accounts.teacher);
const secondTeacher = new Browser(); await secondTeacher.login(accounts.teacherManager);
const manager = new Browser(); await manager.login(accounts.manager);
await manager.request('/api/tickets', 403); await manager.request(`/api/tickets/${createdTickets.teacher.id}`, 403);
const own = await firstTeacher.request('/api/tickets?pageSize=100', 200);
assert.equal(own.totalCount, 7); assert.ok(own.items.every(item => item.author.id !== me.id));
await secondTeacher.request(`/api/tickets/${createdTickets.teacher.id}`, 404);
let current = await admin.request(`/api/tickets/${createdTickets.teacher.id}`, 200);
const original = structuredClone(current);
assert.equal(current.description, input.description.trim()); assert.ok(Number.isInteger(current.version) && current.version > 0);
for (const [kind, body] of [['status',{status:'InProgress'}], ['priority',{priority:'High'}], ['assignee',{assignedToId:me.id}]]) {
  await firstTeacher.write(`/api/tickets/${current.id}/${kind}`, {...body,version:current.version}, 403, 'PUT');
  await admin.request(`/api/tickets/${current.id}/${kind}`, 400, 'PUT', {...body,version:current.version});
  const before = current;
  current = await admin.write(`/api/tickets/${current.id}/${kind}`, {...body,version:current.version}, 200, 'PUT');
  assert.notEqual(current.version, before.version); assert.ok(current.updatedAt.endsWith('Z'));
  await admin.write(`/api/tickets/${current.id}/${kind}`, {...body,version:before.version}, 409, 'PUT');
  const noop = await admin.write(`/api/tickets/${current.id}/${kind}`, {...body,version:current.version}, 200, 'PUT');
  assert.deepEqual(noop,current);
}
assert.equal(current.assignee.id,me.id); assert.equal(current.status,'InProgress'); assert.equal(current.priority,'High');
assert.deepEqual(await firstTeacher.request(`/api/tickets/${current.id}`,200),current);
assert.equal(current.number,original.number); assert.equal(current.createdAt,original.createdAt); assert.equal(current.description,original.description);
const filtered = await admin.request(`/api/tickets?search=${encodeURIComponent(current.number.toLowerCase())}&status=InProgress&category=PrintersScanners&classroomId=${room.id}&pageSize=1`,200);
assert.equal(filtered.totalCount,1); assert.equal(filtered.items[0].id,current.id);
await admin.write(`/api/tickets/${current.id}/assignee`, {assignedToId:own.items[0].author.id,version:current.version},409,'PUT');
current = await admin.write(`/api/tickets/${current.id}/status`,{status:'Resolved',version:current.version},200,'PUT'); assert.ok(current.resolvedAt.endsWith('Z'));
const resolved = current.resolvedAt;
current = await admin.write(`/api/tickets/${current.id}/status`,{status:'Closed',version:current.version},200,'PUT'); assert.equal(current.resolvedAt,resolved); assert.ok(current.closedAt.endsWith('Z'));
current = await admin.write(`/api/tickets/${current.id}/status`,{status:'Waiting',version:current.version},200,'PUT'); assert.equal(current.resolvedAt,null); assert.equal(current.closedAt,null);
current = await admin.write(`/api/tickets/${current.id}/assignee`,{assignedToId:null,version:current.version},200,'PUT'); assert.equal(current.assignee,null);
// Stage 4.3: actor, append-only comments, typed history and ownership through real Caddy.
const activityPath = `/api/tickets/${current.id}`;
let history = await firstTeacher.request(`${activityPath}/history`,200);
assert.equal(history.totalCount,8); assert.equal(history.items.filter(h=>h.eventType==='Created').length,1);
assert.equal(history.items.filter(h=>h.eventType==='Closed').length,1);
assert.ok(history.items.filter(h=>h.eventType!=='Created').every(h=>h.actor.id===me.id));
assert.ok(history.items.some(h=>h.eventType==='AssigneeChanged' && h.newAssignee?.displayName===me.displayName));
current = await admin.write(`${activityPath}/status`,{status:'Closed',version:current.version},200,'PUT');
const beforeComments = structuredClone(current);
for (const kind of ['comments','history']) {
  await secondTeacher.request(`${activityPath}/${kind}`,404);
  await manager.request(`${activityPath}/${kind}`,403);
  await new Browser().request(`${activityPath}/${kind}`,401);
}
await secondTeacher.write(`${activityPath}/comments`,{text:'forbidden'},404);
await manager.write(`${activityPath}/comments`,{text:'forbidden'},403);
await admin.request(`${activityPath}/comments`,400,'POST',{text:'missing csrf'});
await admin.write(`${activityPath}/comments`,{text:'   '},400);
const reply = await admin.write(`${activityPath}/comments`,{text:'  Ответ IT <b>plain</b>\nВторая строка  ',authorId:own.items[0].author.id,createdAt:'2000-01-01T00:00:00Z'},201);
assert.equal(reply.author.id,me.id); assert.equal(reply.text,'Ответ IT <b>plain</b>\nВторая строка'); assert.ok(reply.createdAt.endsWith('Z'));
const answer = await firstTeacher.write(`${activityPath}/comments`,{text:'Ответ преподавателя'},201);
const comments = await admin.request(`${activityPath}/comments?pageSize=1`,200);
assert.equal(comments.totalCount,2); assert.equal(comments.items[0].id,answer.id);
assert.deepEqual(await admin.request(activityPath,200),beforeComments);
history = await firstTeacher.request(`${activityPath}/history`,200); assert.equal(history.totalCount,9);
assert.deepEqual(Object.keys(openapi.paths['/api/tickets/{id}/comments']).sort(),['get','post']);
assert.deepEqual(Object.keys(openapi.paths['/api/tickets/{id}/history']),['get']);
console.log('PASS Ticket comments/history/actor/Closed append/ownership/pagination/unchanged xmin/no-op event count/OpenAPI');
await firstTeacher.write('/api/auth/logout',undefined,204); await firstTeacher.request('/api/tickets',401);
await secondTeacher.write('/api/auth/logout',undefined,204); await manager.write('/api/auth/logout',undefined,204);
console.log('PASS Tickets list/detail/ownership/Admin processing/no-op/stale409/candidates/filter/timestamps/Teacher sees updates');
await writeFile(join(dirname(credentialsPath), 'tickets-browser-credentials.json'), JSON.stringify(accounts), { mode: 0o600 });
await writeFile(join(dirname(credentialsPath), 'tickets-browser-state.json'), JSON.stringify({ room, equipment, createdTickets }), { mode: 0o600 });
console.log('PASS Ticket HTTP RBAC/CSRF/validation/no-store/OpenAPI/Equipment DELETE409/view+processing/logout');
