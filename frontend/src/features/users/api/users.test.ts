import { AxiosError, AxiosHeaders, type AxiosResponse } from 'axios';
import { beforeEach, expect, it } from 'vitest';
import { httpError } from '../../../test/authServer';
import { mockUsersServer, staffUser, testTemporaryPassword } from '../../../test/usersServer';
import { performUserOperation } from './users';
import { safeUsersError, UsersApiError, usersErrorMessage } from './errors';
import type { UserOperation } from '../types';

let mock: ReturnType<typeof mockUsersServer>;
beforeEach(() => { mock = mockUsersServer(); });

it('uses a fresh server-named CSRF header for every POST/PUT and returns no secret', async () => {
  let token = 0;
  const original = mock.adapter.getMockImplementation()!;
  mock.adapter.mockImplementation(async config => config.url === '/auth/csrf'
    ? { data: { requestToken: `fresh-${++token}`, headerName: 'X-Test-CSRF' }, status: 200, statusText: 'OK', headers: new AxiosHeaders(), config } as AxiosResponse : original(config));
  const operations: UserOperation[] = [
    { kind: 'create', request: { userName: 'new-user', displayName: 'Вымышленный сотрудник', roles: ['Teacher', 'Manager'] } },
    { kind: 'update', id: staffUser.id, request: { userName: 'renamed', displayName: 'Новое имя' } },
    { kind: 'roles', id: staffUser.id, request: { roles: ['Manager'] } },
    { kind: 'disable', id: staffUser.id }, { kind: 'enable', id: staffUser.id }, { kind: 'reset-password', id: staffUser.id },
  ];
  let passwords = 0;
  for (const operation of operations) {
    expect(await performUserOperation(operation, new AbortController().signal, response => {
      expect(response.temporaryPassword).toBe(testTemporaryPassword); passwords++;
    })).toBeUndefined();
  }
  expect(passwords).toBe(2);
  expect(token).toBe(6);
  const changes = mock.transport.mock.calls.map(([config]) => config).filter(config => config.method !== 'get');
  expect(changes.map(config => config.headers?.['X-Test-CSRF'])).toEqual(operations.map((_, i) => `fresh-${i + 1}`));
  expect(changes.map(config => [config.method, config.url])).toEqual([
    ['post', '/users'], ['put', `/users/${staffUser.id}`], ['put', `/users/${staffUser.id}/roles`],
    ['post', `/users/${staffUser.id}/disable`], ['post', `/users/${staffUser.id}/enable`], ['post', `/users/${staffUser.id}/reset-password`],
  ]);
});

it('does not send a mutation when CSRF acquisition fails', async () => {
  mock.server.csrfError = new AxiosError('Network Error');
  await expect(performUserOperation({ kind: 'reset-password', id: staffUser.id }, new AbortController().signal, () => {})).rejects.toBeInstanceOf(UsersApiError);
  expect(mock.transport.mock.calls.filter(([config]) => config.method === 'post')).toHaveLength(0);
});

it.each([
  [400, 'Проверьте логин'], [401, 'Сессия завершена'], [403, 'Доступ запрещён'], [404, 'Сотрудник не найден'],
  [409, 'запись изменена'], [429, 'Слишком много запросов'], [503, 'Результат операции неизвестен'],
])('maps HTTP %i without retaining or rendering server internals', (status, message) => {
  const error = safeUsersError(httpError(status, 'sensitive-internal-response'));
  expect(usersErrorMessage(error, true)).toContain(message);
  expect(JSON.stringify(error)).not.toContain('sensitive-internal-response');
});

it('distinguishes special password-change and CSRF restrictions', () => {
  const required = httpError(403);
  required.response!.data.code = 'password_change_required';
  expect(safeUsersError(required).passwordChangeRequired).toBe(true);
  expect(usersErrorMessage(safeUsersError(required))).toContain('сменить временный пароль');
  expect(usersErrorMessage(safeUsersError(httpError(400,
    'Недействительный CSRF-токен. Обновите токен и повторите запрос.')))).toContain('защитный токен');
});
