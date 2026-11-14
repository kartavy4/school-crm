// Mutating Stage 5.3 HTTP smoke: manager control, comments and history of an assignment.
// Only the disposable auth-browser-environment fixture is used, with fictional records.
// The URL and the credential file are validated before any read of the file and before any request.
import assert from 'node:assert/strict';
import { readFile, writeFile } from 'node:fs/promises';
import { basename, dirname, join } from 'node:path';

const base = new URL(process.env.SCHOOLCRM_URL ?? 'http://localhost:18080');
const port = Number(base.port);
assert.ok(base.protocol === 'http:', 'Only the plain disposable localhost fixture is allowed');
assert.ok(base.hostname === 'localhost', 'Only localhost is allowed');
assert.ok(base.username === '' && base.password === '', 'Credentials in the URL are not allowed');
assert.ok(base.search === '' && base.hash === '', 'Query or fragment in the URL is not allowed');
assert.ok(base.pathname === '/', 'A path prefix in the URL is not allowed');
assert.ok(Number.isInteger(port) && port >= 18080 && port <= 65535 && port !== 8080, 'Only a disposable port 18080..65535 is allowed');
const credentialsPath = process.env.SCHOOLCRM_TEST_CREDENTIALS;
assert.ok(credentialsPath && basename(credentialsPath) === 'credentials.json' &&
  basename(dirname(credentialsPath)).startsWith('schoolcrm-browser-'), 'Use disposable browser fixture credentials');

const fixture = JSON.parse(await readFile(join(dirname(credentialsPath), 'work-tasks-credentials.json'), 'utf8'));
const primary = JSON.parse(await readFile(credentialsPath, 'utf8'));

class Browser {
  cookies = new Map();
  async request(path, expected = 200, method = 'GET', body, csrf) {
    const response = await fetch(new URL(path, base), { method, redirect: 'manual', signal: AbortSignal.timeout(10000),
      headers: { Cookie: [...this.cookies].map(([k, v]) => `${k}=${v}`).join('; '),
        ...(body === undefined ? {} : { 'Content-Type': 'application/json' }),
        ...(csrf ? { [csrf.headerName]: csrf.requestToken } : {}) },
      body: body === undefined ? undefined : JSON.stringify(body) });
    for (const value of response.headers.getSetCookie()) { const pair = value.split(';')[0]; const i = pair.indexOf('='); this.cookies.set(pair.slice(0, i), pair.slice(i + 1)); }
    if (response.status === 429) throw new Error(`${method} ${path}: 429. Автоматический повтор не выполняется. Разделите auth-heavy серию на минутные окна и запустите сценарий вручную.`);
    assert.equal(response.status, expected, `${method} ${path}`);
    if (path.startsWith('/api/work-tasks')) assert.equal(response.headers.get('cache-control'), 'no-store', `no-store ${method} ${path}`);
    return response.status === 204 ? undefined : response.json();
  }
  csrf() { return this.request('/api/auth/csrf'); }
  async login(account) { await this.request('/api/auth/login', 200, 'POST', account, await this.csrf()); }
  async write(path, body, expected = 200, method = 'PUT') { return this.request(path, expected, method, body, await this.csrf()); }
}

const browsers = {};
for (const [key, account] of Object.entries({ admin: primary, manager: fixture.accounts.manager, manager2: fixture.accounts.manager2,
  admin2: fixture.accounts.admin2, both: fixture.accounts.both, teacher: fixture.accounts.teacher })) {
  const browser = new Browser(); await browser.login(account); browsers[key] = browser;
}
const { admin, manager, manager2, admin2, both, teacher } = browsers;
const people = fixture.people;

// The assignment of the scenario: a Manager owns it and an active Admin executes it.
const created = await manager.write('/api/work-tasks', { title: 'Контроль руководителя HTTP', description: 'Вымышленные данные Stage 5.3',
  assignedToId: people.admin2.id, priority: 'High', dueDate: '2026-12-01', equipmentId: null }, 201, 'POST');
let task = created;
assert.equal(task.status, 'New'); assert.equal(task.priority, 'High'); assert.equal(task.dueDate, '2026-12-01');
assert.equal(task.createdBy.id, people.manager.id); assert.equal(task.assignedTo.id, people.admin2.id);
assert.ok(task.version > 0); assert.equal(task.updatedAt, null); assert.equal(task.completedAt, null);
const managementPath = `/api/work-tasks/${task.id}/management`;
const cancelPath = `/api/work-tasks/${task.id}/cancel`;
const commentsPath = `/api/work-tasks/${task.id}/comments`;
const historyPath = `/api/work-tasks/${task.id}/history`;
const statusPath = `/api/work-tasks/${task.id}/status`;
const management = { priority: 'Critical', dueDate: '2026-12-20', assignedToId: people.admin2.id, version: task.version };

