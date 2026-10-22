import { AxiosHeaders, type AxiosRequestConfig, type AxiosResponse } from 'axios';
import { vi } from 'vitest';
import { apiClient } from '../api/client';
import { httpError, mockAuthServer, testUser } from './authServer';
import type { ClassroomResponse } from '../features/classrooms/types';

export const testClassroom: ClassroomResponse = { id: 'fictional-classroom', number: '101А', name: 'Информатика',
  floor: 0, description: '<b>Обычный текст</b>\nВторая строка', createdAt: '2026-10-22T08:00:00Z', updatedAt: null };

export function mockClassroomsServer() {
  const auth = mockAuthServer();
  auth.server.user = testUser;
  const classrooms = { items: structuredClone([testClassroom]), error: null as unknown,
    beforeRequest: null as ((config: AxiosRequestConfig) => Promise<void>) | null };
  const transport = vi.fn(async (config: AxiosRequestConfig): Promise<AxiosResponse> => {
    if (!config.url?.startsWith('/classrooms')) return auth.adapter(config);
    await classrooms.beforeRequest?.(config);
    if (classrooms.error) throw classrooms.error;
    if (!auth.server.user) throw httpError(401);
    const id = config.url.split('/')[2];
    const record = classrooms.items.find(item => item.id === id);
    let data: unknown;
    if (config.method === 'get' && !id) {
      const params = config.params;
      const filtered = classrooms.items.filter(item => !params.search ||
        `${item.number} ${item.name ?? ''}`.toLowerCase().includes(params.search.toLowerCase()));
      data = { items: structuredClone(filtered.slice((params.page - 1) * params.pageSize, params.page * params.pageSize)),
        totalCount: filtered.length, page: params.page, pageSize: params.pageSize };
    } else if (config.method === 'get') {
      if (!record) throw httpError(404);
      data = structuredClone(record);
    } else {
      if (!auth.server.user.roles.includes('Admin')) throw httpError(403);
      const body = JSON.parse(config.data);
      if (config.method === 'post') {
        const created = { ...testClassroom, ...body, id: 'created-classroom' };
        classrooms.items.push(created);
        data = created;
      } else {
        if (!record) throw httpError(404);
        Object.assign(record, body);
        data = structuredClone(record);
      }
    }
    return { data, status: config.method === 'post' ? 201 : 200, statusText: 'OK', headers: new AxiosHeaders(), config } as AxiosResponse;
  });
  apiClient.defaults.adapter = transport;
  return { ...auth, classrooms, transport };
}
