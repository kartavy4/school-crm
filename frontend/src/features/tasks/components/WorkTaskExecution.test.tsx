import { act, render, screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { focusManager, QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { ConfigProvider } from 'antd';
import ruRU from 'antd/locale/ru_RU';
import { MemoryRouter } from 'react-router-dom';
import { AxiosError } from 'axios';
import { beforeEach, expect, it, vi } from 'vitest';
import { AppRoutes } from '../../../app/router/AppRouter';
import { currentUserKey } from '../../auth/hooks/useCurrentUser';
import { clearPrivateQueries } from '../../auth/hooks/useAuthMutations';
import { httpError, testUser } from '../../../test/authServer';
import { mockWorkTasksServer, testWorkTask } from '../../../test/workTasksServer';
import { workTaskKeys } from '../hooks/useWorkTasks';

let mock: ReturnType<typeof mockWorkTasksServer>;
beforeEach(() => { mock = mockWorkTasksServer(); mock.server.user = { ...testUser, id: 'admin-1', roles: ['Admin'] }; });
function open(path = '/tasks/task-42') {
  const client = new QueryClient({ defaultOptions: { queries: { retry: false }, mutations: { retry: 3 } } });
  const view = render(<ConfigProvider locale={ruRU} theme={{ token: { motion: false } }}><QueryClientProvider client={client}>
    <MemoryRouter initialEntries={[path]}><AppRoutes /></MemoryRouter></QueryClientProvider></ConfigProvider>);
  return { client, ...view };
}
const puts = () => mock.transport.mock.calls.map(([c]) => c).filter(c => c.method === 'put' && c.url?.startsWith('/work-tasks'));
const lists = () => mock.transport.mock.calls.map(([c]) => c).filter(c => c.method === 'get' && c.url === '/work-tasks');
function deferred() { let resolve!: () => void; const promise = new Promise<void>(done => { resolve = done; }); return { promise, resolve }; }
async function select(label: string, option: string) {
  await userEvent.click(screen.getByRole('combobox', { name: label }));
  await userEvent.click(await screen.findByText(option, { selector: '.ant-select-item-option-content' }));
}
it('assigned Admin executes New/InProgress/Blocked/resume/Completed, updates dates and removes overdue', async () => {
  mock.tasks.items[0].isOverdue = true; open(); await screen.findByText('Просрочено');
  await userEvent.click(screen.getByRole('button', { name: 'Взять в работу' })); await screen.findByText('Статус поручения сохранён.');
  expect(screen.queryByRole('button', { name: 'Взять в работу' })).toBeNull(); expect(screen.queryByRole('button', { name: 'Продолжить работу' })).toBeNull();
  await userEvent.click(screen.getByRole('button', { name: 'Заблокировано' })); await screen.findByRole('button', { name: 'Продолжить работу' });
  await userEvent.click(screen.getByRole('button', { name: 'Продолжить работу' })); await screen.findByRole('button', { name: 'Заблокировано' });
  await userEvent.click(screen.getByRole('button', { name: 'Выполнено' })); await screen.findByText('Выполнено');
  expect(screen.queryByRole('button', { name: 'Выполнено' })).toBeNull(); expect(screen.queryByText('Просрочено')).toBeNull();
  expect(mock.tasks.items[0].completedAt).toBe('2026-11-02T09:00:00Z');
  expect(screen.getByText('Дата завершения').closest('tr')?.textContent).toContain('02.11.2026');
  expect(puts().map(c => JSON.parse(c.data))).toEqual([
    { status: 'InProgress', version: 42 }, { status: 'Blocked', version: 43 }, { status: 'InProgress', version: 44 }, { status: 'Completed', version: 45 },
  ]);
  expect(mock.server.csrfCalls).toBe(4);
});
it.each([['Manager'], ['Manager', 'Admin']])('creator %j does not execute a task assigned to someone else', async (...roles) => {
  mock.server.user = { ...testUser, roles }; open(); await screen.findByRole('heading', { name: testWorkTask.title });
  expect(screen.queryByRole('button', { name: 'Выполнено' })).toBeNull(); expect(puts()).toHaveLength(0);
});
it('Manager+Admin assigned to self receives execution actions', async () => {
  mock.server.user = { ...testUser, id: 'admin-1', roles: ['Manager', 'Admin'] }; open();
  await userEvent.click(await screen.findByRole('button', { name: 'Выполнено' })); await screen.findByText('Статус поручения сохранён.'); expect(puts()).toHaveLength(1);
});
it('foreign Admin cannot open or execute a task', async () => {
  mock.server.user = { ...testUser, id: 'other', roles: ['Admin'] }; open(); await screen.findByText('Поручение не найдено или недоступно.');
  expect(screen.queryByRole('button', { name: 'Выполнено' })).toBeNull();
});
it.each(['Completed', 'Cancelled'] as const)('terminal %s is read only and never marked overdue', async status => {
  mock.tasks.items[0].status = status; mock.tasks.items[0].isOverdue = false; open(); await screen.findByRole('heading', { name: testWorkTask.title });
  expect(screen.queryByRole('button', { name: /Взять в работу|Выполнено|Заблокировано|Продолжить работу|Отменить/ })).toBeNull(); expect(screen.queryByText('Просрочено')).toBeNull();
});
it.each(['2026-11-01', '2026-11-02', '2026-11-03'])('overdue presentation for %s uses only the server flag', async dueDate => {
  mock.tasks.items[0].dueDate = dueDate; mock.tasks.items[0].isOverdue = dueDate === '2026-11-01'; open(); await screen.findByRole('heading', { name: testWorkTask.title });
  expect(!!screen.queryByText('Просрочено')).toBe(dueDate === '2026-11-01');
});
it('overdue Blocked task offers resume/completion', async () => {
  Object.assign(mock.tasks.items[0], { status: 'Blocked', isOverdue: true }); open(); await screen.findByText('Просрочено');
  expect(screen.getByRole('button', { name: 'Продолжить работу' })).toBeTruthy(); expect(screen.queryByRole('button', { name: 'Заблокировано' })).toBeNull();
});
it.each([400, 403, 404, 429])('PUT %s is safe, never retried, keeps identity except auth failures', async status => {
  mock.tasks.statusError = httpError(status); const view = open();
  await userEvent.click(await screen.findByRole('button', { name: 'Взять в работу' }));
  await screen.findByText(status === 400 ? /Проверьте поля формы/ : status === 403 ? /Доступ к операции/ : status === 404 ? /Поручение не найдено/ : /Слишком много запросов/);
  expect(puts()).toHaveLength(1); expect(view.client.getQueryData(currentUserKey)).toEqual(mock.server.user);
  mock.tasks.statusError = null; await userEvent.click(screen.getByRole('button', { name: 'Взять в работу' })); await screen.findByText('Статус поручения сохранён.'); expect(mock.server.csrfCalls).toBe(2);
});
it('PUT401 clears private data', async () => {
  mock.tasks.statusError = httpError(401); const view = open(); await userEvent.click(await screen.findByRole('button', { name: 'Выполнено' }));
  await screen.findByRole('heading', { name: 'Вход в систему' }); expect(view.client.getQueriesData({ queryKey: ['work-tasks'] })).toHaveLength(0);
});
it.each([undefined, 500, 409])('uncertain/conflict PUT %s blocks repeats and focus refetch until successful explicit refresh', async status => {
  mock.tasks.statusError = status ? httpError(status) : new AxiosError('Network timeout'); const view = open();
  await userEvent.click(await screen.findByRole('button', { name: 'Выполнено' }));
  await screen.findByText(status === 409 ? /Поручение изменилось/ : /Результат изменения неизвестен/);
  const completed = screen.getByRole('button', { name: 'Выполнено' }) as HTMLButtonElement; expect(completed.disabled).toBe(true);
  const taskReads = () => mock.transport.mock.calls.filter(([c]) => c.method === 'get' && c.url?.startsWith('/work-tasks')).length;
  const reads = taskReads(); await act(async () => { focusManager.setFocused(false); focusManager.setFocused(true); });
  expect(taskReads()).toBe(reads); expect(puts()).toHaveLength(1);
  mock.tasks.readError = httpError(500); await userEvent.click(screen.getByRole('button', { name: 'Обновить данные' })); await screen.findByText('Не удалось загрузить данные. Повторите запрос.');
  expect(screen.queryByText(status === 409 ? /Поручение изменилось/ : /Результат изменения неизвестен/)).toBeTruthy();
  mock.tasks.readError = null; mock.tasks.statusError = null;
  Object.assign(mock.tasks.items[0], { status: 'Blocked', version: 100 });
  await userEvent.click(screen.getByRole('button', { name: 'Обновить данные' })); await screen.findByRole('button', { name: 'Продолжить работу' });
  expect(screen.queryByRole('button', { name: 'Взять в работу' })).toBeNull();
  await userEvent.click(screen.getByRole('button', { name: 'Продолжить работу' })); await screen.findByText('Статус поручения сохранён.');
  expect(JSON.parse(puts()[1].data).version).toBe(100); expect(view.client.getQueryData(currentUserKey)).not.toBeNull();
});
it('invalid transition conflict has a distinct message', async () => {
  const error = httpError(409); error.response!.data = { code: 'work_task_invalid_transition' }; mock.tasks.statusError = error; open();
  await userEvent.click(await screen.findByRole('button', { name: 'Выполнено' })); await screen.findByText('Переход из текущего статуса недоступен. Обновите данные.'); expect(puts()).toHaveLength(1);
});
it('double submit is guarded and only confirmed PUT updates detail and current task lists', async () => {
  const gate = deferred(); mock.tasks.beforeStatus = () => gate.promise; const view = open();
  const button = await screen.findByRole('button', { name: 'Выполнено' }); const spy = vi.spyOn(view.client, 'invalidateQueries');
  await userEvent.dblClick(button); await waitFor(() => expect(puts()).toHaveLength(1));
  expect(screen.queryByText('Статус поручения сохранён.')).toBeNull();
  await act(async () => gate.resolve()); await screen.findByText('Статус поручения сохранён.');
  expect(spy.mock.calls.some(([options]) => JSON.stringify(options?.queryKey) === JSON.stringify(workTaskKeys.lists))).toBe(true);
  // The dashboard shows the same assignments and must be refreshed together with the lists.
  expect(spy.mock.calls.some(([options]) => JSON.stringify(options?.queryKey) === JSON.stringify(['dashboard']))).toBe(true);
  expect(spy.mock.calls.every(([options]) => ['work-tasks', 'dashboard'].includes(options?.queryKey?.[0] as string))).toBe(true);
});
it.each(['logout', 'identity', 'unmount'])('late PUT response after %s cannot write private cache or show success', async mode => {
  const gate = deferred(); mock.tasks.beforeStatus = () => gate.promise; const view = open();
  await userEvent.click(await screen.findByRole('button', { name: 'Выполнено' })); await waitFor(() => expect(puts()).toHaveLength(1)); const signal = puts()[0].signal!;
  if (mode === 'unmount') view.unmount(); else await act(async () => {
    await clearPrivateQueries(view.client); mock.server.user = mode === 'logout' ? null : { ...testUser, id: 'different', roles: ['Admin'] };
    view.client.setQueryData(currentUserKey, mock.server.user);
  });
  if (mode === 'logout') await screen.findByRole('heading', { name: 'Вход в систему' });
  if (mode === 'identity') await screen.findByText('Поручение не найдено или недоступно.');
  await waitFor(() => expect(signal.aborted).toBe(true));
  const cacheWrite = vi.spyOn(view.client, 'setQueryData');
  await act(async () => gate.resolve()); expect(screen.queryByText('Статус поручения сохранён.')).toBeNull();
  expect(cacheWrite.mock.calls.some(([key]) => key[0] === 'work-tasks')).toBe(false);
  await waitFor(() => expect(view.client.getQueriesData({ queryKey: ['work-tasks'] }).every(([, data]) => !data || !JSON.stringify(data).includes(testWorkTask.title))).toBe(true));
});
it('filters use server params, reset page, retain server total and reset all filters', async () => {
  mock.tasks.items = Array.from({ length: 21 }, (_, i) => ({ ...testWorkTask, id: `task-${i}`, title: `Поручение ${i}`, isOverdue: true })); open('/tasks');
  await screen.findByRole('link', { name: 'Поручение 0' }); await userEvent.click(screen.getByTitle('2')); await screen.findByRole('link', { name: 'Поручение 20' });
  await select('Фильтр по приоритету', 'Высокий'); await waitFor(() => expect(lists().at(-1)?.params).toMatchObject({ page: 1, priority: 'High' }));
  for (const [label, text] of [['Дата с', '01.11.2026'], ['Дата по', '05.11.2026']]) {
    const field = screen.getByRole('textbox', { name: label }); await userEvent.type(field, text); await userEvent.keyboard('{Enter}');
  }
  await userEvent.click(screen.getByRole('switch', { name: 'Только просроченные' })); await select('Сортировка', 'По срочности');
  await waitFor(() => expect(lists().at(-1)?.params).toMatchObject({ scope: 'assigned', page: 1, priority: 'High', dueFrom: '2026-11-01', dueTo: '2026-11-05', overdueOnly: true, sort: 'urgency' }));
  await userEvent.click(screen.getByRole('button', { name: 'Сбросить фильтры' })); await waitFor(() => expect(lists().at(-1)?.params).toEqual({ scope: 'assigned', page: 1, pageSize: 20 }));
});
it('returning to tab obtains fresh server overdue without browser date arithmetic', async () => {
  open('/tasks'); await screen.findByRole('link', { name: testWorkTask.title }); expect(screen.queryByText('Просрочено')).toBeNull();
  mock.tasks.items[0].isOverdue = true; await act(async () => { focusManager.setFocused(false); focusManager.setFocused(true); }); await screen.findByText('Просрочено');
});
it('status password_change_required revalidates auth', async () => {
  const error = httpError(403); error.response!.data = { code: 'password_change_required' }; mock.tasks.statusError = error; open();
  await userEvent.click(await screen.findByRole('button', { name: 'Выполнено' })); await waitFor(() => expect(mock.server.meCalls).toBeGreaterThan(1));
});
