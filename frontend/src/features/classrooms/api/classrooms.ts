import axios from 'axios';
import { apiClient } from '../../../api/client';
import { csrfHeaders } from '../../auth/api/auth';
import type { ClassroomListQuery, ClassroomOperation, ClassroomPage, ClassroomResponse } from '../types';
import { safeClassroomsError } from './errors';

async function request<T>(run: () => Promise<T>): Promise<T> {
  try { return await run(); }
  catch (error) {
    if (axios.isCancel(error)) throw error;
    throw safeClassroomsError(error);
  }
}

export function listClassrooms(params: ClassroomListQuery, signal: AbortSignal) {
  return request(async () => (await apiClient.get<ClassroomPage>('/classrooms', { params, signal })).data);
}

export function getClassroom(id: string, signal: AbortSignal) {
  return request(async () => (await apiClient.get<ClassroomResponse>(`/classrooms/${encodeURIComponent(id)}`, { signal })).data);
}

export function saveClassroom(operation: ClassroomOperation, signal: AbortSignal): Promise<void> {
  return request(async () => {
    const headers = await csrfHeaders(signal);
    if (operation.kind === 'create') await apiClient.post('/classrooms', operation.request, { headers, signal });
    else await apiClient.put(`/classrooms/${encodeURIComponent(operation.id)}`, operation.request, { headers, signal });
  });
}
