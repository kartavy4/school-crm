import { AxiosHeaders, type AxiosRequestConfig, type AxiosResponse } from 'axios';
import { vi } from 'vitest';
import { apiClient } from '../api/client';
import { httpError, mockAuthServer, testUser } from './authServer';
import type { UserResponse } from '../features/users/types';

export const staffUser: UserResponse = {
  id: 'fictional-teacher', userName: 'teacher-one', displayName: 'Вымышленный преподаватель',
  roles: ['Teacher'], isActive: true, mustChangePassword: false,
  createdAt: '2026-10-20T12:00:00Z', updatedAt: null,
};
export const adminUser: UserResponse = { ...staffUser, ...testUser, roles: ['Admin', 'Teacher'], isActive: true,
  createdAt: staffUser.createdAt, updatedAt: null };
// Fictional transport fixture, never used by runtime code or real accounts.
export const testTemporaryPassword = 'test-fixture-transient-value';

export function mockUsersServer() {
  const auth = mockAuthServer();
  auth.server.user = testUser;
  const server = { users: structuredClone([adminUser, staffUser]), error: null as unknown,
    beforeRequest: null as ((config: AxiosRequestConfig) => Promise<void>) | null };
  const adapter = vi.fn(async (config: AxiosRequestConfig): Promise<AxiosResponse> => {
    if (!config.url?.startsWith('/users')) return auth.adapter(config);
    await server.beforeRequest?.(config);
    if (server.error) throw server.error;
    if (!auth.server.user) throw httpError(401);
    if (!auth.server.user.roles.includes('Admin')) throw httpError(403);
    let data: unknown;
    let status = 200;
    const [, , id, command] = config.url.split('/');
    const body = config.data ? JSON.parse(config.data) : undefined;
    const record = server.users.find(user => user.id === id);
    if (config.method === 'get' && !id) {
      const params = config.params;
      const filtered = server.users.filter(user =>
        (!params.search || `${user.userName} ${user.displayName}`.toLowerCase().includes(params.search.toLowerCase())) &&
        (!params.role || user.roles.includes(params.role)) &&
        (params.isActive === undefined || user.isActive === params.isActive));
      data = { items: structuredClone(filtered.slice((params.page - 1) * params.pageSize, params.page * params.pageSize)),
        totalCount: filtered.length, page: params.page, pageSize: params.pageSize };
    } else if (config.method === 'post' && !id) {
      const user: UserResponse = { ...staffUser, ...body, id: 'new-fictional-user', mustChangePassword: true };
      server.users.push(user);
      data = { user: structuredClone(user), temporaryPassword: testTemporaryPassword };
      status = 201;
    } else if (!record) throw httpError(404);
    else if (config.method === 'get') data = structuredClone(record);
    else {
      if (record.roles.includes('Admin')) throw httpError(403);
      if (command === 'roles') record.roles = body.roles;
      else if (command === 'disable' || command === 'enable') {
        if (record.isActive === (command === 'enable')) throw httpError(409);
        record.isActive = command === 'enable';
      } else if (command === 'reset-password') {
        if (!record.isActive) throw httpError(409);
        record.mustChangePassword = true;
      } else Object.assign(record, body);
      data = command === 'reset-password' ? { user: structuredClone(record), temporaryPassword: testTemporaryPassword }
        : structuredClone(record);
    }
    return { data, status, statusText: 'OK', headers: new AxiosHeaders(), config } as AxiosResponse;
  });
  apiClient.defaults.adapter = adapter;
  return { ...auth, users: server, transport: adapter };
}
