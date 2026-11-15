import { act, fireEvent, render, screen, waitFor } from '@testing-library/react';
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

let mock: ReturnType<typeof mockWorkTasksServer>;
beforeEach(() => { mock = mockWorkTasksServer(); mock.server.user = { ...testUser, roles: ['Manager'] }; });
function open(path = '/tasks/task-42') {
  const client = new QueryClient({ defaultOptions: { queries: { retry: false }, mutations: { retry: 3 } } });
  const view = render(<ConfigProvider locale={ruRU} theme={{ token: { motion: false } }}><QueryClientProvider client={client}>
    <MemoryRouter initialEntries={[path]}><AppRoutes /></MemoryRouter></QueryClientProvider></ConfigProvider>);
  return { client, ...view };
}
const requests = (method: string, suffix?: string) => mock.transport.mock.calls.map(([c]) => c)
  .filter(c => c.method === method && (!suffix || c.url?.endsWith(suffix)));
const management = () => requests('put', '/management');
const cancellation = () => requests('post', '/cancel');
const comments = () => requests('post', '/comments');
function deferred() { let resolve!: () => void; const promise = new Promise<void>(done => { resolve = done; }); return { promise, resolve }; }
async function pick(label: string, option: string) {
  await userEvent.click(screen.getByRole('combobox', { name: label }));
  await userEvent.click(await screen.findByText(option, { selector: '.ant-select-item-option-content' }));
}

it('the creator manager sees the three control fields and saves exactly them', async () => {
  open(); await screen.findByRole('heading', { name: testWorkTask.title });
  expect(screen.getByRole('combobox', { name: 'Приоритет поручения' })).toBeTruthy();
  expect(screen.getByRole('textbox', { name: 'Срок выполнения' })).toBeTruthy();
  expect(screen.getByRole('button', { name: 'Сохранить параметры' })).toBeTruthy();
  await pick('Приоритет поручения', 'Критический');
  await userEvent.click(screen.getByRole('button', { name: 'Сохранить параметры' }));
  await screen.findByText('Параметры поручения сохранены.');
  expect(management()).toHaveLength(1);
  expect(JSON.parse(management()[0].data)).toEqual({ priority: 'Critical', dueDate: testWorkTask.dueDate, assignedToId: 'admin-1', version: 42 });
  expect(management()[0].headers?.['X-CSRF-TOKEN']).toBe('user-csrf');
});

it('a successful management change updates the card and invalidates the list and the history of the task', async () => {
  const view = open(); await screen.findByRole('heading', { name: testWorkTask.title });
  const spy = vi.spyOn(view.client, 'invalidateQueries');
  await pick('Приоритет поручения', 'Низкий');
  await userEvent.click(screen.getByRole('button', { name: 'Сохранить параметры' }));
  await screen.findByText('Параметры поручения сохранены.');
  expect(screen.getAllByText('Низкий').length).toBeGreaterThan(0);
  const keys = spy.mock.calls.map(([options]) => options?.queryKey ?? []);
  expect(keys.some(key => key[0] === 'work-tasks' && key[1] === 'list')).toBe(true);
  expect(keys.some(key => key[0] === 'work-tasks' && key[1] === 'history')).toBe(true);
  // The dashboard shows the same assignments and must be refreshed together with the lists.
  expect(keys.some(key => key[0] === 'dashboard')).toBe(true);
  expect(keys.every(key => key[0] === 'work-tasks' || key[0] === 'dashboard')).toBe(true);
});

it('the assigned admin never sees the manager control panel', async () => {
  mock.server.user = { ...testUser, id: 'admin-1', roles: ['Admin'] }; open();
  await screen.findByRole('heading', { name: testWorkTask.title });
  expect(screen.queryByRole('button', { name: 'Сохранить параметры' })).toBeNull();
  expect(screen.queryByRole('button', { name: 'Отменить поручение' })).toBeNull();
  expect(requests('get').some(c => c.url?.endsWith('/assignees'))).toBe(false);
});

it('cancellation requires a confirmation and sends only the version', async () => {
  open(); await screen.findByRole('heading', { name: testWorkTask.title });
  await userEvent.click(screen.getByRole('button', { name: 'Отменить поручение' }));
  await screen.findByRole('dialog');
  expect(cancellation()).toHaveLength(0);
  await userEvent.click(screen.getByRole('button', { name: 'Подтвердить отмену' }));
  await screen.findByText('Поручение отменено.');
  expect(cancellation()).toHaveLength(1); expect(JSON.parse(cancellation()[0].data)).toEqual({ version: 42 });
  expect(cancellation()[0].headers?.['X-CSRF-TOKEN']).toBe('user-csrf');
});

