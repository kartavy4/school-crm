import { expect, it } from 'vitest';
import { AxiosError } from 'axios';
import { mockWorkTasksServer } from '../../../test/workTasksServer';
import { httpError, testUser } from '../../../test/authServer';
import { addTaskComment, cancelWorkTask, createWorkTask, getWorkTask, listTaskComments, listTaskHistory, listWorkTasks, taskAssignees, taskEquipment, updateWorkTaskManagement } from './workTasks';
import { WorkTasksApiError } from './errors';

const input = { title: 'a', description: null, assignedToId: 'admin-1', priority: 'High' as const, dueDate: '2026-11-04', equipmentId: null };
it('POST uses six-field allowlist, fresh CSRF, signal and persisted response', async () => {
  const mock = mockWorkTasksServer(); mock.server.user = { ...testUser, roles: ['Manager'] }; const signal = new AbortController().signal;
  const result = await createWorkTask({ ...input, status: 'Completed', createdById: 'foreign' } as typeof input, signal);
  expect(result.status).toBe('New'); expect(result.createdBy.id).toBe(testUser.id);
  await createWorkTask(input, signal); expect(mock.server.csrfCalls).toBe(2);
  const post = mock.transport.mock.calls.map(([c]) => c).find(c => c.method === 'post')!;
  expect(JSON.parse(post.data)).toEqual(input); expect(post.signal).toBe(signal); expect(post.headers?.['X-CSRF-TOKEN']).toBe('user-csrf');
});
it('all GETs forward params and AbortSignal without POST or CSRF', async () => {
  const mock = mockWorkTasksServer(); mock.server.user = { ...testUser, roles: ['Manager'] }; const signal = new AbortController().signal;
  await listWorkTasks({ scope: 'created', page: 1, pageSize: 20 }, signal); await getWorkTask('task-42', signal);
  await taskAssignees({ search: '', page: 1, pageSize: 20 }, signal); await taskEquipment({ search: '', page: 1, pageSize: 20 }, signal);
  expect(mock.transport.mock.calls.every(([c]) => c.signal === signal)).toBe(true); expect(mock.server.csrfCalls).toBe(0);
});
it.each([400, 401, 403, 404, 409, 500])('HTTP %s becomes a safe typed error without server internals', async status => {
  const mock = mockWorkTasksServer(); mock.server.user = { ...testUser, roles: ['Manager'] }; mock.tasks.createError = httpError(status, 'Internal SQL secret');
  await expect(createWorkTask(input, new AbortController().signal)).rejects.toMatchObject({ status });
  await expect(createWorkTask(input, new AbortController().signal)).rejects.not.toThrow('Internal SQL secret');
});
it('numeric/unexpected success is an unconfirmed outcome and transport errors stay safe', async () => {
  const mock = mockWorkTasksServer(); mock.server.user = { ...testUser, roles: ['Manager'] }; mock.tasks.status = 200;
  await expect(createWorkTask(input, new AbortController().signal)).rejects.toEqual(new WorkTasksApiError());
  mock.tasks.createError = new AxiosError('SQL secret');
  await expect(createWorkTask(input, new AbortController().signal)).rejects.toEqual(new WorkTasksApiError());
});
it('only known validation fields and auth/CSRF markers are exposed', async () => {
  const mock = mockWorkTasksServer(); mock.server.user = { ...testUser, roles: ['Manager'] };
  const error = httpError(400, 'Недействительный CSRF-токен. Обновите токен и повторите запрос.');
  error.response!.data.errors = { Title: ['Ошибка'], Description: [42], DueDate: ['Дата'], PasswordHash: ['secret'] }; mock.tasks.createError = error;
  await expect(createWorkTask(input, new AbortController().signal)).rejects.toMatchObject({ csrf: true, fields: { title: ['Ошибка'], dueDate: ['Дата'] } });
});
it('PUT sends only status/version, fresh CSRF and expected version without retry', async () => {
  const { changeWorkTaskStatus } = await import('./workTasks');
  const mock = mockWorkTasksServer(); mock.server.user = { ...testUser, id: 'admin-1', roles: ['Admin'] }; const signal = new AbortController().signal;
  const result = await changeWorkTaskStatus({ id: 'task-42', status: 'InProgress', version: 42, priority: 'Critical' } as never, signal);
  expect(result.status).toBe('InProgress'); expect(result.version).toBe(43);
  await changeWorkTaskStatus({ id: 'task-42', status: 'Completed', version: 43 }, signal);
  const requests = mock.transport.mock.calls.map(([c]) => c).filter(c => c.method === 'put');
  expect(requests).toHaveLength(2); expect(JSON.parse(requests[0].data)).toEqual({ status: 'InProgress', version: 42 });
  expect(requests.every(c => c.signal === signal && c.headers?.['X-CSRF-TOKEN'] === 'user-csrf')).toBe(true); expect(mock.server.csrfCalls).toBe(2);
});
it.each(['work_task_stale_version', 'work_task_invalid_transition'])('PUT exposes only known safe conflict code %s', async code => {
  const { changeWorkTaskStatus } = await import('./workTasks');
  const mock = mockWorkTasksServer(); mock.server.user = { ...testUser, id: 'admin-1', roles: ['Admin'] };
  const error = httpError(409, 'SQL secret'); error.response!.data.code = code; mock.tasks.statusError = error;
  await expect(changeWorkTaskStatus({ id: 'task-42', status: 'Completed', version: 42 }, new AbortController().signal)).rejects.toMatchObject({ status: 409, code });
  expect(mock.transport.mock.calls.filter(([c]) => c.method === 'put')).toHaveLength(1);
});
it('PUT management sends only priority, dueDate, assignedToId and version with a fresh token', async () => {
  const mock = mockWorkTasksServer(); mock.server.user = { ...testUser, roles: ['Manager'] }; const signal = new AbortController().signal;
  const result = await updateWorkTaskManagement({ id: 'task-42', priority: 'Critical', dueDate: '2026-11-20', assignedToId: 'admin-1', version: 42, title: 'Лишнее' } as never, signal);
  expect(result.priority).toBe('Critical'); expect(result.dueDate).toBe('2026-11-20'); expect(result.version).toBe(43);
  const request = mock.transport.mock.calls.map(([c]) => c).find(c => c.method === 'put')!;
  expect(JSON.parse(request.data)).toEqual({ priority: 'Critical', dueDate: '2026-11-20', assignedToId: 'admin-1', version: 42 });
  expect(request.headers?.['X-CSRF-TOKEN']).toBe('user-csrf'); expect(request.signal).toBe(signal); expect(mock.server.csrfCalls).toBe(1);
});
it('POST cancel sends only the version and returns the confirmed task', async () => {
  const mock = mockWorkTasksServer(); mock.server.user = { ...testUser, roles: ['Manager'] }; const signal = new AbortController().signal;
  const result = await cancelWorkTask({ id: 'task-42', version: 42 }, signal);
  expect(result.status).toBe('Cancelled');
  const request = mock.transport.mock.calls.map(([c]) => c).find(c => c.method === 'post')!;
  expect(JSON.parse(request.data)).toEqual({ version: 42 }); expect(request.headers?.['X-CSRF-TOKEN']).toBe('user-csrf');
});
it('comments and history are read with server pagination and no CSRF token', async () => {
  const mock = mockWorkTasksServer(); mock.server.user = { ...testUser, roles: ['Manager'] }; const signal = new AbortController().signal;
  await listTaskComments('task-42', { page: 1, pageSize: 20 }, signal); await listTaskHistory('task-42', { page: 2, pageSize: 20 }, signal);
  const reads = mock.transport.mock.calls.map(([c]) => c).filter(c => c.method === 'get');
  expect(reads.map(c => c.url)).toEqual(['/work-tasks/task-42/comments', '/work-tasks/task-42/history']);
  expect(reads[0].params).toEqual({ page: 1, pageSize: 20 }); expect(reads[1].params).toEqual({ page: 2, pageSize: 20 });
  expect(reads.every(c => c.signal === signal)).toBe(true); expect(mock.server.csrfCalls).toBe(0);
});
it('POST comment sends only the text and expects the created comment', async () => {
  const mock = mockWorkTasksServer(); mock.server.user = { ...testUser, roles: ['Manager'] }; const signal = new AbortController().signal;
  const comment = await addTaskComment('task-42', 'Текст комментария', signal);
  expect(comment.text).toBe('Текст комментария'); expect(comment.author.id).toBe(testUser.id);
  const request = mock.transport.mock.calls.map(([c]) => c).find(c => c.method === 'post')!;
  expect(JSON.parse(request.data)).toEqual({ text: 'Текст комментария' }); expect(request.headers?.['X-CSRF-TOKEN']).toBe('user-csrf');
});
it.each([400, 401, 403, 404, 409, 500])('HTTP %s of the new endpoints becomes a safe typed error', async status => {
  const mock = mockWorkTasksServer(); mock.server.user = { ...testUser, roles: ['Manager'] };
  mock.tasks.managementError = httpError(status, 'Internal SQL secret');
  await expect(updateWorkTaskManagement({ id: 'task-42', priority: 'High', dueDate: '2026-11-20', assignedToId: 'admin-1', version: 42 }, new AbortController().signal)).rejects.toMatchObject({ status });
  mock.tasks.managementError = null; mock.tasks.commentError = httpError(status, 'Internal SQL secret');
  await expect(addTaskComment('task-42', 'Текст', new AbortController().signal)).rejects.toMatchObject({ status });
});
it('the invalid assignee conflict code is exposed to the interface', async () => {
  const mock = mockWorkTasksServer(); mock.server.user = { ...testUser, roles: ['Manager'] };
  const error = httpError(409, 'SQL secret'); error.response!.data.code = 'work_task_invalid_assignee'; mock.tasks.managementError = error;
  await expect(updateWorkTaskManagement({ id: 'task-42', priority: 'High', dueDate: '2026-11-20', assignedToId: 'admin-1', version: 42 }, new AbortController().signal)).rejects.toMatchObject({ status: 409, code: 'work_task_invalid_assignee' });
});
