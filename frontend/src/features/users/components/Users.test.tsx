import { act, render, screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { ConfigProvider } from 'antd';
import ruRU from 'antd/locale/ru_RU';
import { MemoryRouter, useNavigate } from 'react-router-dom';
import { AxiosError } from 'axios';
import { beforeEach, expect, it, vi } from 'vitest';
import { AppRoutes } from '../../../app/router/AppRouter';
import { currentUserKey } from '../../auth/hooks/useCurrentUser';
import { httpError, testUser } from '../../../test/authServer';
import { adminUser, mockUsersServer, staffUser, testTemporaryPassword } from '../../../test/usersServer';
import { userKeys } from '../hooks/useUsers';

let mock: ReturnType<typeof mockUsersServer>;
beforeEach(() => { mock = mockUsersServer(); });

function Navigation() {
  const navigate = useNavigate();
  return <button onClick={() => navigate('/tickets')}>Тестовый переход</button>;
}

function openApp() {
  const client = new QueryClient({ defaultOptions: { queries: { retry: false }, mutations: { retry: 3 } } });
  const view = render(<ConfigProvider locale={ruRU} theme={{ token: { motion: false } }}>
    <QueryClientProvider client={client}><MemoryRouter initialEntries={['/users']}>
      <AppRoutes /><Navigation />
    </MemoryRouter></QueryClientProvider>
  </ConfigProvider>);
  return { client, ...view };
}

async function row() { return screen.findByRole('row', { name: new RegExp(staffUser.userName) }); }
async function chooseAction(name: string) {
  await userEvent.click(within(await row()).getByRole('button', { name: `Действия: ${staffUser.userName}` }));
  await userEvent.click(await screen.findByText(name, { selector: '.ant-dropdown-menu-title-content' }));
  return screen.findByRole('dialog');
}
async function createForm() {
  await userEvent.click(await screen.findByRole('button', { name: 'Добавить сотрудника' }));
  return screen.findByRole('dialog');
}
async function fillCreate(dialog: HTMLElement) {
  await userEvent.type(within(dialog).getByLabelText('Логин'), 'fictional-new');
  await userEvent.type(within(dialog).getByLabelText('Имя сотрудника'), 'Новый вымышленный');
  await userEvent.click(within(dialog).getByLabelText('Преподаватель'));
}
function posts(kind?: string) {
  return mock.transport.mock.calls.map(([config]) => config).filter(config => config.method !== 'get'
    && config.url?.startsWith('/users') && (!kind || config.url.endsWith(kind)));
}
function deferred() {
  let resolve!: () => void;
  const promise = new Promise<void>(done => { resolve = done; });
  return { promise, resolve };
}

it.each([['Admin'], ['Admin', 'Teacher']])('allows Admin role combination %j and shows both assigned roles', async (...roles) => {
  mock.server.user = { ...testUser, roles };
  openApp();
  expect(await screen.findByRole('link', { name: 'Сотрудники' })).toBeTruthy();
  expect(await row()).toBeTruthy();
  const adminRow = screen.getByRole('row', { name: /fictional .*Тестовый сотрудник/ });
  expect(within(adminRow).getByText('IT-специалист')).toBeTruthy();
  expect(within(adminRow).getByText('Преподаватель')).toBeTruthy();
});

it.each([['Teacher'], ['Manager'], ['Teacher', 'Manager']])('denies non-Admin role combination %j without fetching employees', async (...roles) => {
  mock.server.user = { ...testUser, roles };
  openApp();
  await screen.findByText('Доступ запрещён');
  expect(screen.queryByRole('link', { name: 'Сотрудники' })).toBeNull();
  expect(screen.queryByText(staffUser.displayName)).toBeNull();
  expect(mock.transport.mock.calls.some(([config]) => config.url?.startsWith('/users'))).toBe(false);
});

it('preserves anonymous redirection and required-password precedence on /users', async () => {
  mock.server.user = null;
  const view = openApp();
  await screen.findByRole('heading', { name: 'Вход в систему' });
  view.unmount();
  mock.server.user = { ...testUser, mustChangePassword: true };
  openApp();
  await screen.findByRole('heading', { name: 'Смените временный пароль' });
  expect(screen.queryByRole('button', { name: 'Добавить сотрудника' })).toBeNull();
  expect(mock.transport.mock.calls.some(([config]) => config.url === '/users')).toBe(false);
});

it('does not reveal employees or log out on a failed initial session check', async () => {
  mock.server.meError = new AxiosError('Network Error');
  openApp();
  await screen.findByText(/Не удалось связаться с сервером/);
  expect(screen.queryByText(staffUser.displayName)).toBeNull();
  expect(screen.queryByRole('heading', { name: 'Вход в систему' })).toBeNull();
});

it('shows loading, then an empty state and a filtered no-results state', async () => {
  const pending = deferred();
  mock.users.users = [];
  mock.users.beforeRequest = () => pending.promise;
  openApp();
  expect(await screen.findByText('Загружаем сотрудников…')).toBeTruthy();
  await act(async () => pending.resolve());
  expect(await screen.findByText('Сотрудников пока нет')).toBeTruthy();
  await userEvent.type(screen.getByLabelText('Поиск сотрудников'), 'missing');
  expect(await screen.findByText('Сотрудники не найдены')).toBeTruthy();
});

it('can retry a list network error without losing the authenticated session', async () => {
  mock.users.error = new AxiosError('Network Error');
  const { client } = openApp();
  await screen.findByText(/Не удалось загрузить сотрудников/);
  expect(client.getQueryData(currentUserKey)).toEqual(testUser);
  mock.users.error = null;
  await userEvent.click(screen.getByRole('button', { name: 'Повторить' }));
  await row();
});

// The employee list of the pagination, search and filter scenarios. The scenarios stay separate
// so that every one of them remains meaningful on its own and finishes inside the default test timeout.
function manyUsers() {
  return Array.from({ length: 45 }, (_, i) => ({ ...staffUser, id: `user-${i}`, userName: `teacher-${i}`, displayName: `Сотрудник ${i}` }));
}

it('uses server pagination and the supported page sizes', async () => {
  mock.users.users = manyUsers();
  openApp();
  await screen.findByText('Сотрудник 0');
  await userEvent.click(screen.getByTitle('2'));
  await screen.findByText('Сотрудник 20');
  expect(mock.transport.mock.lastCall![0].params).toMatchObject({ page: 2, pageSize: 20 });
  // Ant Design's page-size control offers only the server-supported values.
  await userEvent.click(screen.getByLabelText('размер страницы'));
  await userEvent.click(screen.getByText('100 / стр.', { selector: '.ant-select-item-option-content' }));
  await waitFor(() => expect(mock.transport.mock.lastCall![0].params).toMatchObject({ page: 1, pageSize: 100 }));
});

it('debounces the search and resets the page to the first one', async () => {
  mock.users.users = manyUsers();
  openApp();
  await screen.findByText('Сотрудник 0');
  await userEvent.click(screen.getByTitle('2'));
  await screen.findByText('Сотрудник 20');
  await userEvent.type(screen.getByLabelText('Поиск сотрудников'), 'teacher-1');
  await waitFor(() => expect(mock.transport.mock.lastCall![0].params).toMatchObject({ page: 1, search: 'teacher-1' }));
  await userEvent.clear(screen.getByLabelText('Поиск сотрудников'));
  await screen.findByText('Сотрудник 0');
});

it('resets the page for the role and the activity filters', async () => {
  mock.users.users = manyUsers();
  openApp();
  await screen.findByText('Сотрудник 0');
  await userEvent.click(screen.getByTitle('2'));
  await screen.findByText('Сотрудник 20');
  await userEvent.click(screen.getByLabelText('Фильтр по роли'));
  await userEvent.click(screen.getByText('Преподаватель', { selector: '.ant-select-item-option-content' }));
  await waitFor(() => expect(mock.transport.mock.lastCall![0].params).toMatchObject({ page: 1, role: 'Teacher' }));
  await userEvent.click(screen.getByTitle('2'));
  await screen.findByText('Сотрудник 20');
  await userEvent.click(screen.getByLabelText('Фильтр по активности'));
  await userEvent.click(screen.getByText('Отключённые', { selector: '.ant-select-item-option-content' }));
  await waitFor(() => expect(mock.transport.mock.lastCall![0].params).toMatchObject({ page: 1, role: 'Teacher', isActive: false }));
});

it('cancels an obsolete search so its late response cannot overwrite the current results', async () => {
  const pending = deferred();
  let oldSignal: AbortSignal | undefined;
  mock.users.beforeRequest = async config => {
    if (config.params?.search === 'old') { oldSignal = config.signal as AbortSignal; await pending.promise; }
  };
  openApp();
  await row();
  const input = screen.getByLabelText('Поиск сотрудников');
  await userEvent.type(input, 'old');
  await waitFor(() => expect(oldSignal).toBeTruthy());
  await userEvent.clear(input);
  await userEvent.type(input, staffUser.userName);
  await row();
  expect(oldSignal?.aborted).toBe(true);
  await act(async () => pending.resolve());
  expect(await row()).toBeTruthy();
});

it('loads details from GET by ID, supports refresh, and handles a missing employee', async () => {
  openApp();
  await userEvent.click(within(await row()).getByRole('button', { name: 'Сведения' }));
  const drawer = await screen.findByRole('dialog');
  expect(await within(drawer).findByText(staffUser.displayName)).toBeTruthy();
  expect(mock.transport.mock.calls.some(([config]) => config.url === `/users/${staffUser.id}`)).toBe(true);
  mock.users.users = [adminUser];
  await userEvent.click(within(drawer).getByRole('button', { name: 'Обновить' }));
  expect(await within(drawer).findByText(/Сотрудник не найден/)).toBeTruthy();
  expect(within(drawer).queryByText(staffUser.displayName)).toBeNull();
});

it('validates create fields, sends only allowed data, and shows a transient masked password', async () => {
  const { client } = openApp();
  const dialog = await createForm();
  expect(within(dialog).queryByText('Admin')).toBeNull();
  expect(within(dialog).queryByLabelText('Пароль')).toBeNull();
  await userEvent.click(within(dialog).getByRole('button', { name: 'Сохранить' }));
  await within(dialog).findByText('Введите логин');
  expect(posts()).toHaveLength(0);
  await fillCreate(dialog);
  await userEvent.click(within(dialog).getByLabelText('Руководитель'));
  await userEvent.click(within(dialog).getByRole('button', { name: 'Сохранить' }));
  const password = await screen.findByLabelText('Временный пароль сотрудника') as HTMLInputElement;
  expect(password.type).toBe('password');
  expect(password.value).toBe(testTemporaryPassword);
  expect(JSON.parse(posts()[0].data)).toEqual({ userName: 'fictional-new', displayName: 'Новый вымышленный', roles: ['Teacher', 'Manager'] });
  expect(posts()[0].headers?.['X-CSRF-TOKEN']).toBe('user-csrf');
  expect(JSON.stringify(client.getQueryCache().getAll().map(query => query.state))).not.toContain(testTemporaryPassword);
  expect(JSON.stringify(client.getMutationCache().getAll().map(mutation => mutation.state))).not.toContain(testTemporaryPassword);
  expect(JSON.stringify({ ...localStorage, ...sessionStorage })).not.toContain(testTemporaryPassword);
  await userEvent.click(screen.getByRole('button', { name: 'Показать пароль' }));
  expect(password.type).toBe('text');
  const copy = vi.fn().mockResolvedValue(undefined);
  const clipboard = Object.getOwnPropertyDescriptor(navigator, 'clipboard');
  Object.defineProperty(navigator, 'clipboard', { configurable: true, value: { writeText: copy } });
  expect(copy).not.toHaveBeenCalled();
  await userEvent.click(screen.getByRole('button', { name: 'Скопировать' }));
  expect(copy).toHaveBeenCalledWith(testTemporaryPassword);
  if (clipboard) Object.defineProperty(navigator, 'clipboard', clipboard);
  else Reflect.deleteProperty(navigator, 'clipboard');
  await userEvent.click(screen.getByRole('button', { name: 'Закрыть и удалить пароль' }));
  expect(screen.queryByLabelText('Временный пароль сотрудника')).toBeNull();
  await createForm();
  expect(screen.queryByLabelText('Временный пароль сотрудника')).toBeNull();
  expect(await screen.findByText('Новый вымышленный', { selector: 'td' })).toBeTruthy();
});

it.each([400, 409])('keeps the create form open on HTTP %i and never claims success', async status => {
  openApp();
  const dialog = await createForm();
  await fillCreate(dialog);
  mock.users.error = httpError(status);
  await userEvent.click(within(dialog).getByRole('button', { name: 'Сохранить' }));
  await within(dialog).findByText(status === 409 ? /состояние недопустимо/ : /Сервер отклонил данные/);
  expect(screen.queryByText('Изменения сохранены')).toBeNull();
  expect(screen.queryByLabelText('Временный пароль сотрудника')).toBeNull();
  expect(posts()).toHaveLength(1);
});

it('blocks duplicate create submits and does not replay an ambiguous network failure', async () => {
  const pending = deferred();
  openApp();
  const dialog = await createForm();
  await fillCreate(dialog);
  mock.users.beforeRequest = async config => { if (config.method === 'post') await pending.promise; };
  await userEvent.dblClick(within(dialog).getByRole('button', { name: 'Сохранить' }));
  expect(posts()).toHaveLength(1);
  mock.users.error = new AxiosError('Network Error');
  await act(async () => pending.resolve());
  await within(dialog).findByText(/Результат операции неизвестен/);
  expect(posts()).toHaveLength(1);
  expect(screen.queryByText('Изменения сохранены')).toBeNull();
});

it('edits only profile fields, refreshes the list, and uses a separate roles operation', async () => {
  openApp();
  let dialog = await chooseAction('Редактировать');
  const name = await within(dialog).findByLabelText('Имя сотрудника');
  expect((name as HTMLInputElement).value).toBe(staffUser.displayName);
  expect(within(dialog).queryByLabelText('Преподаватель')).toBeNull();
  await userEvent.clear(name);
  await userEvent.type(name, 'Обновлённое имя');
  await userEvent.click(within(dialog).getByRole('button', { name: 'Сохранить' }));
  await screen.findByText('Обновлённое имя', { selector: 'td' });
  expect(JSON.parse(posts()[0].data)).toEqual({ userName: staffUser.userName, displayName: 'Обновлённое имя' });
  dialog = await chooseAction('Изменить роли');
  await within(dialog).findByLabelText('Руководитель');
  await userEvent.click(within(dialog).getByLabelText('Руководитель'));
  await userEvent.click(within(dialog).getByRole('button', { name: 'Сохранить' }));
  await waitFor(async () => expect(within(await row()).getByText('Руководитель')).toBeTruthy());
  expect(JSON.parse(posts('/roles')[0].data)).toEqual({ roles: ['Teacher', 'Manager'] });
  dialog = await chooseAction('Изменить роли');
  await userEvent.click(await within(dialog).findByLabelText('Преподаватель'));
  await userEvent.click(within(dialog).getByRole('button', { name: 'Сохранить' }));
  await waitFor(async () => expect(within(await row()).queryByText('Преподаватель')).toBeNull());
  expect(JSON.parse(posts('/roles')[1].data)).toEqual({ roles: ['Manager'] });
});

it('validates a nonempty role set and offers explicit reload on edit conflict', async () => {
  openApp();
  let dialog = await chooseAction('Изменить роли');
  await userEvent.click(await within(dialog).findByLabelText('Преподаватель'));
  await userEvent.click(within(dialog).getByRole('button', { name: 'Сохранить' }));
  await within(dialog).findByText('Выберите хотя бы одну роль');
  expect(posts()).toHaveLength(0);
  await userEvent.click(within(dialog).getByRole('button', { name: 'Отмена' }));
  dialog = await chooseAction('Редактировать');
  await within(dialog).findByLabelText('Имя сотрудника');
  mock.users.error = httpError(409);
  await userEvent.click(within(dialog).getByRole('button', { name: 'Сохранить' }));
  await within(dialog).findByText(/запись изменена/);
  expect(posts()).toHaveLength(1);
  mock.users.error = null;
  mock.users.users[1].displayName = 'Имя с сервера';
  await userEvent.click(within(dialog).getByRole('button', { name: 'Загрузить актуальные данные' }));
  await waitFor(() => expect((screen.getByLabelText('Имя сотрудника') as HTMLInputElement).value).toBe('Имя с сервера'));
});

it.each([['Admin'], ['Admin', 'Teacher']])('protects every Admin account with roles %j', async (...roles) => {
  mock.users.users[1].roles = roles as UserResponseRoles;
  openApp();
  const protectedRow = await row();
  expect(within(protectedRow).getByText('Аккаунт Admin защищён')).toBeTruthy();
  expect(within(protectedRow).queryByRole('button', { name: /Действия/ })).toBeNull();
  expect(posts()).toHaveLength(0);
});
type UserResponseRoles = typeof staffUser.roles;

it('rechecks Admin protection when a record changed since the list was loaded', async () => {
  openApp();
  await row();
  mock.users.users[1].roles = ['Admin', 'Teacher'];
  const dialog = await chooseAction('Редактировать');
  await within(dialog).findByText(/Учётная запись Admin защищена/);
  expect(within(dialog).queryByRole('button', { name: 'Сохранить' })).toBeNull();
});

it('confirms disable, permits cancellation, then enables with updated list status', async () => {
  openApp();
  let dialog = await chooseAction('Отключить');
  await within(dialog).findByText(/Сервер отзовёт все существующие сессии/);
  await userEvent.click(within(dialog).getByRole('button', { name: 'Отмена' }));
  expect(posts()).toHaveLength(0);
  dialog = await chooseAction('Отключить');
  await userEvent.click(await within(dialog).findByRole('button', { name: 'Подтвердить' }));
  await waitFor(async () => expect(within(await row()).getByText('Отключён')).toBeTruthy());
  dialog = await chooseAction('Включить');
  await within(dialog).findByText(/Старые сессии не восстановятся/);
  await userEvent.click(within(dialog).getByRole('button', { name: 'Подтвердить' }));
  await waitFor(async () => expect(within(await row()).getByText('Активен')).toBeTruthy());
  expect(posts().map(config => config.url)).toEqual([`/users/${staffUser.id}/disable`, `/users/${staffUser.id}/enable`]);
});

it('keeps a failed disable visible without changing status or automatically retrying', async () => {
  openApp();
  const dialog = await chooseAction('Отключить');
  await within(dialog).findByRole('button', { name: 'Подтвердить' });
  mock.users.error = httpError(409);
  await userEvent.click(within(dialog).getByRole('button', { name: 'Подтвердить' }));
  await within(dialog).findByText(/состояние недопустимо/);
  expect(within(await row()).getByText('Активен')).toBeTruthy();
  expect(posts()).toHaveLength(1);
});

it('confirms reset, uses fresh CSRF, never caches the password, and destroys it on logout', async () => {
  const { client } = openApp();
  let dialog = await chooseAction('Сбросить пароль');
  await within(dialog).findByText(/Прежний пароль и все сессии будут отозваны/);
  await userEvent.click(within(dialog).getByRole('button', { name: 'Отмена' }));
  expect(posts()).toHaveLength(0);
  dialog = await chooseAction('Сбросить пароль');
  await userEvent.click(await within(dialog).findByRole('button', { name: 'Подтвердить' }));
  await screen.findByLabelText('Временный пароль сотрудника');
  expect(posts('/reset-password')).toHaveLength(1);
  expect(posts()[0].headers?.['X-CSRF-TOKEN']).toBe('user-csrf');
  expect(JSON.stringify(client.getMutationCache().getAll().map(mutation => mutation.state))).not.toContain(testTemporaryPassword);
  expect(JSON.stringify(client.getQueryCache().getAll().map(query => query.state))).not.toContain(testTemporaryPassword);
  await userEvent.click(screen.getByRole('button', { name: 'Закрыть и удалить пароль' }));
  expect(screen.queryByLabelText('Временный пароль сотрудника')).toBeNull();
  dialog = await chooseAction('Сбросить пароль');
  await userEvent.click(await within(dialog).findByRole('button', { name: 'Подтвердить' }));
  await screen.findByLabelText('Временный пароль сотрудника');
  await userEvent.click(screen.getByRole('button', { name: 'Меню пользователя' }));
  await userEvent.click(await screen.findByText('Выйти'));
  await screen.findByRole('heading', { name: 'Вход в систему' });
  expect(screen.queryByLabelText('Временный пароль сотрудника')).toBeNull();
  expect(client.getQueriesData({ queryKey: userKeys.all })).toHaveLength(0);
  expect(mock.server.logoutCalls).toBe(1);
});

it('cancels Users queries on actual logout and never restores a late reset response', async () => {
  const pending = deferred();
  const { client } = openApp();
  const dialog = await chooseAction('Сбросить пароль');
  await within(dialog).findByRole('button', { name: 'Подтвердить' });
  let signal: AbortSignal | undefined;
  mock.users.beforeRequest = async config => { if (config.method === 'post') { signal = config.signal as AbortSignal; await pending.promise; } };
  await userEvent.click(within(dialog).getByRole('button', { name: 'Подтвердить' }));
  await waitFor(() => expect(signal).toBeTruthy());
  await userEvent.click(screen.getByRole('button', { name: 'Меню пользователя' }));
  await userEvent.click(await screen.findByText('Выйти'));
  await screen.findByRole('heading', { name: 'Вход в систему' });
  expect(signal?.aborted).toBe(true);
  await act(async () => pending.resolve());
  expect(screen.queryByLabelText('Временный пароль сотрудника')).toBeNull();
  expect(client.getQueryCache().getAll().map(query => query.queryKey)).toEqual([currentUserKey]);
});

it.each([409, undefined])('does not replay reset after rejection or loss of response (%s)', async status => {
  openApp();
  const dialog = await chooseAction('Сбросить пароль');
  await within(dialog).findByRole('button', { name: 'Подтвердить' });
  mock.users.error = status ? httpError(status) : new AxiosError('Network Error');
  await userEvent.click(within(dialog).getByRole('button', { name: 'Подтвердить' }));
  await within(dialog).findByText(status ? /состояние недопустимо/ : /Результат операции неизвестен/);
  await waitFor(() => expect(posts()).toHaveLength(1));
  expect(screen.queryByLabelText('Временный пароль сотрудника')).toBeNull();
});

it('aborts a pending reset on navigation and ignores a late secret response', async () => {
  const pending = deferred();
  const { client } = openApp();
  const dialog = await chooseAction('Сбросить пароль');
  await within(dialog).findByRole('button', { name: 'Подтвердить' });
  let signal: AbortSignal | undefined;
  mock.users.beforeRequest = async config => { if (config.method === 'post') { signal = config.signal as AbortSignal; await pending.promise; } };
  await userEvent.click(within(dialog).getByRole('button', { name: 'Подтвердить' }));
  await waitFor(() => expect(signal).toBeTruthy());
  await userEvent.click(screen.getByRole('button', { name: 'Тестовый переход' }));
  expect(signal?.aborted).toBe(true);
  await act(async () => pending.resolve());
  await screen.findByRole('heading', { name: 'Все заявки' });
  expect(screen.queryByLabelText('Временный пароль сотрудника')).toBeNull();
  expect(JSON.stringify(client.getMutationCache().getAll().map(mutation => mutation.state))).not.toContain(testTemporaryPassword);
});

it.each([401, 403])('handles Users HTTP %i with correct session semantics', async status => {
  mock.users.error = httpError(status);
  const { client } = openApp();
  if (status === 401) {
    await screen.findByRole('heading', { name: 'Вход в систему' });
    expect(client.getQueryData(currentUserKey)).toBeNull();
    expect(client.getQueriesData({ queryKey: userKeys.all })).toHaveLength(0);
  } else {
    await screen.findByText(/Доступ запрещён. Недостаточно прав/);
    expect(client.getQueryData(currentUserKey)).toEqual(testUser);
  }
  expect(mock.transport.mock.calls.filter(([config]) => config.url === '/users')).toHaveLength(1);
});

it('rechecks /me for password_change_required and prioritizes the existing password form', async () => {
  const error = httpError(403);
  error.response!.data.code = 'password_change_required';
  mock.users.error = error;
  mock.users.beforeRequest = async () => { mock.server.user = { ...testUser, mustChangePassword: true }; };
  openApp();
  await screen.findByRole('heading', { name: 'Смените временный пароль' });
  expect(screen.queryByRole('button', { name: 'Добавить сотрудника' })).toBeNull();
  expect(mock.server.meCalls).toBe(2);
});
