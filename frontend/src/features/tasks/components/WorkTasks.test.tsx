import { act, fireEvent, render, screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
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
beforeEach(() => { mock = mockWorkTasksServer(); mock.server.user = { ...testUser, roles: ['Manager'] }; });
function open(path = '/tasks') {
  const client = new QueryClient({ defaultOptions: { queries: { retry: false }, mutations: { retry: 3 } } });
  const view = render(<ConfigProvider locale={ruRU} theme={{ token: { motion: false } }}><QueryClientProvider client={client}>
    <MemoryRouter initialEntries={[path]}><AppRoutes /></MemoryRouter></QueryClientProvider></ConfigProvider>);
  return { client, ...view };
}
function calls(method: string) { return mock.transport.mock.calls.map(([c]) => c).filter(c => c.url?.startsWith('/work-tasks') && c.method === method); }
function deferred() { let resolve!: () => void; const promise = new Promise<void>(done => { resolve = done; }); return { promise, resolve }; }
async function select(label: string, option: string) {
  await userEvent.click(screen.getByRole('combobox', { name: label }));
  await userEvent.click(await screen.findByText(option, { selector: '.ant-select-item-option-content' }));
}
async function form() {
  await userEvent.click(await screen.findByRole('button', { name: 'Создать поручение' }));
  await screen.findByRole('dialog');
}
async function fill(equipment = false) {
  fireEvent.change(screen.getByRole('textbox', { name: 'Название' }), { target: { value: ' Проверить принтер ' } });
  fireEvent.change(screen.getByRole('textbox', { name: 'Описание' }), { target: { value: ' Описание\nВторая строка ' } });
  await select('Исполнитель', 'IT-специалист'); await select('Приоритет', 'Высокий');
  const date = screen.getByRole('textbox', { name: 'Срок выполнения' });
  await userEvent.type(date, '04.11.2026'); await userEvent.keyboard('{Enter}');
  if (equipment) await select('Связанное оборудование (необязательно)', 'Принтер · каб. 101');
}
const submit = () => userEvent.click(within(screen.getByRole('dialog')).getByRole('button', { name: 'Создать поручение' }));

it.each([['Manager'], ['Manager', 'Teacher']])('Manager %j sees own list, creates High task with date/equipment, opens detail', async (...roles) => {
  mock.server.user = { ...testUser, roles }; mock.tasks.items.push({ ...testWorkTask, id: 'foreign', title: 'Чужое', createdBy: { id: 'other', displayName: 'Другой' } });
  const view = open(); await screen.findByRole('link', { name: testWorkTask.title }); expect(screen.queryByText('Чужое')).toBeNull();
  await form(); await fill(true); await submit(); await screen.findByText('Поручение успешно создано.');
  await screen.findByRole('heading', { name: 'Проверить принтер' }); expect(screen.getByText('04.11.2026')).toBeTruthy();
  expect(screen.getByText('Принтер · каб. 101')).toBeTruthy(); expect(screen.queryByRole('button', { name: /Сохранить статус|Выполнено/ })).toBeNull();
  expect(JSON.parse(calls('post')[0].data)).toEqual({ title: 'Проверить принтер', description: 'Описание\nВторая строка', assignedToId: 'admin-1', priority: 'High', dueDate: '2026-11-04', equipmentId: 'device-1' });
  expect(view.container.querySelector('script')).toBeNull();
  await userEvent.click(screen.getByRole('link', { name: 'К списку поручений' })); await screen.findByRole('link', { name: 'Проверить принтер' });
});
it.each([['Admin'], ['Admin', 'Teacher']])('Admin %j sees only assigned list and read-only detail', async (...roles) => {
  mock.server.user = { ...testUser, id: 'admin-1', roles }; open();
  await screen.findByRole('heading', { name: 'Назначенные мне' }); await screen.findByRole('link', { name: testWorkTask.title });
  expect(screen.queryByRole('button', { name: 'Создать поручение' })).toBeNull();
  await userEvent.click(screen.getByRole('link', { name: testWorkTask.title })); await screen.findByText('Описание <script>text</script> Вторая строка');
  expect(screen.queryByRole('combobox')).toBeNull(); expect(calls('get').some(c => c.url?.endsWith('assignees'))).toBe(false);
});
it('Teacher-only direct URL has no task requests or menu item', async () => {
  mock.server.user = { ...testUser, roles: ['Teacher'] }; open('/tasks/task-42'); await screen.findByText(/Доступ к поручениям не предоставлен/);
  expect(calls('get')).toHaveLength(0); expect(screen.queryByRole('link', { name: 'Поручения' })).toBeNull();
});
it('Manager+Admin switches independent scopes and resets pagination', async () => {
  mock.server.user = { ...testUser, roles: ['Manager', 'Admin'] }; mock.tasks.items.push({ ...testWorkTask, id: 'assigned', title: 'Для меня', createdBy: { id: 'other', displayName: 'Другой' }, assignedTo: { id: testUser.id, displayName: 'Я' } });
  open(); await screen.findByRole('link', { name: testWorkTask.title }); await userEvent.click(screen.getByRole('tab', { name: 'Назначенные мне' }));
  await screen.findByRole('link', { name: 'Для меня' }); expect(screen.queryByRole('link', { name: testWorkTask.title })).toBeNull();
  expect(calls('get').filter(c => c.url === '/work-tasks').at(-1)?.params).toEqual({ scope: 'assigned', page: 1, pageSize: 20 });
});
it('server pagination, total and empty state are real', async () => {
  mock.tasks.items = Array.from({ length: 21 }, (_, i) => ({ ...testWorkTask, id: `task-${i}`, title: `Поручение ${i}` }));
  open(); await screen.findByRole('link', { name: 'Поручение 0' }); await userEvent.click(screen.getByTitle('2'));
  await screen.findByRole('link', { name: 'Поручение 20' }); expect(calls('get').at(-1)?.params.page).toBe(2);
});
it('loading/empty/GET error/retry and ordinary 403 keep the session', async () => {
  const gate = deferred(); mock.tasks.beforeRead = () => gate.promise; const view = open(); await screen.findByText('Загружаем поручения…');
  mock.tasks.items = []; await act(async () => gate.resolve()); await screen.findByText('Поручений пока нет.');
  mock.tasks.readError = httpError(403); await userEvent.click(screen.getByRole('button', { name: 'Обновить список' })); await screen.findByText(/Доступ к операции/);
  expect(view.client.getQueryData(currentUserKey)).toEqual(mock.server.user); mock.tasks.readError = null;
  await userEvent.click(screen.getByRole('button', { name: 'Повторить' })); await screen.findByText('Поручений пока нет.');
});
it.each([401, 403, 404, 500])('detail safely handles %s', async status => {
  mock.tasks.readError = httpError(status); const view = open('/tasks/task-42');
  if (status === 401) { await screen.findByRole('heading', { name: 'Вход в систему' }); expect(view.client.getQueriesData({ queryKey: ['work-tasks'] })).toHaveLength(0); }
  else { await screen.findByText(status === 404 ? 'Поручение не найдено или недоступно.' : status === 403 ? 'Доступ к операции с поручениями не предоставлен.' : 'Не удалось загрузить данные. Повторите запрос.'); expect(screen.queryByText(testWorkTask.description!)).toBeNull(); }
});
it('client validation prevents empty form submission', async () => {
  open(); await form(); await submit(); await screen.findByText('Укажите название'); await screen.findByText('Выберите исполнителя'); await screen.findByText('Укажите срок выполнения');
  expect(calls('post')).toHaveLength(0);
});
it('double submission is guarded, fresh CSRF is fetched after a rejected POST, equipment is optional', async () => {
  mock.tasks.createError = httpError(409); open(); await form(); await fill(); await submit(); await screen.findByText(/Исполнитель или оборудование больше недоступны/);
  const firstCsrf = mock.server.csrfCalls; const gate = deferred(); mock.tasks.createError = null; mock.tasks.beforeCreate = () => gate.promise;
  const button = within(screen.getByRole('dialog')).getByRole('button', { name: 'Создать поручение' });
  await userEvent.dblClick(button); await waitFor(() => expect(calls('post')).toHaveLength(2)); expect(mock.server.csrfCalls).toBe(firstCsrf + 1);
  expect(JSON.parse(calls('post')[1].data).equipmentId).toBeNull(); expect(calls('post')[1].headers?.['X-CSRF-TOKEN']).toBe('user-csrf');
  await act(async () => gate.resolve()); await screen.findByText('Поручение успешно создано.');
});
it.each([400, 403, 409])('POST %s retains form values without automatic retry', async status => {
  mock.tasks.createError = httpError(status); open(); await form(); await fill(); await submit();
  await screen.findByText(status === 409 ? /Исполнитель или оборудование больше недоступны/ : status === 403 ? /Доступ к операции/ : /Проверьте поля формы/);
  expect((screen.getByRole('textbox', { name: 'Название' }) as HTMLInputElement).value).toContain('Проверить принтер');
  expect(calls('post')).toHaveLength(1); expect(mock.server.user).not.toBeNull();
});
it.each([undefined, 500])('unknown POST %s blocks repeat and asks to check list', async status => {
  mock.tasks.createError = status ? httpError(status) : new AxiosError('Network'); open(); await form(); await fill(); await submit();
  await screen.findByText(/Результат создания неизвестен/); expect((within(screen.getByRole('dialog')).getByRole('button', { name: 'Создать поручение' }) as HTMLButtonElement).disabled).toBe(true);
  expect(calls('post')).toHaveLength(1); expect(screen.getByRole('button', { name: 'Закрыть и проверить список' })).toBeTruthy();
});
it('identity change cancels stale GET and clears task cache', async () => {
  const gate = deferred(); mock.tasks.beforeRead = () => gate.promise; const view = open(); await waitFor(() => expect(calls('get')).toHaveLength(1));
  const signal = calls('get')[0].signal!;
  await act(async () => { await clearPrivateQueries(view.client); mock.server.user = { ...testUser, id: 'other', roles: ['Manager'] }; view.client.setQueryData(currentUserKey, mock.server.user); });
  expect(signal.aborted).toBe(true); await act(async () => gate.resolve()); await screen.findByText('Поручений пока нет.');
  expect(screen.queryByRole('link', { name: testWorkTask.title })).toBeNull();
});
it('late POST response after logout is ignored', async () => {
  const gate = deferred(); mock.tasks.beforeCreate = () => gate.promise; const view = open(); await form(); await fill(); await submit(); await waitFor(() => expect(calls('post')).toHaveLength(1));
  await act(async () => { await clearPrivateQueries(view.client); mock.server.user = null; view.client.setQueryData(currentUserKey, null); });
  await screen.findByRole('heading', { name: 'Вход в систему' }); await act(async () => gate.resolve());
  expect(screen.queryByText('Поручение успешно создано.')).toBeNull(); expect(view.client.getQueriesData({ queryKey: ['work-tasks'] })).toHaveLength(0);
});
it('creation invalidates only current task lists and leaves other application data untouched', async () => {
  const view = open(); await form(); await fill(); const spy = vi.spyOn(view.client, 'invalidateQueries'); await submit(); await screen.findByText('Поручение успешно создано.');
  expect(spy.mock.calls.some(([options]) => JSON.stringify(options?.queryKey) === JSON.stringify(workTaskKeys.lists))).toBe(true);
  // The dashboard shows the same assignments and must be refreshed together with the lists.
  expect(spy.mock.calls.some(([options]) => JSON.stringify(options?.queryKey) === JSON.stringify(['dashboard']))).toBe(true);
  expect(spy.mock.calls.every(([options]) => ['work-tasks', 'dashboard'].includes(options?.queryKey?.[0] as string))).toBe(true);
});
it('lookup errors offer safe GET retry and search is server-side', async () => {
  mock.tasks.lookupError = httpError(500); open(); await form(); await screen.findAllByText('Не удалось загрузить данные. Повторите запрос.');
  mock.tasks.lookupError = null; await userEvent.click(screen.getAllByRole('button', { name: 'Повторить' })[0]);
  await userEvent.type(screen.getByRole('combobox', { name: 'Исполнитель' }), 'IT-');
  await waitFor(() => expect(calls('get').some(c => c.url === '/work-tasks/assignees' && c.params.search === 'IT-')).toBe(true));
});
it('password_change_required revalidates current session', async () => {
  const error = httpError(403); error.response!.data = { code: 'password_change_required' }; mock.tasks.readError = error;
  mock.server.user = { ...testUser, roles: ['Manager'] }; mock.server.meCalls = 0;
  const view = open(); await waitFor(() => expect(mock.server.meCalls).toBeGreaterThan(1)); expect(view.client.getQueryData(currentUserKey)).not.toBeNull();
});
