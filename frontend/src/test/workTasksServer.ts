import { AxiosHeaders, type AxiosRequestConfig, type AxiosResponse } from 'axios';
import { vi } from 'vitest';
import { apiClient } from '../api/client';
import { httpError, mockAuthServer, testUser } from './authServer';
import type { TaskComment, TaskEquipment, TaskHistoryEntry, TaskPerson, WorkTaskDetail } from '../features/tasks/types';

export const testWorkTask: WorkTaskDetail = {
  id: 'task-42', title: 'Проверить сеть', description: 'Описание <script>text</script>\nВторая строка',
  isOverdue: false, version: 42, priority: 'High', status: 'New', dueDate: '2026-11-04', createdAt: '2026-10-28T09:00:00Z', updatedAt: null, completedAt: null,
  createdBy: { id: testUser.id, displayName: 'Руководитель' }, assignedTo: { id: 'admin-1', displayName: 'IT-специалист' },
  equipment: { id: 'device-1', name: 'Принтер', classroomNumber: '101' },
};
export interface MockComment extends TaskComment { taskId: string }
export interface MockHistory extends TaskHistoryEntry { taskId: string }
export function mockWorkTasksServer() {
  const auth = mockAuthServer();
  const tasks = { items: [{ ...testWorkTask }] as WorkTaskDetail[], readError: null as unknown, createError: null as unknown,
    lookupError: null as unknown, status: 201, statusError: null as unknown,
    beforeStatus: null as ((config: AxiosRequestConfig) => Promise<void>) | null,
    assignees: [{ id: 'admin-1', displayName: 'IT-специалист' }] as TaskPerson[],
    equipment: [{ id: 'device-1', name: 'Принтер', classroomNumber: '101' }] as TaskEquipment[],
    beforeRead: null as ((config: AxiosRequestConfig) => Promise<void>) | null,
    beforeCreate: null as ((config: AxiosRequestConfig) => Promise<void>) | null,
    comments: [] as MockComment[], history: [] as MockHistory[],
    commentError: null as unknown, commentsError: null as unknown, historyError: null as unknown,
    managementError: null as unknown, cancelError: null as unknown,
    beforeComment: null as ((config: AxiosRequestConfig) => Promise<void>) | null,
    beforeManagement: null as ((config: AxiosRequestConfig) => Promise<void>) | null,
    beforeCancel: null as ((config: AxiosRequestConfig) => Promise<void>) | null };
  const visible = (item: WorkTaskDetail, user: { id: string; roles: string[] }) =>
    (user.roles.includes('Manager') && item.createdBy.id === user.id) || (user.roles.includes('Admin') && item.assignedTo.id === user.id);
  const transport = vi.fn(async (config: AxiosRequestConfig): Promise<AxiosResponse> => {
    if (!config.url?.startsWith('/work-tasks')) return auth.adapter(config);
    const user = auth.server.user; if (!user) throw httpError(401);
    const response = (data: unknown, status = 200) => ({ data, status, headers: new AxiosHeaders(), config, statusText: 'OK' }) as AxiosResponse;
    const url = config.url ?? '';
    const params = config.params ?? { page: 1, pageSize: 20 };
    const page = <T,>(items: T[]) => response({ items: items.slice((params.page - 1) * params.pageSize, params.page * params.pageSize), page: params.page, pageSize: params.pageSize, totalCount: items.length });
    if (url.endsWith('/comments')) {
      const item = tasks.items.find(t => url === `/work-tasks/${t.id}/comments` && visible(t, user)); if (!item) throw httpError(404);
      if (config.method === 'post') {
        if (!user.roles.some(role => role === 'Admin' || role === 'Manager')) throw httpError(403);
        await tasks.beforeComment?.(config); if (tasks.commentError) throw tasks.commentError;
        const body = JSON.parse(config.data);
        const comment: MockComment = { id: `comment-${tasks.comments.length + 1}`, taskId: item.id, text: body.text,
          author: { id: user.id, displayName: user.displayName }, createdAt: '2026-11-04T10:00:00Z' };
        tasks.comments.unshift(comment); return response(comment, 201);
      }
      await tasks.beforeRead?.(config); if (tasks.commentsError) throw tasks.commentsError;
      return page(tasks.comments.filter(comment => comment.taskId === item.id));
    }
    if (url.endsWith('/history')) {
      const item = tasks.items.find(t => url === `/work-tasks/${t.id}/history` && visible(t, user)); if (!item) throw httpError(404);
      await tasks.beforeRead?.(config); if (tasks.historyError) throw tasks.historyError;
      return page(tasks.history.filter(event => event.taskId === item.id));
    }
    if (config.method === 'post' && url.endsWith('/cancel')) {
      if (!user.roles.includes('Manager')) throw httpError(403);
      const item = tasks.items.find(t => url === `/work-tasks/${t.id}/cancel` && t.createdBy.id === user.id); if (!item) throw httpError(404);
      await tasks.beforeCancel?.(config); if (tasks.cancelError) throw tasks.cancelError;
      const body = JSON.parse(config.data);
      if (body.version !== item.version) { const error = httpError(409); error.response!.data = { code: 'work_task_stale_version' }; throw error; }
      if (item.status === 'Completed') { const error = httpError(409); error.response!.data = { code: 'work_task_invalid_transition' }; throw error; }
      if (item.status !== 'Cancelled') {
        tasks.history.push({ id: `history-${tasks.history.length + 1}`, taskId: item.id, eventType: 'Cancelled', actor: { id: user.id, displayName: user.displayName },
          createdAt: '2026-11-04T10:00:00Z', oldStatus: item.status, newStatus: 'Cancelled', oldPriority: null, newPriority: null,
          oldDueDate: null, newDueDate: null, oldAssignee: null, newAssignee: null });
        item.status = 'Cancelled'; item.version += 1; item.updatedAt = '2026-11-04T10:00:00Z'; item.isOverdue = false;
      }
      return response({ ...item });
    }
    if (config.method === 'post') {
      if (!user.roles.includes('Manager')) throw httpError(403);
      await tasks.beforeCreate?.(config); if (tasks.createError) throw tasks.createError;
      const body = JSON.parse(config.data); const person = tasks.assignees.find(a => a.id === body.assignedToId); if (!person) throw httpError(409);
      const item: WorkTaskDetail = { ...testWorkTask, ...body, id: 'created-task', createdBy: { id: user.id, displayName: user.displayName }, assignedTo: person,
        equipment: tasks.equipment.find(e => e.id === body.equipmentId) ?? null };
      tasks.items.unshift(item); return response(item, tasks.status);
    }
    if (config.method === 'put' && url.endsWith('/management')) {
      if (!user.roles.includes('Manager')) throw httpError(403);
      const item = tasks.items.find(t => url === `/work-tasks/${t.id}/management` && t.createdBy.id === user.id); if (!item) throw httpError(404);
      await tasks.beforeManagement?.(config); if (tasks.managementError) throw tasks.managementError;
      const body = JSON.parse(config.data);
      if (body.version !== item.version) { const error = httpError(409); error.response!.data = { code: 'work_task_stale_version' }; throw error; }
      const person = tasks.assignees.find(a => a.id === body.assignedToId);
      // An unchanged assignee is never validated: an inactive current assignee does not block the other fields.
      if (!person && body.assignedToId !== item.assignedTo.id) { const error = httpError(409); error.response!.data = { code: 'work_task_invalid_assignee' }; throw error; }
      const changed = body.priority !== item.priority || body.dueDate !== item.dueDate || body.assignedToId !== item.assignedTo.id;
      if (body.priority !== item.priority) tasks.history.push({ id: `history-${tasks.history.length + 1}`, taskId: item.id, eventType: 'PriorityChanged',
        actor: { id: user.id, displayName: user.displayName }, createdAt: '2026-11-04T10:00:00Z', oldStatus: null, newStatus: null,
        oldPriority: item.priority, newPriority: body.priority, oldDueDate: null, newDueDate: null, oldAssignee: null, newAssignee: null });
      if (body.dueDate !== item.dueDate) tasks.history.push({ id: `history-${tasks.history.length + 1}`, taskId: item.id, eventType: 'DueDateChanged',
        actor: { id: user.id, displayName: user.displayName }, createdAt: '2026-11-04T10:00:00Z', oldStatus: null, newStatus: null,
        oldPriority: null, newPriority: null, oldDueDate: item.dueDate, newDueDate: body.dueDate, oldAssignee: null, newAssignee: null });
      if (body.assignedToId !== item.assignedTo.id) tasks.history.push({ id: `history-${tasks.history.length + 1}`, taskId: item.id, eventType: 'AssigneeChanged',
        actor: { id: user.id, displayName: user.displayName }, createdAt: '2026-11-04T10:00:00Z', oldStatus: null, newStatus: null,
        oldPriority: null, newPriority: null, oldDueDate: null, newDueDate: null, oldAssignee: item.assignedTo, newAssignee: person ?? null });
      if (changed) { item.priority = body.priority; item.dueDate = body.dueDate; if (person) item.assignedTo = person; item.version += 1; item.updatedAt = '2026-11-04T10:00:00Z'; }
      return response({ ...item });
    }
    if (config.method === 'put') {
      if (!user.roles.includes('Admin')) throw httpError(403);
      const item = tasks.items.find(t => config.url === `/work-tasks/${t.id}/status` && t.assignedTo.id === user.id);
      if (!item) throw httpError(404);
      await tasks.beforeStatus?.(config); if (tasks.statusError) throw tasks.statusError;
      const body = JSON.parse(config.data);
      if (body.version !== item.version) { const error = httpError(409); error.response!.data = { code: 'work_task_stale_version' }; throw error; }
      if (body.status !== item.status) {
        const oldStatus = item.status;
        item.status = body.status; item.version += 1; item.updatedAt = '2026-11-02T09:00:00Z';
        if (body.status === 'Completed') { item.completedAt = item.updatedAt; item.isOverdue = false; }
        tasks.history.push({ id: `history-${tasks.history.length + 1}`, taskId: item.id, eventType: body.status === 'Completed' ? 'Completed' : 'StatusChanged',
          actor: { id: user.id, displayName: user.displayName }, createdAt: item.updatedAt, oldStatus,
          newStatus: body.status, oldPriority: null, newPriority: null, oldDueDate: null, newDueDate: null, oldAssignee: null, newAssignee: null });
      }
      return response({ ...item });
    }
    await tasks.beforeRead?.(config); if (tasks.readError) throw tasks.readError;
    if (config.url === '/work-tasks/assignees' || config.url === '/work-tasks/equipment') {
      if (!user.roles.includes('Manager')) throw httpError(403); if (tasks.lookupError) throw tasks.lookupError;
      const all: (TaskPerson | TaskEquipment)[] = config.url.endsWith('assignees') ? tasks.assignees : tasks.equipment;
      return page(all.filter(item => !params.search || ('displayName' in item ? item.displayName : `${item.name} ${item.classroomNumber}`).includes(params.search)));
    }
    if (!user.roles.some(role => role === 'Manager' || role === 'Admin')) throw httpError(403);
    const visibleItems = tasks.items.filter(item => visible(item, user));
    if (config.url === '/work-tasks') {
      const scope = params.scope ?? (user.roles.includes('Manager') ? 'created' : 'assigned');
      if (!user.roles.includes(scope === 'created' ? 'Manager' : 'Admin')) throw httpError(403);
      let filtered = visibleItems.filter(item => (scope === 'created' ? item.createdBy.id : item.assignedTo.id) === user.id);
      if (params.priority) filtered = filtered.filter(t => t.priority === params.priority);
      if (params.dueFrom) filtered = filtered.filter(t => t.dueDate >= params.dueFrom);
      if (params.dueTo) filtered = filtered.filter(t => t.dueDate <= params.dueTo);
      if (params.overdueOnly) filtered = filtered.filter(t => t.isOverdue);
      return page(filtered);
    }
    const item = visibleItems.find(t => config.url === `/work-tasks/${t.id}`); if (!item) throw httpError(404);
    return response({ ...item });
  });
  apiClient.defaults.adapter = transport;
  return { ...auth, tasks, transport };
}