it('a closed confirmation sends nothing', async () => {
  open(); await screen.findByRole('heading', { name: testWorkTask.title });
  await userEvent.click(screen.getByRole('button', { name: 'Отменить поручение' }));
  await screen.findByRole('dialog');
  await userEvent.click(screen.getByRole('button', { name: 'Вернуться' }));
  await waitFor(() => expect(screen.queryByRole('dialog')).toBeNull());
  expect(cancellation()).toHaveLength(0);
});

it.each([undefined, 500, 409])('an unknown or conflicting management change %s blocks every parent action until an explicit successful refresh', async status => {
  mock.tasks.managementError = status ? httpError(status) : new AxiosError('Network timeout'); const view = open();
  await screen.findByRole('heading', { name: testWorkTask.title });
  await userEvent.click(screen.getByRole('button', { name: 'Сохранить параметры' }));
  await screen.findByText(status === 409 ? /Поручение изменилось/ : /Результат изменения неизвестен/);
  expect((screen.getByRole('button', { name: 'Сохранить параметры' }) as HTMLButtonElement).disabled).toBe(true);
  expect((screen.getByRole('button', { name: 'Отменить поручение' }) as HTMLButtonElement).disabled).toBe(true);
  expect(management()).toHaveLength(1);
  const detailReads = () => requests('get').filter(c => c.url === '/work-tasks/task-42').length;
  const reads = detailReads();
  await act(async () => { focusManager.setFocused(false); focusManager.setFocused(true); });
  expect(detailReads()).toBe(reads);
  mock.tasks.readError = httpError(500);
  await userEvent.click(screen.getByRole('button', { name: 'Обновить данные' }));
  await screen.findByText('Не удалось загрузить данные. Повторите запрос.');
  expect(screen.queryByText(status === 409 ? /Поручение изменилось/ : /Результат изменения неизвестен/)).toBeTruthy();
  mock.tasks.readError = null; mock.tasks.managementError = null;
  await userEvent.click(screen.getByRole('button', { name: 'Обновить данные' }));
  await waitFor(() => expect((screen.getByRole('button', { name: 'Сохранить параметры' }) as HTMLButtonElement).disabled).toBe(false));
  expect(view.client.getQueryData(currentUserKey)).not.toBeNull();
});

it('a background read never overwrites an unsent manager input', async () => {
  open(); await screen.findByRole('heading', { name: testWorkTask.title });
  await pick('Приоритет поручения', 'Критический');
  const gate = deferred(); mock.tasks.beforeRead = () => gate.promise;
  await act(async () => { focusManager.setFocused(false); focusManager.setFocused(true); });
  await act(async () => gate.resolve());
  await userEvent.click(screen.getByRole('button', { name: 'Сохранить параметры' }));
  await screen.findByText('Параметры поручения сохранены.');
  expect(JSON.parse(management()[0].data).priority).toBe('Critical');
});

it('the manager form is not shown for a foreign assignment', async () => {
  mock.server.user = { ...testUser, id: 'other-manager', roles: ['Manager'] }; open();
  await screen.findByText('Поручение не найдено или недоступно.');
  expect(screen.queryByRole('button', { name: 'Сохранить параметры' })).toBeNull();
});

it('a double submit sends a single management request', async () => {
  const gate = deferred(); mock.tasks.beforeManagement = () => gate.promise; open();
  await screen.findByRole('heading', { name: testWorkTask.title });
  const button = screen.getByRole('button', { name: 'Сохранить параметры' });
  await userEvent.dblClick(button); await waitFor(() => expect(management()).toHaveLength(1));
  await act(async () => gate.resolve()); await screen.findByText('Параметры поручения сохранены.');
  expect(management()).toHaveLength(1);
});

it('a Manager+Admin owner sends only one request when two parent actions happen in the same tick', async () => {
  mock.tasks.items[0].assignedTo = { id: 'fictional-user', displayName: 'Руководитель' };
  mock.server.user = { ...testUser, id: 'fictional-user', roles: ['Manager', 'Admin'] }; open();
  await screen.findByRole('heading', { name: testWorkTask.title });
  const status = screen.getByRole('button', { name: 'Взять в работу' });
  const save = screen.getByRole('button', { name: 'Сохранить параметры' });
  expect(status).toBeTruthy(); expect(save).toBeTruthy();
  // Both actions belong to the same assignment and start inside one tick.
  fireEvent.click(status);
  fireEvent.click(save);
  await waitFor(() => expect(requests('put')).toHaveLength(1));
  expect(requests('put').filter(c => c.url?.endsWith('/status'))).toHaveLength(1);
  expect(requests('put').filter(c => c.url?.endsWith('/management'))).toHaveLength(0);
});

