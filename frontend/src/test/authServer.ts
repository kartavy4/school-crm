import { AxiosError, AxiosHeaders, type AxiosRequestConfig, type AxiosResponse } from 'axios';
import { afterEach, vi } from 'vitest';
import { apiClient } from '../api/client';
import type { CurrentUser } from '../features/auth/types';

export const testUser: CurrentUser = {
  id: 'fictional-user', userName: 'fictional', displayName: 'Тестовый сотрудник', roles: ['Admin', 'Teacher'], mustChangePassword: false,
};

export function httpError(status: number, title = '') {
  return new AxiosError('Request failed', undefined, undefined, undefined,
    { status, data: { title } } as AxiosResponse);
}

const originalAdapter = apiClient.defaults.adapter;
afterEach(() => { apiClient.defaults.adapter = originalAdapter; });

// Replace only the transport; components use the real Axios client, hooks, Query and Router.
export function mockAuthServer() {
  const server = {
    user: null as CurrentUser | null,
    meError: null as unknown,
    loginError: null as unknown,
    logoutError: null as unknown,
    csrfError: null as unknown,
    passwordChangeError: null as unknown,
    loginUser: testUser,
    meCalls: 0, csrfCalls: 0, loginCalls: 0, logoutCalls: 0,
  };
  const adapter = vi.fn(async (config: AxiosRequestConfig) => {
    let data: unknown;
    switch (config.url) {
      case '/auth/me':
        server.meCalls++;
        if (server.meError) throw server.meError;
        if (!server.user) throw httpError(401);
        data = server.user;
        break;
      case '/auth/csrf':
        server.csrfCalls++;
        if (server.csrfError) throw server.csrfError;
        data = { requestToken: server.user ? 'user-csrf' : 'anonymous-csrf', headerName: 'X-CSRF-TOKEN' };
        break;
      case '/auth/login':
        server.loginCalls++;
        if (server.loginError) throw server.loginError;
        server.user = server.loginUser;
        data = server.user;
        break;
      case '/auth/logout':
        server.logoutCalls++;
        if (server.logoutError) throw server.logoutError;
        server.user = null;
        break;
      case '/auth/change-password':
        if (server.passwordChangeError) throw server.passwordChangeError;
        server.user = null;
        break;
      case '/work-tasks': data = { items: [], page: 1, pageSize: 20, totalCount: 0 }; break;
      case '/health/live': data = { serviceStatus: 'healthy' }; break;
      case '/health/ready': data = { serviceStatus: 'healthy', checks: { postgresql: 'healthy' } }; break;
      default: throw new Error(`Unexpected request: ${config.url}`);
    }
    return { data, status: config.url === '/auth/logout' ? 204 : 200, statusText: 'OK', headers: new AxiosHeaders(), config } as AxiosResponse;
  });
  apiClient.defaults.adapter = adapter;
  return { server, adapter };
}
