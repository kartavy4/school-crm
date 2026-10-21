import axios from 'axios';
import { apiClient } from '../../../api/client';
import { csrfHeaders } from '../../auth/api/auth';
import type { TemporaryPasswordResponse, UserListQuery, UserOperation, UserPage, UserResponse } from '../types';
import { safeUsersError } from './errors';

async function request<T>(run: () => Promise<T>): Promise<T> {
  try { return await run(); }
  catch (error) {
    if (axios.isCancel(error)) throw error;
    throw safeUsersError(error);
  }
}

export function listUsers(params: UserListQuery, signal: AbortSignal) {
  return request(async () => (await apiClient.get<UserPage>('/users', { params, signal })).data);
}

export function getUser(id: string, signal: AbortSignal) {
  return request(async () => (await apiClient.get<UserResponse>(`/users/${encodeURIComponent(id)}`, { signal })).data);
}

// The caller consumes the secret directly into a mounted dialog; never return it to React Query.
export function performUserOperation(operation: UserOperation, signal: AbortSignal,
  receivePassword: (response: TemporaryPasswordResponse) => void): Promise<void> {
  return request(async () => {
    const headers = await csrfHeaders(signal);
    const config = { headers, signal };
    if (operation.kind === 'create') {
      const { data } = await apiClient.post<TemporaryPasswordResponse>('/users', operation.request, config);
      if (!signal.aborted) receivePassword(data);
    } else {
      const url = `/users/${encodeURIComponent(operation.id)}`;
      if (operation.kind === 'reset-password') {
        const { data } = await apiClient.post<TemporaryPasswordResponse>(`${url}/reset-password`, undefined, config);
        if (!signal.aborted) receivePassword(data);
      } else if (operation.kind === 'update' || operation.kind === 'roles') {
        await apiClient.put(operation.kind === 'update' ? url : `${url}/roles`, operation.request, config);
      } else {
        await apiClient.post(`${url}/${operation.kind}`, undefined, config);
      }
    }
  });
}