it('the cancellation confirmation cannot be confirmed while another parent action is pending', async () => {
  mock.tasks.items[0].assignedTo = { id: 'fictional-user', displayName: 'Руководитель' };
  mock.server.user = { ...testUser, id: 'fictional-user', roles: ['Manager', 'Admin'] };
  const gate = deferred(); mock.tasks.beforeStatus = () => gate.promise; open();
  await screen.findByRole('heading', { name: testWorkTask.title });
  await userEvent.click(screen.getByRole('button', { name: 'Отменить поручение' }));
  await screen.findByRole('dialog');
  // Another parent action of the same assignment starts while the confirmation is open.
  fireEvent.click(screen.getByRole('button', { name: 'Взять в работу' }));
  await waitFor(() => expect((screen.getByRole('button', { name: 'Подтвердить отмену' }) as HTMLButtonElement).disabled).toBe(true));
  fireEvent.click(screen.getByRole('button', { name: 'Подтвердить отмену' }));
  await waitFor(() => expect(cancellation()).toHaveLength(0));
  await act(async () => gate.resolve());
});

it('a failed background read keeps the card, the manager draft and its version', async () => {
  open(); await screen.findByRole('heading', { name: testWorkTask.title });
  await pick('Приоритет поручения', 'Критический');
  // A background read fails with a server error: the card and the unsent input of the manager stay.
  mock.tasks.readError = httpError(500);
  await act(async () => { focusManager.setFocused(false); focusManager.setFocused(true); });
  await screen.findByText('Не удалось загрузить данные. Повторите запрос.');
  expect(screen.getByRole('heading', { name: testWorkTask.title })).toBeTruthy();
  expect(screen.getByRole('combobox', { name: 'Приоритет поручения' }).closest('.ant-select')?.textContent).toContain('Критический');
  expect((screen.getByRole('button', { name: 'Сохранить параметры' }) as HTMLButtonElement).disabled).toBe(true);
  // The next successful background read brings a foreign change of the deadline and the version.
  mock.tasks.readError = null;
  mock.tasks.items[0].dueDate = '2026-12-24'; mock.tasks.items[0].version = 77;
  await act(async () => { focusManager.setFocused(false); focusManager.setFocused(true); });
  await waitFor(() => expect(screen.getByText('24.12.2026')).toBeTruthy());
  // The draft of the manager is still his own: the request carries the version the draft started with.
  await userEvent.click(screen.getByRole('button', { name: 'Сохранить параметры' }));
  await waitFor(() => expect(management()).toHaveLength(1));
  const body = JSON.parse(management()[0].data);
  expect(body.version).toBe(42); expect(body.priority).toBe('Critical'); expect(body.dueDate).toBe(testWorkTask.dueDate);
});

it('an unknown parent outcome and a failed explicit refresh keep the block and the manager draft', async () => {
  mock.tasks.managementError = new AxiosError('Network timeout'); open();
  await screen.findByRole('heading', { name: testWorkTask.title });
  await pick('Приоритет поручения', 'Критический');
  await userEvent.click(screen.getByRole('button', { name: 'Сохранить параметры' }));
  await screen.findByText(/Результат изменения неизвестен/);
  expect((screen.getByRole('button', { name: 'Сохранить параметры' }) as HTMLButtonElement).disabled).toBe(true);
  // A failed explicit refresh neither releases the block nor drops the unsent input.
  mock.tasks.readError = httpError(500);
  await userEvent.click(screen.getByRole('button', { name: 'Обновить данные' }));
  await screen.findByText('Не удалось загрузить данные. Повторите запрос.');
  expect((screen.getByRole('button', { name: 'Сохранить параметры' }) as HTMLButtonElement).disabled).toBe(true);
  expect(screen.getByRole('combobox', { name: 'Приоритет поручения' }).closest('.ant-select')?.textContent).toContain('Критический');
  expect(screen.queryByText(/Результат изменения неизвестен/)).toBeTruthy();
  // A successful explicit refresh releases the block.
  mock.tasks.readError = null; mock.tasks.managementError = null;
  await userEvent.click(screen.getByRole('button', { name: 'Обновить данные' }));
  await waitFor(() => expect((screen.getByRole('button', { name: 'Сохранить параметры' }) as HTMLButtonElement).disabled).toBe(false));
});

