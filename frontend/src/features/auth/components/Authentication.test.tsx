import { act, render, screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { ConfigProvider } from 'antd';
import { MemoryRouter, useLocation } from 'react-router-dom';
import { AxiosError } from 'axios';
import { beforeEach, expect, it } from 'vitest';
import { AppRoutes } from '../../../app/router/AppRouter';
import { currentUserKey } from '../hooks/useCurrentUser';
import { httpError, mockAuthServer, testUser } from '../../../test/authServer';

let mock: ReturnType<typeof mockAuthServer>;
beforeEach(() => { mock = mockAuthServer(); });

function Location() {
  const location = useLocation();
  return <output aria-label="Текущий путь">{location.pathname + location.search + location.hash}</output>;
}

function openApp(path = '/login', state?: unknown) {
  const client = new QueryClient({ defaultOptions: { queries: { retry: false }, mutations: { retry: false } } });
  const view = render(<ConfigProvider theme={{ token: { motion: false } }}>
    <QueryClientProvider client={client}>
      <MemoryRouter initialEntries={[{ pathname: path, state }]}>
        <AppRoutes /><Location />
      </MemoryRouter>
    </QueryClientProvider>
  </ConfigProvider>);
  return { client, ...view };
}

async function fillLogin() {
  const user = userEvent.setup();
  await user.type(await screen.findByLabelText('Логин'), 'fictional');
  await user.type(screen.getByLabelText('Пароль'), 'test-only');
  return user;
}

it('renders the login form with password visibility and validates required fields', async () => {
  openApp();
  const submit = await screen.findByRole('button', { name: 'Войти' });
  expect(screen.getByText('SchoolCRM')).toBeTruthy();
  expect(screen.getByText('Система IT-заявок и управления оборудованием')).toBeTruthy();
  expect((screen.getByLabelText('Пароль') as HTMLInputElement).type).toBe('password');
  await userEvent.click(submit);
  expect(await screen.findByText('Введите логин')).toBeTruthy();
  expect(await screen.findByText('Введите пароль')).toBeTruthy();
  expect(mock.server.loginCalls).toBe(0);
});

it('shows one generic message for incorrect credentials', async () => {
  mock.server.loginError = httpError(401);
  openApp();
  const user = await fillLogin();
  await user.click(screen.getByRole('button', { name: 'Войти' }));
  expect(await screen.findByText('Неверный логин или пароль')).toBeTruthy();
  expect(screen.getAllByRole('alert')).toHaveLength(1);
  expect(mock.server.loginCalls).toBe(1);
});

it('keeps the protected page hidden while checking the initial session', async () => {
  mock.server.user = testUser;
  let resolveMe!: () => void;
  const originalAdapter = mock.adapter.getMockImplementation()!;
  mock.adapter.mockImplementation(async config => {
    if (config.url === '/auth/me') await new Promise<void>(resolve => { resolveMe = resolve; });
    return originalAdapter(config);
  });
  openApp('/equipment');
  expect(screen.getByText('Проверяем сессию…')).toBeTruthy();
  expect(screen.queryByRole('heading', { name: 'Оборудование' })).toBeNull();
  await act(async () => resolveMe());
  expect(await screen.findByRole('heading', { name: 'Оборудование' })).toBeTruthy();
});

it('redirects an anonymous visitor and returns to the requested path after login', async () => {
  const { client } = openApp('/equipment');
  await screen.findByRole('button', { name: 'Войти' });
  expect(screen.getByLabelText('Текущий путь').textContent).toBe('/login');
  const user = await fillLogin();
  await user.click(screen.getByRole('button', { name: 'Войти' }));
  expect(await screen.findByRole('heading', { name: 'Оборудование' })).toBeTruthy();
  expect(client.getQueryData(currentUserKey)).toEqual(testUser);
  expect(mock.server.meCalls).toBe(2);
  expect(screen.getByText('IT-специалист, Преподаватель')).toBeTruthy();
  expect(screen.queryByText('Руководитель')).toBeNull();
});

it('blocks duplicate submission while the login is pending', async () => {
  let resolveLogin!: () => void;
  const originalAdapter = mock.adapter.getMockImplementation()!;
  mock.adapter.mockImplementation(async config => {
    if (config.url === '/auth/login') await new Promise<void>(resolve => { resolveLogin = resolve; });
    return originalAdapter(config);
  });
  openApp();
  const user = await fillLogin();
  await user.click(screen.getByRole('button', { name: 'Войти' }));
  await waitFor(() => expect((screen.getByLabelText('Логин') as HTMLInputElement).disabled).toBe(true));
  await user.click(screen.getByRole('button', { name: /Войти/ }));
  await act(async () => resolveLogin());
  await screen.findByText('Состояние системы');
  expect(mock.server.loginCalls).toBe(1);
});

it('reports an unconfirmed session if /me returns 401 after a successful login POST', async () => {
  const originalAdapter = mock.adapter.getMockImplementation()!;
  mock.adapter.mockImplementation(async config => {
    const response = await originalAdapter(config);
    if (config.url === '/auth/login') mock.server.user = null;
    return response;
  });
  openApp();
  const user = await fillLogin();
  await user.click(screen.getByRole('button', { name: 'Войти' }));
  await screen.findByText('Не удалось выполнить вход. Повторите попытку.');
  expect(screen.getByLabelText('Текущий путь').textContent).toBe('/login');
  expect(mock.server.loginCalls).toBe(1);
});

it('redirects an authenticated visitor from login to home', async () => {
  mock.server.user = testUser;
  openApp();
  expect(await screen.findByText('Состояние системы')).toBeTruthy();
  expect(screen.getByLabelText('Текущий путь').textContent).toBe('/');
  expect(screen.queryByLabelText('Пароль')).toBeNull();
});

it('does not redirect outside the application after login', async () => {
  openApp('/login', { from: '//evil.example' });
  const user = await fillLogin();
  await user.click(screen.getByRole('button', { name: 'Войти' }));
  await screen.findByText('Состояние системы');
  expect(screen.getByLabelText('Текущий путь').textContent).toBe('/');
});

it('restores the session from the server after remount with a fresh Query cache', async () => {
  mock.server.user = testUser;
  const view = openApp('/tasks');
  await screen.findByRole('heading', { name: 'Назначенные мне' });
  view.unmount();
  const next = openApp('/tasks');
  await screen.findByRole('heading', { name: 'Назначенные мне' });
  expect(next.client.getQueryData(currentUserKey)).toEqual(testUser);
  expect(mock.server.meCalls).toBe(2);
});

it('shows a retry state on connection failure instead of redirecting to login', async () => {
  mock.server.meError = new AxiosError('Network Error');
  openApp('/tasks');
  await screen.findByText(/Не удалось связаться с сервером/);
  expect(screen.getByLabelText('Текущий путь').textContent).toBe('/tasks');
  expect(screen.queryByLabelText('Пароль')).toBeNull();
  expect(mock.server.meCalls).toBe(1);
  mock.server.meError = null;
  await userEvent.click(screen.getByRole('button', { name: 'Повторить' }));
  await screen.findByLabelText('Логин');
});

it('preserves the cached identity on a temporary session-check failure', async () => {
  mock.server.user = testUser;
  const { client } = openApp('/tasks');
  await screen.findByRole('heading', { name: 'Назначенные мне' });
  mock.server.meError = new AxiosError('Network Error');
  await act(async () => { await client.refetchQueries({ queryKey: currentUserKey }); });
  await screen.findByText(/Не удалось связаться с сервером/);
  expect(client.getQueryData(currentUserKey)).toEqual(testUser);
  expect(screen.getByLabelText('Текущий путь').textContent).toBe('/tasks');
  mock.server.meError = null;
  await userEvent.click(screen.getByRole('button', { name: 'Повторить' }));
  await screen.findByRole('heading', { name: 'Назначенные мне' });
});

it('keeps 403 separate from an anonymous session', async () => {
  mock.server.meError = httpError(403);
  openApp('/equipment');
  await screen.findByText(/Доступ запрещён/);
  expect(screen.getByLabelText('Текущий путь').textContent).toBe('/equipment');
});

it('clears all private queries and cancels in-flight work on logout', async () => {
  mock.server.user = testUser;
  const { client } = openApp('/tasks');
  await screen.findByRole('heading', { name: 'Назначенные мне' });
  client.setQueryData(['private', 'previous-user'], { private: true });
  let finishPrivate!: (value: string) => void;
  const pending = client.fetchQuery({ queryKey: ['private', 'in-flight'], queryFn: () => new Promise<string>(resolve => { finishPrivate = resolve; }) }).catch(() => {});
  await userEvent.click(screen.getByRole('button', { name: 'Меню пользователя' }));
  await userEvent.click(await screen.findByText('Выйти'));
  await screen.findByLabelText('Логин');
  finishPrivate('old-user-data');
  await pending;
  expect(client.getQueryData(currentUserKey)).toBeNull();
  expect(client.getQueryCache().getAll().map(query => query.queryKey)).toEqual([currentUserKey]);
  expect(screen.queryByRole('button', { name: 'Меню пользователя' })).toBeNull();
});

it('does not clear the session when logout fails, and can safely retry CSRF', async () => {
  mock.server.user = testUser;
  mock.server.logoutError = httpError(400, 'Недействительный CSRF-токен. Обновите токен и повторите запрос.');
  const { client } = openApp('/tasks');
  await screen.findByRole('heading', { name: 'Назначенные мне' });
  await userEvent.click(screen.getByRole('button', { name: 'Меню пользователя' }));
  await userEvent.click(await screen.findByText('Выйти'));
  await screen.findByText(/новый токен будет получен автоматически/);
  expect(client.getQueryData(currentUserKey)).toEqual(testUser);
  mock.server.logoutError = null;
  await userEvent.click(screen.getByRole('button', { name: 'Повторить выход' }));
  await screen.findByLabelText('Логин');
  expect(mock.server.csrfCalls).toBe(2);
});

it('requires password change after login before showing protected content', async () => {
  mock.server.loginUser = { ...testUser, mustChangePassword: true };
  openApp('/equipment');
  const user = await fillLogin();
  await user.click(screen.getByRole('button', { name: 'Войти' }));
  await screen.findByRole('heading', { name: 'Смените временный пароль' });
  expect(screen.queryByRole('heading', { name: 'Оборудование' })).toBeNull();
  expect(screen.queryByRole('button', { name: 'Меню пользователя' })).toBeNull();
});

it('restores a restricted session, changes password and clears private cache before a new login', async () => {
  mock.server.user = { ...testUser, mustChangePassword: true };
  const { client } = openApp('/tasks');
  client.setQueryData(['private', 'previous-user'], { private: true });
  const user = userEvent.setup();
  await user.type(await screen.findByLabelText('Временный пароль'), 'temporary-test');
  await user.type(screen.getByLabelText('Новый пароль'), 'Permanent-test-123!');
  await user.type(screen.getByLabelText('Повторите новый пароль'), 'Permanent-test-123!');
  await user.click(screen.getByRole('button', { name: 'Сменить пароль' }));
  await screen.findByRole('heading', { name: 'Вход в систему' });
  expect(client.getQueryData(currentUserKey)).toBeNull();
  expect(client.getQueryData(['private', 'previous-user'])).toBeUndefined();
  const post = mock.adapter.mock.calls.find(([config]) => config.url === '/auth/change-password')![0];
  expect(post.headers?.['X-CSRF-TOKEN']).toBe('user-csrf');
  expect(JSON.parse(post.data)).toEqual({ currentPassword: 'temporary-test', newPassword: 'Permanent-test-123!' });
  expect(screen.getByLabelText('Текущий путь').textContent).toBe('/login');
});

it('validates password confirmation and preserves the restricted session on server rejection', async () => {
  mock.server.user = { ...testUser, mustChangePassword: true };
  mock.server.passwordChangeError = httpError(400);
  const { client } = openApp('/login');
  const user = userEvent.setup();
  await user.type(await screen.findByLabelText('Временный пароль'), 'temporary-test');
  await user.type(screen.getByLabelText('Новый пароль'), 'Permanent-test-123!');
  await user.type(screen.getByLabelText('Повторите новый пароль'), 'different-test');
  await user.click(screen.getByRole('button', { name: 'Сменить пароль' }));
  await screen.findByText('Пароли не совпадают');
  expect(mock.adapter.mock.calls.some(([config]) => config.url === '/auth/change-password')).toBe(false);
  await user.clear(screen.getByLabelText('Повторите новый пароль'));
  await user.type(screen.getByLabelText('Повторите новый пароль'), 'Permanent-test-123!');
  await user.click(screen.getByRole('button', { name: 'Сменить пароль' }));
  await screen.findByText('Проверьте требования к новому паролю. Он должен отличаться от временного.');
  expect(client.getQueryData(currentUserKey)).toEqual(mock.server.user);
  expect(mock.adapter.mock.calls.filter(([config]) => config.url === '/auth/change-password')).toHaveLength(1);
});

it('lets a restricted user logout without changing the password', async () => {
  mock.server.user = { ...testUser, mustChangePassword: true };
  openApp('/tasks');
  await userEvent.click(await screen.findByRole('button', { name: 'Выйти' }));
  await screen.findByLabelText('Логин');
  expect(mock.server.logoutCalls).toBe(1);
});