// Anonymous access never reaches the assignment.
for (const path of [`/api/work-tasks/${task.id}`, commentsPath, historyPath]) await new Browser().request(path, 401);
await new Browser().request(managementPath, 401, 'PUT', management);
await new Browser().request(cancelPath, 401, 'POST', { version: task.version });
await new Browser().request(commentsPath, 401, 'POST', { text: 'Анонимный комментарий' });

// Ownership and roles of the manager scope.
await manager2.write(managementPath, management, 404);        // a foreign Manager does not own the assignment
await admin2.write(managementPath, management, 403);         // an Admin alone has no manager scope
await both.write(managementPath, management, 404);           // a Manager+Admin still does not own it
await teacher.write(managementPath, management, 403);
await manager2.write(cancelPath, { version: task.version }, 404, 'POST');
await admin2.write(cancelPath, { version: task.version }, 403, 'POST');
await both.write(cancelPath, { version: task.version }, 404, 'POST');
await manager2.request(commentsPath, 404);
await manager2.request(historyPath, 404);
await both.request(commentsPath, 404);
await both.request(historyPath, 404);
await admin2.request(commentsPath, 200);                    // the assigned Admin reads the comments
await admin2.request(historyPath, 200);

// The manager request accepts exactly priority, deadline, assignee and the expected version.
for (const extra of [{ title: 'Лишнее поле' }, { status: 'Completed' }, { completedAt: '2020-01-01' },
  { createdAt: '2020-01-01' }, { updatedAt: '2020-01-01' }, { createdById: people.manager.id }])
  await manager.write(managementPath, { ...management, ...extra }, 400);
for (const version of [0, '1', 4294967296, null]) await manager.write(managementPath, { ...management, version }, 400);
await manager.write(managementPath, { priority: 'Critical', dueDate: '2026-12-20', assignedToId: people.admin2.id }, 400);
await manager.write(managementPath, { ...management, priority: 'critical' }, 400);
await manager.write(managementPath, { ...management, dueDate: '2026-02-30' }, 400);
await manager.write(managementPath, { ...management, assignedToId: '00000000-0000-0000-0000-000000000000' }, 400);

// The cancellation request accepts exactly the expected version.
for (const extra of [{ status: 'Cancelled' }, { priority: 'Critical' }, { reason: 'Лишнее поле' }])
  await manager.write(cancelPath, { version: task.version, ...extra }, 400, 'POST');
for (const version of [0, '1', 4294967296, null]) await manager.write(cancelPath, { version }, 400, 'POST');
await manager.write(cancelPath, {}, 400, 'POST');

// The comment request accepts exactly the text.
for (const extra of [{ authorId: people.manager.id }, { createdAt: '2020-01-01' }, { taskId: task.id }])
  await manager.write(commentsPath, { text: 'Текст', ...extra }, 400, 'POST');
for (const text of ['', '   ', 'я'.repeat(4001), 'текст' + String.fromCharCode(7)]) await manager.write(commentsPath, { text }, 400, 'POST');

// A missing, an invalid and a foreign CSRF token are rejected by every write of the assignment.
const historyBefore = (await manager.request(historyPath + '?pageSize=100')).totalCount;
for (const csrf of [undefined, { headerName: 'X-CSRF-TOKEN', requestToken: 'invalid' }, await manager2.csrf()]) {
  await manager.request(managementPath, 400, 'PUT', management, csrf);
  await manager.request(cancelPath, 400, 'POST', { version: task.version }, csrf);
  await manager.request(commentsPath, 400, 'POST', { text: 'Комментарий' }, csrf);
}
const afterRejected = await manager.request(`/api/work-tasks/${task.id}`);
assert.equal(afterRejected.version, task.version); assert.equal(afterRejected.priority, 'High');
assert.equal((await manager.request(historyPath + '?pageSize=100')).totalCount, historyBefore);
assert.equal((await manager.request(commentsPath)).totalCount, 0);

