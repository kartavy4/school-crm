// Role smoke for the dashboard panels: only the disposable auth-browser-environment fixture, with fictional data.
import assert from 'node:assert/strict';
import { readFile } from 'node:fs/promises';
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
    if (path.startsWith('/api/dashboard')) assert.equal(response.headers.get('cache-control'), 'no-store');
    return response.status === 204 ? null : response.json();
  }
  csrf() { return this.request('/api/auth/csrf', 200); }
  async login(account) { return this.request('/api/auth/login', 200, 'POST', account, await this.csrf()); }
  async write(path, body, expected = 200, method = 'POST') { return this.request(path, expected, method, body, await this.csrf()); }
}

const suffix = randomBytes(4).toString('hex');
// The bootstrap identity of the fixture holds the Admin and the Teacher role.
const admin = new Browser();
await admin.login(credentials);
const me = await admin.request('/api/auth/me', 200);

// Anonymous access is closed.
for (const path of ['/api/dashboard/admin', '/api/dashboard/manager', '/api/dashboard/teacher',
  '/api/dashboard/admin/work', '/api/dashboard/admin/history']) {
  await new Browser().request(path, 401);
}

// Fictional staff with the roles of the panels. The Users API grants only Teacher and Manager.
const accounts = {};
for (const [key, roles] of [['manager', ['Manager']], ['teacher', ['Teacher']], ['managerTeacher', ['Manager', 'Teacher']]]) {
  const created = await admin.write('/api/users', { userName: `dash-${key}-${suffix}`, displayName: `Вымышленный ${key}`, roles }, 201);
  const browser = new Browser();
  await browser.login({ userName: created.user.userName, password: created.temporaryPassword });
  assert.equal((await browser.request('/api/dashboard/teacher', 403)).code, 'password_change_required');
  const password = randomBytes(24).toString('hex') + '!aA1';
  await browser.write('/api/auth/change-password', { currentPassword: created.temporaryPassword, newPassword: password }, 204);
  accounts[key] = { userName: created.user.userName, password, browser };
  await browser.login(accounts[key]);
}
// The fixture provides two extra administrative identities in the disposable database.
const adminAccounts = JSON.parse(await readFile(join(dirname(credentialsPath), 'work-task-admins.json'), 'utf8'));
const admin2 = new Browser(); await admin2.login(adminAccounts.admin2);
const both = new Browser(); await both.login(adminAccounts.both);
const manager = accounts.manager.browser;
const teacher = accounts.teacher.browser;
const managerTeacher = accounts.managerTeacher.browser;

// A request of the fictional teacher and an assignment of the fictional manager.
const ticket = await teacher.write('/api/tickets', { title: 'Проверка панели', description: 'Вымышленная заявка', category: 'Other' }, 201);
const task = await manager.write('/api/work-tasks', { title: 'Проверка панели', description: 'Вымышленное поручение',
  assignedToId: me.id, priority: 'Critical', dueDate: '2026-11-04', equipmentId: null }, 201);

// The panels of one role stay closed for the other roles.
await admin.request('/api/dashboard/admin', 200);
await admin.request('/api/dashboard/admin/work', 200);
await admin.request('/api/dashboard/admin/history', 200);
await admin.request('/api/dashboard/manager', 403);
await admin.request('/api/dashboard/teacher', 200);
await manager.request('/api/dashboard/manager', 200);
await manager.request('/api/dashboard/admin', 403);
await manager.request('/api/dashboard/teacher', 403);
await teacher.request('/api/dashboard/teacher', 200);
await teacher.request('/api/dashboard/admin', 403);
await teacher.request('/api/dashboard/manager', 403);

// The administrator panel covers every ticket and only the own assignments.
const adminPanel = await admin.request('/api/dashboard/admin', 200);
assert.ok(adminPanel.newTickets >= 1);
assert.equal(adminPanel.urgentItems.some(item => item.id === task.id), true);
assert.equal(adminPanel.urgentItems.some(item => item.id === ticket.id), false);
// A critical request of the school belongs to the urgent card even without an assignee.
await admin.write(`/api/tickets/${ticket.id}/priority`, { priority: 'Critical', version: (await admin.request(`/api/tickets/${ticket.id}`, 200)).version }, 200, 'PUT');
const withCritical = await admin.request('/api/dashboard/admin', 200);
assert.equal(withCritical.urgentItems.some(item => item.id === ticket.id), true);
const otherAdminPanel = await admin2.request('/api/dashboard/admin', 200);
assert.equal(otherAdminPanel.urgentItems.some(item => item.id === task.id), false);
assert.equal(otherAdminPanel.urgentItems.some(item => item.id === ticket.id), true);

// The unified list contains only the own active assignments.
const work = await admin.request('/api/dashboard/admin/work', 200);
assert.ok(work.totalCount >= 1);
assert.equal(work.items.some(item => item.id === task.id), true);
const foreignWork = await admin2.request('/api/dashboard/admin/work', 200);
assert.equal(foreignWork.items.some(item => item.id === task.id), false);

// The manager panel counts only the own assignments, the teacher panel only the own tickets.
const managerPanel = await manager.request('/api/dashboard/manager', 200);
assert.equal(managerPanel.totalTasks, 1);
assert.equal(managerPanel.activeTasks, 1);
const teacherPanel = await teacher.request('/api/dashboard/teacher', 200);
assert.equal(teacherPanel.totalTickets, 1);
assert.equal(teacherPanel.openTickets, 1);
assert.equal(teacherPanel.openTicketsList.some(item => item.id === ticket.id), true);

// Invalid pagination is rejected with a validation problem.
assert.equal((await admin.request('/api/dashboard/admin/work?page=0', 400)).status, 400);
assert.equal((await admin.request('/api/dashboard/admin/work?kind=other', 400)).status, 400);

// The history of an assignment follows the assignee.
const history = await admin.request('/api/dashboard/admin/history', 200);
assert.equal(history.items.some(item => item.entityId === task.id), true);
const otherHistory = await admin2.request('/api/dashboard/admin/history', 200);
assert.equal(otherHistory.items.some(item => item.entityId === task.id), false);

// A multi-role user receives the panels of every own role.
await both.request('/api/dashboard/admin', 200);
await both.request('/api/dashboard/manager', 200);
await both.request('/api/dashboard/teacher', 403);
await managerTeacher.request('/api/dashboard/manager', 200);
await managerTeacher.request('/api/dashboard/teacher', 200);
await managerTeacher.request('/api/dashboard/admin', 403);
const multiTeacherPanel = await admin.request('/api/dashboard/teacher', 200);
assert.equal(multiTeacherPanel.totalTickets, 0);

console.log('PASS dashboard panels: роли, владение, единый список, история, мультиролевой доступ');