it('a dirty draft keeps its own version when a background read brings a foreign change', async () => {
  open(); await screen.findByRole('heading', { name: testWorkTask.title });
  await pick('Приоритет поручения', 'Критический');
  const gate = deferred(); mock.tasks.beforeRead = () => gate.promise;
  await act(async () => { focusManager.setFocused(false); focusManager.setFocused(true); });
  mock.tasks.items[0].dueDate = '2026-12-24'; mock.tasks.items[0].version = 77;
  await act(async () => gate.resolve());
  await userEvent.click(screen.getByRole('button', { name: 'Сохранить параметры' }));
  await waitFor(() => expect(management()).toHaveLength(1));
  const body = JSON.parse(management()[0].data);
  // The draft is sent with the version it was started with, so the foreign change is not overwritten silently.
  expect(body.version).toBe(42); expect(body.priority).toBe('Critical'); expect(body.dueDate).toBe(testWorkTask.dueDate);
  await screen.findByText(/Поручение изменилось/);
});

it('the current inactive assignee keeps a readable label and does not block the other fields', async () => {
  mock.tasks.assignees = []; open();
  await screen.findByRole('heading', { name: testWorkTask.title });
  expect(screen.getByText('Текущий исполнитель: IT-специалист')).toBeTruthy();
  await pick('Приоритет поручения', 'Критический');
  await userEvent.click(screen.getByRole('button', { name: 'Сохранить параметры' }));
  await screen.findByText('Параметры поручения сохранены.');
  expect(JSON.parse(management()[0].data)).toEqual({ priority: 'Critical', dueDate: testWorkTask.dueDate, assignedToId: 'admin-1', version: 42 });
});

it('a late management response after logout cannot write the private cache', async () => {
  const gate = deferred(); mock.tasks.beforeManagement = () => gate.promise; const view = open();
  await screen.findByRole('heading', { name: testWorkTask.title });
  await userEvent.click(screen.getByRole('button', { name: 'Сохранить параметры' }));
  await waitFor(() => expect(management()).toHaveLength(1));
  const signal = management()[0].signal!;
  await act(async () => { await clearPrivateQueries(view.client); mock.server.user = null; view.client.setQueryData(currentUserKey, null); });
  await screen.findByRole('heading', { name: 'Вход в систему' });
  await waitFor(() => expect(signal.aborted).toBe(true));
  await act(async () => gate.resolve());
  expect(screen.queryByText('Параметры поручения сохранены.')).toBeNull();
  expect(view.client.getQueriesData({ queryKey: ['work-tasks'] })).toHaveLength(0);
});

it('comments are readable, paginated on the server and added with a fresh token', async () => {
  open(); await screen.findByRole('heading', { name: testWorkTask.title });
  expect(await screen.findByText('Комментариев пока нет.')).toBeTruthy();
  fireEvent.change(screen.getByRole('textbox', { name: 'Текст комментария' }), { target: { value: 'Проверка связи' } });
  await userEvent.click(screen.getByRole('button', { name: 'Отправить' }));
  await screen.findByText('Комментарий добавлен');
  expect(comments()).toHaveLength(1); expect(JSON.parse(comments()[0].data)).toEqual({ text: 'Проверка связи' });
  expect(comments()[0].headers?.['X-CSRF-TOKEN']).toBe('user-csrf');
  await screen.findByText('Проверка связи');
  const reads = requests('get').filter(c => c.url?.endsWith('/comments'));
  expect(reads.at(-1)?.params).toEqual({ page: 1, pageSize: 20 });
});

it('an unknown comment outcome is not repeated automatically and requires an explicit list check', async () => {
  mock.tasks.commentError = new AxiosError('Network timeout'); open();
  await screen.findByRole('heading', { name: testWorkTask.title });
  fireEvent.change(screen.getByRole('textbox', { name: 'Текст комментария' }), { target: { value: 'Проверка связи' } });
  await userEvent.click(screen.getByRole('button', { name: 'Отправить' }));
  await screen.findByText(/Результат отправки неизвестен/);
  expect((screen.getByRole('button', { name: 'Отправить' }) as HTMLButtonElement).disabled).toBe(true);
  expect(comments()).toHaveLength(1);
  mock.tasks.commentError = null;
  await userEvent.click(screen.getByRole('button', { name: 'Проверить список комментариев' }));
  await waitFor(() => expect((screen.getByRole('button', { name: 'Отправить' }) as HTMLButtonElement).disabled).toBe(false));
  expect(comments()).toHaveLength(1);
});