// The happy path of the manager control changes all three fields and records one typed event per field.
task = await manager.write(managementPath, { priority: 'Critical', dueDate: '2026-12-20', assignedToId: people.both.id, version: task.version });
assert.equal(task.priority, 'Critical'); assert.equal(task.dueDate, '2026-12-20'); assert.equal(task.assignedTo.id, people.both.id);
assert.notEqual(task.version, afterRejected.version); assert.ok(task.updatedAt); assert.equal(task.createdAt, created.createdAt);
assert.equal(task.status, 'New'); assert.equal(task.completedAt, null);
const events = (await manager.request(historyPath + '?pageSize=100')).items;
assert.equal(events.length, 4);
const creation = events.find(e => e.eventType === 'Created');
assert.ok(creation); assert.equal(creation.actor.id, people.manager.id);
const priorityEvent = events.find(e => e.eventType === 'PriorityChanged');
assert.ok(priorityEvent); assert.equal(priorityEvent.oldPriority, 'High'); assert.equal(priorityEvent.newPriority, 'Critical');
assert.equal(priorityEvent.actor.id, people.manager.id); assert.equal(priorityEvent.createdAt, task.updatedAt);
const dueDateEvent = events.find(e => e.eventType === 'DueDateChanged');
assert.ok(dueDateEvent); assert.equal(dueDateEvent.oldDueDate, '2026-12-01'); assert.equal(dueDateEvent.newDueDate, '2026-12-20');
assert.equal(dueDateEvent.actor.id, people.manager.id); assert.equal(dueDateEvent.createdAt, task.updatedAt);
const assigneeEvent = events.find(e => e.eventType === 'AssigneeChanged');
assert.ok(assigneeEvent); assert.equal(assigneeEvent.oldAssignee.id, people.admin2.id); assert.equal(assigneeEvent.newAssignee.id, people.both.id);
assert.equal(assigneeEvent.actor.id, people.manager.id); assert.equal(assigneeEvent.createdAt, task.updatedAt);

// The repeated identical request is a real no-op: no version, no timestamp and no event.
const noop = await manager.write(managementPath, { priority: task.priority, dueDate: task.dueDate, assignedToId: task.assignedTo.id, version: task.version });
assert.equal(noop.version, task.version); assert.equal(noop.updatedAt, task.updatedAt); assert.equal(noop.priority, 'Critical');
assert.equal((await manager.request(historyPath + '?pageSize=100')).totalCount, 4);

// A stale version is rejected without any write and without any event.
const stale = await manager.write(managementPath, { priority: 'Low', dueDate: '2026-12-25', assignedToId: people.both.id, version: task.version + 5 }, 409);
assert.equal(stale.code, 'work_task_stale_version');
const afterStale = await manager.request(`/api/work-tasks/${task.id}`);
assert.equal(afterStale.version, task.version); assert.equal(afterStale.priority, 'Critical'); assert.equal(afterStale.updatedAt, task.updatedAt);
assert.equal((await manager.request(historyPath + '?pageSize=100')).totalCount, 4);

// Comments of the manager and of the assigned Admin, with the server author and time.
const comment = await manager.write(commentsPath, { text: 'Комментарий руководителя' }, 201, 'POST');
assert.equal(comment.text, 'Комментарий руководителя'); assert.equal(comment.author.id, people.manager.id); assert.ok(comment.createdAt);
const reply = await both.write(commentsPath, { text: 'Ответ исполнителя' }, 201, 'POST');
assert.equal(reply.text, 'Ответ исполнителя'); assert.equal(reply.author.id, people.both.id); assert.ok(reply.createdAt);
const commentPage = await manager.request(commentsPath);
assert.equal(commentPage.page, 1); assert.equal(commentPage.pageSize, 20); assert.equal(commentPage.totalCount, 2);
assert.equal(commentPage.items[0].text, 'Ответ исполнителя'); assert.equal(commentPage.items[1].text, 'Комментарий руководителя');
const afterComment = await manager.request(`/api/work-tasks/${task.id}`);
assert.equal(afterComment.version, task.version); assert.equal(afterComment.updatedAt, task.updatedAt);

// Server pagination of the comments and of the history.
const secondPage = await manager.request(commentsPath + '?page=2&pageSize=1');
assert.equal(secondPage.page, 2); assert.equal(secondPage.pageSize, 1); assert.equal(secondPage.totalCount, 2);
assert.equal(secondPage.items.length, 1); assert.equal(secondPage.items[0].text, 'Комментарий руководителя');
for (const query of ['page=0', 'pageSize=0', 'pageSize=101', 'page=1000001']) {
  await manager.request(commentsPath + '?' + query, 400);
  await manager.request(historyPath + '?' + query, 400);
}
const historyPage = await manager.request(historyPath);
assert.equal(historyPage.page, 1); assert.equal(historyPage.pageSize, 20); assert.equal(historyPage.totalCount, 4);

// The previous assignee loses every access, the new assignee receives it.
await admin2.request(`/api/work-tasks/${task.id}`, 404);
await admin2.request(commentsPath, 404);
await admin2.request(historyPath, 404);
await admin2.write(commentsPath, { text: 'Поздний комментарий' }, 404, 'POST');
assert.equal((await both.request(`/api/work-tasks/${task.id}`)).id, task.id);
assert.equal((await both.request(commentsPath)).totalCount, 2);
assert.equal((await both.request(historyPath)).totalCount, 4);

