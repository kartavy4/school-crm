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
    if (path.startsWith('/api/work-tasks')) assert.equal(response.headers.get('cache-control'), 'no-store');

    return response.status === 204 ? null : response.json();
  }
  csrf() { return this.request('/api/auth/csrf', 200); }
  async login(account) { return this.request('/api/auth/login', 200, 'POST', account, await this.csrf()); }
  async write(path, body, expected = 200, method = 'POST') { return this.request(path, expected, method, body, await this.csrf()); }
}
const admin = new Browser(); await admin.login(credentials);
const suffix = randomBytes(4).toString('hex');
const me = await admin.request('/api/auth/me', 200);
const room = await admin.write('/api/classrooms', {number:`WT-${suffix}`}, 201);
const equipment = await admin.write('/api/equipment', {name:`Принтер поручения ${suffix}`,type:'Printer',status:'Active',classroomId:room.id},201);
const accounts = JSON.parse(await readFile(join(dirname(credentialsPath),'work-task-admins.json'),'utf8')); const people = {}; const browsers = {};
for (const key of ['admin2','both']) { const browser=new Browser(); await browser.login(accounts[key]); browsers[key]=browser; people[key]=await browser.request('/api/auth/me',200); }
for (const [key,roles] of [['manager',['Manager']],['manager2',['Manager']],['teacher',['Teacher']],['managerTeacher',['Manager','Teacher']]]) {
  const created = await admin.write('/api/users',{userName:`task-${key}-${suffix}`,displayName:`Вымышленный ${key}`,roles},201);
  const browser = new Browser(); await browser.login({userName:created.user.userName,password:created.temporaryPassword});
  assert.equal((await browser.request('/api/work-tasks',403)).code,'password_change_required');
  const password=randomBytes(24).toString('hex')+'!aA1';
  await browser.write('/api/auth/change-password',{currentPassword:created.temporaryPassword,newPassword:password},204);
  accounts[key]={userName:created.user.userName,password}; people[key]=created.user; await browser.login(accounts[key]); browsers[key]=browser;
}
const manager=browsers.manager;
const input={title:' Проверить сеть ',description:' Проверка соединения\nВторая строка ',assignedToId:me.id,priority:'High',dueDate:'2026-11-04',equipmentId:equipment.id};
for(const path of ['/api/work-tasks','/api/work-tasks/assignees','/api/work-tasks/equipment']) await new Browser().request(path,401);
await manager.request('/api/work-tasks',400,'POST',input);
await manager.request('/api/work-tasks',400,'POST',input,await browsers.manager2.csrf());
for(const [field,value] of [['title',' '],['priority','0'],['dueDate',null],['dueDate','2026-02-30'],['assignedToId','bad']]) await manager.write('/api/work-tasks',{...input,[field]:value},400);
for(const id of [people.teacher.id,people.manager2.id,'00000000-0000-0000-0000-000000000001']) await manager.write('/api/work-tasks',{...input,assignedToId:id},409);
const task=await manager.write('/api/work-tasks',{...input,createdById:me.id,status:'Completed',createdAt:'2000-01-01T00:00:00Z'},201);
assert.equal(task.title,input.title.trim()); assert.equal(task.status,'New'); assert.equal(task.priority,'High'); assert.equal(task.dueDate,'2026-11-04'); assert.equal(task.createdBy.id,people.manager.id); assert.equal(task.assignedTo.id,me.id); assert.equal(task.equipment.name,equipment.name); assert.equal(task.updatedAt,null); assert.equal(task.completedAt,null);
assert.deepEqual(await admin.request(`/api/work-tasks/${task.id}`,200),task);
assert.ok((await manager.request('/api/work-tasks?scope=created',200)).items.some(t=>t.id===task.id));
assert.ok((await admin.request('/api/work-tasks?scope=assigned',200)).items.some(t=>t.id===task.id));
await browsers.manager2.request(`/api/work-tasks/${task.id}`,404); await browsers.admin2.request(`/api/work-tasks/${task.id}`,404);
assert.equal((await browsers.admin2.request('/api/work-tasks',200)).totalCount,0);
await browsers.teacher.request('/api/work-tasks',403); await browsers.teacher.request(`/api/work-tasks/${task.id}`,403);
await admin.write('/api/work-tasks',input,403); await manager.request('/api/work-tasks?scope=assigned',403); await admin.request('/api/work-tasks?scope=created',403);
const self=await browsers.both.write('/api/work-tasks',{...input,assignedToId:people.both.id,equipmentId:null},201);
for(const scope of ['created','assigned']) assert.ok((await browsers.both.request(`/api/work-tasks?scope=${scope}`,200)).items.some(t=>t.id===self.id));
await browsers.managerTeacher.write('/api/work-tasks',{...input,equipmentId:null},201);
const candidates=await manager.request('/api/work-tasks/assignees?pageSize=100',200);
assert.ok(candidates.items.some(p=>p.id===people.both.id)); assert.ok(candidates.items.every(p=>Object.keys(p).sort().join(',')==='displayName,id'));
assert.ok(!candidates.items.some(p=>p.id===people.teacher.id||p.id===people.manager.id));
const lookup=await manager.request('/api/work-tasks/equipment?search='+encodeURIComponent(equipment.name),200);
assert.deepEqual(lookup.items,[{id:equipment.id,name:equipment.name,classroomNumber:room.number}]);
await manager.request('/api/tickets',403); await manager.request('/api/tickets/assignees',403);
for(const method of ['PUT','PATCH','DELETE']) await manager.write(`/api/work-tasks/${task.id}`,input,405,method);
await admin.write(`/api/equipment/${equipment.id}`,undefined,409,'DELETE'); assert.deepEqual(await admin.request(`/api/equipment/${equipment.id}`,200),equipment);
await manager.write('/api/auth/logout',undefined,204); await manager.request(`/api/work-tasks/${task.id}`,401);
await manager.login(accounts.manager); assert.deepEqual(await manager.request(`/api/work-tasks/${task.id}`,200),task);
const openapi=await admin.request('/api/openapi/v1.json',200);
assert.ok(openapi.paths['/api/work-tasks'].get); assert.ok(openapi.paths['/api/work-tasks'].post); assert.ok(openapi.paths['/api/work-tasks/{id}'].get);
assert.deepEqual(Object.keys(openapi.components.schemas.CreateWorkTaskRequest.properties).sort(),['assignedToId','description','dueDate','equipmentId','priority','title']);
await writeFile(join(dirname(credentialsPath),'work-tasks-credentials.json'),JSON.stringify({accounts,people,task,equipment,room,self}),{mode:0o600});
console.log('PASS WorkTasks Manager create/list/detail; assigned Admin read; ownership/multi-role/CSRF/validation/scopes/lookups/no-store/RESTRICT/OpenAPI/logout');
