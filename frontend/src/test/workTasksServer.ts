import { AxiosHeaders, type AxiosRequestConfig, type AxiosResponse } from 'axios';
import { vi } from 'vitest';
import { apiClient } from '../api/client';
import { httpError, mockAuthServer, testUser } from './authServer';
import type { TaskEquipment, TaskPerson, WorkTaskDetail } from '../features/tasks/types';

export const testWorkTask: WorkTaskDetail = {
  id: 'task-42', title: 'Проверить сеть', description: 'Описание <script>text</script>\nВторая строка',
  isOverdue: false, version: 42, priority: 'High', status: 'New', dueDate: '2026-11-04', createdAt: '2026-10-28T09:00:00Z', updatedAt: null, completedAt: null,
  createdBy: { id: testUser.id, displayName: 'Руководитель' }, assignedTo: { id: 'admin-1', displayName: 'IT-специалист' },
  equipment: { id: 'device-1', name: 'Принтер', classroomNumber: '101' },
};
export function mockWorkTasksServer() {
  const auth = mockAuthServer();
  const tasks = { items: [{ ...testWorkTask }] as WorkTaskDetail[], readError: null as unknown, createError: null as unknown,
    lookupError: null as unknown, status: 201, statusError: null as unknown,
    beforeStatus: null as ((config: AxiosRequestConfig) => Promise<void>) | null,
    assignees: [{ id: 'admin-1', displayName: 'IT-специалист' }] as TaskPerson[],
    equipment: [{ id: 'device-1', name: 'Принтер', classroomNumber: '101' }] as TaskEquipment[],
    beforeRead: null as ((config: AxiosRequestConfig) => Promise<void>) | null,
    beforeCreate: null as ((config: AxiosRequestConfig) => Promise<void>) | null };
  const transport = vi.fn(async (config: AxiosRequestConfig): Promise<AxiosResponse> => {
    if (!config.url?.startsWith('/work-tasks')) return auth.adapter(config);
    const user = auth.server.user; if (!user) throw httpError(401);
    const response = (data: unknown, status = 200) => ({ data, status, headers: new AxiosHeaders(), config, statusText: 'OK' }) as AxiosResponse;
    if (config.method === 'post') {
      if (!user.roles.includes('Manager')) throw httpError(403);
      await tasks.beforeCreate?.(config); if (tasks.createError) throw tasks.createError;
      const body = JSON.parse(config.data); const person = tasks.assignees.find(a => a.id === body.assignedToId); if (!person) throw httpError(409);
      const item: WorkTaskDetail = { ...testWorkTask, ...body, id: 'created-task', createdBy: { id: user.id, displayName: user.displayName }, assignedTo: person,
        equipment: tasks.equipment.find(e => e.id === body.equipmentId) ?? null };
      tasks.items.unshift(item); return response(item, tasks.status);
    }
    if (config.method === 'put') {
      if (!user.roles.includes('Admin')) throw httpError(403);
      const item = tasks.items.find(t => config.url === `/work-tasks/${t.id}/status` && t.assignedTo.id === user.id);
      if (!item) throw httpError(404);
      await tasks.beforeStatus?.(config); if (tasks.statusError) throw tasks.statusError;
      const body = JSON.parse(config.data);
      if (body.version !== item.version) { const error = httpError(409); error.response!.data = { code: 'work_task_stale_version' }; throw error; }
      if (body.status !== item.status) {
        item.status = body.status; item.version += 1; item.updatedAt = '2026-11-02T09:00:00Z';
        if (body.status === 'Completed') { item.completedAt = item.updatedAt; item.isOverdue = false; }
      }
      return response({ ...item });
    }
    await tasks.beforeRead?.(config); if (tasks.readError) throw tasks.readError;
    const params = config.params ?? { page: 1, pageSize: 20 };
    const page = <T,>(items: T[]) => response({ items: items.slice((params.page - 1) * params.pageSize, params.page * params.pageSize), page: params.page, pageSize: params.pageSize, totalCount: items.length });
    if (config.url === '/work-tasks/assignees' || config.url === '/work-tasks/equipment') {
      if (!user.roles.includes('Manager')) throw httpError(403); if (tasks.lookupError) throw tasks.lookupError;
      const all: (TaskPerson | TaskEquipment)[] = config.url.endsWith('assignees') ? tasks.assignees : tasks.equipment;
      return page(all.filter(item => !params.search || ('displayName' in item ? item.displayName : `${item.name} ${item.classroomNumber}`).includes(params.search)));
    }
    if (!user.roles.some(role => role === 'Manager' || role === 'Admin')) throw httpError(403);
    const visible = tasks.items.filter(item => (user.roles.includes('Manager') && item.createdBy.id === user.id) || (user.roles.includes('Admin') && item.assignedTo.id === user.id));
    if (config.url === '/work-tasks') {
      const scope = params.scope ?? (user.roles.includes('Manager') ? 'created' : 'assigned');
      if (!user.roles.includes(scope === 'created' ? 'Manager' : 'Admin')) throw httpError(403);
      let filtered = visible.filter(item => (scope === 'created' ? item.createdBy.id : item.assignedTo.id) === user.id);
      if (params.priority) filtered = filtered.filter(t => t.priority === params.priority);
      if (params.dueFrom) filtered = filtered.filter(t => t.dueDate >= params.dueFrom);
      if (params.dueTo) filtered = filtered.filter(t => t.dueDate <= params.dueTo);
      if (params.overdueOnly) filtered = filtered.filter(t => t.isOverdue);
      return page(filtered);
    }
    const item = visible.find(t => config.url === `/work-tasks/${t.id}`); if (!item) throw httpError(404);
    return response({ ...item });
  });
  apiClient.defaults.adapter = transport;
  return { ...auth, tasks, transport };
}