// The completion of the assigned Admin records exactly one event.
const completed = await both.write(statusPath, { status: 'Completed', version: task.version });
assert.equal(completed.status, 'Completed'); assert.ok(completed.completedAt); assert.equal(completed.completedAt, completed.updatedAt);
assert.notEqual(completed.version, task.version);
const completionEvents = (await manager.request(historyPath + '?pageSize=100')).items.filter(e => e.eventType === 'Completed');
assert.equal(completionEvents.length, 1);
assert.equal(completionEvents[0].oldStatus, 'New'); assert.equal(completionEvents[0].newStatus, 'Completed');
assert.equal(completionEvents[0].actor.id, people.both.id);

// A completed assignment cannot be cancelled and keeps its completion date.
const refused = await manager.write(cancelPath, { version: completed.version }, 409, 'POST');
assert.equal(refused.code, 'work_task_invalid_transition');
const terminalComment = await manager.write(commentsPath, { text: 'Комментарий к выполненному поручению' }, 201, 'POST');
assert.equal(terminalComment.author.id, people.manager.id);
const terminal = await manager.write(managementPath, { priority: 'Low', dueDate: '2026-12-25', assignedToId: people.both.id, version: completed.version });
assert.equal(terminal.status, 'Completed'); assert.equal(terminal.completedAt, completed.completedAt);
assert.equal(terminal.priority, 'Low'); assert.notEqual(terminal.version, completed.version);

// The cancellation of an active assignment records one event and moves the version.
const active = await manager.write('/api/work-tasks', { title: 'Отменяемое поручение HTTP', description: 'Вымышленные данные Stage 5.3',
  assignedToId: people.both.id, priority: 'Normal', dueDate: '2026-12-05', equipmentId: null }, 201, 'POST');
const cancelled = await manager.write(`/api/work-tasks/${active.id}/cancel`, { version: active.version }, 200, 'POST');
assert.equal(cancelled.status, 'Cancelled'); assert.equal(cancelled.completedAt, null);
assert.notEqual(cancelled.version, active.version); assert.ok(cancelled.updatedAt);
const cancelEvents = (await manager.request(`/api/work-tasks/${active.id}/history?pageSize=100`)).items.filter(e => e.eventType === 'Cancelled');
assert.equal(cancelEvents.length, 1);
assert.equal(cancelEvents[0].oldStatus, 'New'); assert.equal(cancelEvents[0].newStatus, 'Cancelled');
assert.equal(cancelEvents[0].actor.id, people.manager.id);
// A repeated cancellation with the actual version is a confirmed no-op, a stale one is rejected.
const again = await manager.write(`/api/work-tasks/${active.id}/cancel`, { version: cancelled.version }, 200, 'POST');
assert.equal(again.version, cancelled.version); assert.equal(again.updatedAt, cancelled.updatedAt);
assert.equal((await manager.request(`/api/work-tasks/${active.id}/history?pageSize=100`)).items.filter(e => e.eventType === 'Cancelled').length, 1);
const staleCancel = await manager.write(`/api/work-tasks/${active.id}/cancel`, { version: cancelled.version + 5 }, 409, 'POST');
assert.equal(staleCancel.code, 'work_task_stale_version');

// The new Stage 5.3 operations and their request allowlists are documented.
const openapi = await admin.request('/api/openapi/v1.json');
for (const [path, method] of [['/api/work-tasks/{id}/management', 'put'], ['/api/work-tasks/{id}/cancel', 'post'],
  ['/api/work-tasks/{id}/comments', 'get'], ['/api/work-tasks/{id}/comments', 'post'], ['/api/work-tasks/{id}/history', 'get']])
  assert.ok(openapi.paths[path]?.[method], `OpenAPI ${method.toUpperCase()} ${path}`);
assert.deepEqual(Object.keys(openapi.components.schemas.ManageWorkTaskRequest.properties).sort(), ['assignedToId', 'dueDate', 'priority', 'version']);
assert.deepEqual(Object.keys(openapi.components.schemas.CancelWorkTaskRequest.properties).sort(), ['version']);
assert.deepEqual(Object.keys(openapi.components.schemas.CreateTaskCommentRequest.properties).sort(), ['text']);

await writeFile(join(dirname(credentialsPath), 'work-task-control.json'), JSON.stringify({ task: terminal, active, cancelled }), { mode: 0o600 });
console.log('PASS Task control: manager priority/deadline/active-Admin reassignment; ownership 404/403; strict body of management/cancel/comment; CSRF missing/bad/foreign; typed history events; no-op and stale 409 without writes; comments of manager and Admin; pagination; reassignment revokes the previous assignee; completion and terminal state; cancellation; OpenAPI 5 operations; no-store');