it('an unknown comment outcome blocks a forced form submit and a failed check keeps the block', async () => {
  mock.tasks.commentError = new AxiosError('Network timeout'); open();
  await screen.findByRole('heading', { name: testWorkTask.title });
  fireEvent.change(screen.getByRole('textbox', { name: 'Текст комментария' }), { target: { value: 'Проверка связи' } });
  await userEvent.click(screen.getByRole('button', { name: 'Отправить' }));
  await screen.findByText(/Результат отправки неизвестен/);
  expect((screen.getByRole('button', { name: 'Отправить' }) as HTMLButtonElement).disabled).toBe(true);
  expect(comments()).toHaveLength(1);
  // A forced form submission must not repeat the request while the outcome is unknown.
  const form = screen.getByRole('textbox', { name: 'Текст комментария' }).closest('form')!;
  fireEvent.submit(form);
  await waitFor(() => expect(comments()).toHaveLength(1));
  // A failed explicit check keeps the block.
  mock.tasks.commentsError = httpError(500);
  await userEvent.click(screen.getByRole('button', { name: 'Проверить список комментариев' }));
  await screen.findByText('Не удалось загрузить данные. Повторите запрос.');
  expect((screen.getByRole('button', { name: 'Отправить' }) as HTMLButtonElement).disabled).toBe(true);
  // A successful explicit check of the first page releases the block.
  mock.tasks.commentsError = null;
  await userEvent.click(screen.getByRole('button', { name: 'Проверить список комментариев' }));
  await waitFor(() => expect((screen.getByRole('button', { name: 'Отправить' }) as HTMLButtonElement).disabled).toBe(false));
  expect(comments()).toHaveLength(1);
});

it('a double submit sends a single comment', async () => {
  const gate = deferred(); mock.tasks.beforeComment = () => gate.promise; open();
  await screen.findByRole('heading', { name: testWorkTask.title });
  fireEvent.change(screen.getByRole('textbox', { name: 'Текст комментария' }), { target: { value: 'Проверка связи' } });
  const button = screen.getByRole('button', { name: 'Отправить' });
  await userEvent.dblClick(button);
  await waitFor(() => expect(comments()).toHaveLength(1));
  await act(async () => gate.resolve());
  await screen.findByText('Комментарий добавлен');
  expect(comments()).toHaveLength(1);
});

it('a comment never changes the assignment version and invalidates only the comments', async () => {
  const view = open(); await screen.findByRole('heading', { name: testWorkTask.title });
  const spy = vi.spyOn(view.client, 'invalidateQueries');
  fireEvent.change(screen.getByRole('textbox', { name: 'Текст комментария' }), { target: { value: 'Проверка связи' } });
  await userEvent.click(screen.getByRole('button', { name: 'Отправить' }));
  await screen.findByText('Комментарий добавлен');
  const keys = spy.mock.calls.map(([options]) => options?.queryKey ?? []);
  expect(keys.some(key => key[0] === 'work-tasks' && key[1] === 'comments')).toBe(true);
  expect(keys.every(key => !(key[0] === 'work-tasks' && key[1] === 'detail'))).toBe(true);
  expect(mock.tasks.items[0].version).toBe(42);
});

it('the history shows the typed events and explains that older changes were not stored', async () => {
  open(); await screen.findByRole('heading', { name: testWorkTask.title });
  expect(await screen.findByText(/Ретроспективные события не восстанавливаются/)).toBeTruthy();
  await pick('Приоритет поручения', 'Критический');
  await userEvent.click(screen.getByRole('button', { name: 'Сохранить параметры' }));
  await screen.findByText('Параметры поручения сохранены.');
  expect(await screen.findByText('Приоритет: Высокий → Критический')).toBeTruthy();
});

it('the history is readable by the assigned admin and never exposes identity secrets', async () => {
  mock.server.user = { ...testUser, id: 'admin-1', roles: ['Admin'] }; open();
  await screen.findByRole('heading', { name: testWorkTask.title });
  await screen.findByText('История изменений');
  expect(document.body.textContent).not.toContain('passwordHash');
  expect(document.body.textContent).not.toContain('securityStamp');
});
