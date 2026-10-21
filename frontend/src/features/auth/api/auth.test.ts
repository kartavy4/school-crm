import { beforeEach, expect, it } from 'vitest';
import { AxiosError } from 'axios';
import { getCurrentUser, login, logout } from './auth';
import { authErrorMessage } from './errors';
import { httpError, mockAuthServer, testUser } from '../../../test/authServer';

let mock: ReturnType<typeof mockAuthServer>;
beforeEach(() => { mock = mockAuthServer(); });

it('gets the user from /me and maps only 401 to an anonymous session', async () => {
  expect(await getCurrentUser()).toBeNull();
  mock.server.user = testUser;
  expect(await getCurrentUser()).toEqual(testUser);
  mock.server.meError = httpError(403);
  await expect(getCurrentUser()).rejects.toMatchObject({ response: { status: 403 } });
});

it('gets a fresh identity-bound CSRF token for each action and uses the server header name', async () => {
  await login({ userName: 'fictional', password: 'test-only' });
  await logout();
  await login({ userName: 'fictional', password: 'test-only' });
  const posts = mock.adapter.mock.calls.filter(([config]) => config.method === 'post');
  expect(posts.map(([config]) => config.headers?.['X-CSRF-TOKEN'])).toEqual(['anonymous-csrf', 'user-csrf', 'anonymous-csrf']);
  expect(mock.server.csrfCalls).toBe(3);
});

it('does not send credentials when getting CSRF fails', async () => {
  mock.server.csrfError = new AxiosError('Network Error');
  await expect(login({ userName: 'fictional', password: 'test-only' })).rejects.toThrow();
  expect(mock.server.loginCalls).toBe(0);
});

it('does not automatically replay a login rejected by CSRF', async () => {
  mock.server.loginError = httpError(400, 'Недействительный CSRF-токен. Обновите токен и повторите запрос.');
  await expect(login({ userName: 'fictional', password: 'test-only' })).rejects.toThrow();
  expect(mock.server.loginCalls).toBe(1);
  expect(authErrorMessage(mock.server.loginError, 'login')).toContain('новый токен');
});

it('treats an expired logout as signed out and preserves other errors', async () => {
  mock.server.logoutError = httpError(401);
  await expect(logout()).resolves.toBeUndefined();
  mock.server.logoutError = httpError(403);
  await expect(logout()).rejects.toMatchObject({ response: { status: 403 } });
});

it.each([
  [401, 'Неверный логин или пароль'],
  [403, 'Доступ запрещён'],
  [429, 'Слишком много попыток входа'],
  [503, 'Сервер временно недоступен'],
])('shows a safe Russian message for HTTP %i', (status, message) => {
  expect(authErrorMessage(httpError(status, 'Internal sensitive details'), 'login')).toContain(message);
});
