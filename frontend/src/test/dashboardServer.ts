import { AxiosHeaders, type AxiosRequestConfig, type AxiosResponse } from 'axios';
import { vi } from 'vitest';
import { apiClient } from '../api/client';
import { httpError, mockAuthServer } from './authServer';
import type { AdminDashboard, AuditHistoryPage, DashboardAuditItem, DashboardWorkItem, ManagerDashboard, TeacherDashboard, UnifiedWorkPage } from '../features/dashboard/types';

export const testWorkItem: DashboardWorkItem = {
  kind: 'WorkTask', id: 'task-1', title: 'Проверить сеть', reference: null, priority: 'Critical', status: 'InProgress',
  dueDate: '2026-11-04', isOverdue: true, createdAt: '2026-11-01T09:00:00Z',
};
export const testTicketItem = {
  id: 'ticket-1', number: 'IT-000001', title: 'Не работает принтер', status: 'New', priority: 'High',
  createdAt: '2026-11-01T09:00:00Z', authorName: 'Вымышленный преподаватель',
};
export const testAuditItem: DashboardAuditItem = {
  kind: 'Ticket', eventId: 'event-1', entityId: 'ticket-1', reference: 'IT-000001', title: 'Не работает принтер', eventType: 'StatusChanged',
  createdAt: '2026-11-01T10:00:00Z', actorName: 'Вымышленный администратор', oldStatus: 'New', newStatus: 'InProgress',
  oldPriority: null, newPriority: null, oldDueDate: null, newDueDate: null,
};

// The transport mirrors the server rules: an administrator sees every ticket and only own assignments.
export function mockDashboardServer() {
  const auth = mockAuthServer();
  const data = {
    admin: {
      newTickets: 3, inProgressTickets: 2, activeTickets: 5, activeTasks: 4, overdueTasks: 1, criticalTickets: 1, criticalTasks: 1,
      recentTickets: [testTicketItem], urgentItems: [testWorkItem],
    } as AdminDashboard,
    manager: {
      activeTasks: 2, overdueTasks: 1, completedTasks: 3, totalTasks: 6,
      priorityDistribution: [{ priority: 'Critical', count: 1 }, { priority: 'High', count: 0 }, { priority: 'Normal', count: 1 }, { priority: 'Low', count: 0 }],
      urgentTasks: [testWorkItem],
    } as ManagerDashboard,
    teacher: {
      openTickets: 2, totalTickets: 7, openTicketsList: [testTicketItem],
      recentStatusChanges: [{ eventId: 'event-1', ticketId: 'ticket-1', ticketNumber: 'IT-000001', ticketTitle: 'Не работает принтер', eventType: 'StatusChanged', oldStatus: 'New', newStatus: 'InProgress', createdAt: '2026-11-01T10:00:00Z', actorName: 'Вымышленный администратор' }],
    } as TeacherDashboard,
    work: [testWorkItem] as DashboardWorkItem[],
    history: [testAuditItem] as DashboardAuditItem[],
    errors: { admin: null as unknown, work: null as unknown, history: null as unknown, manager: null as unknown, teacher: null as unknown },
    calls: { admin: 0, work: 0, history: 0, manager: 0, teacher: 0 },
  };
  const transport = vi.fn(async (config: AxiosRequestConfig): Promise<AxiosResponse> => {
    // The routes of the other modules answer with an empty page: the dashboard only links to them.
    if (['/tickets', '/classrooms', '/equipment'].includes(config.url ?? '')) {
      const user = auth.server.user;
      if (!user) throw httpError(401);
      return { data: { items: [], page: 1, pageSize: 20, totalCount: 0 }, status: 200, headers: new AxiosHeaders(), config, statusText: 'OK' } as AxiosResponse;
    }
    if (!config.url?.startsWith('/dashboard')) return auth.adapter(config);
    const user = auth.server.user;
    if (!user) throw httpError(401);
    const response = (payload: unknown) => ({ data: payload, status: 200, headers: new AxiosHeaders(), config, statusText: 'OK' }) as AxiosResponse;
    const url = config.url;
    const params = (config.params ?? {}) as Record<string, unknown>;
    if (url === '/dashboard/admin') {
      data.calls.admin++;
      if (data.errors.admin) throw data.errors.admin;
      if (!user.roles.includes('Admin')) throw httpError(403);
      return response(data.admin);
    }
    if (url === '/dashboard/admin/work') {
      data.calls.work++;
      if (data.errors.work) throw data.errors.work;
      if (!user.roles.includes('Admin')) throw httpError(403);
      const kind = params.kind ?? 'all';
      const items = data.work.filter(item => kind === 'all' || (kind === 'ticket' ? item.kind === 'Ticket' : item.kind === 'WorkTask'));
      const page = Number(params.page ?? 1); const pageSize = Number(params.pageSize ?? 20);
      const pageItems: UnifiedWorkPage = { items: items.slice((page - 1) * pageSize, page * pageSize), page, pageSize, totalCount: items.length };
      return response(pageItems);
    }
    if (url === '/dashboard/admin/history') {
      data.calls.history++;
      if (data.errors.history) throw data.errors.history;
      if (!user.roles.includes('Admin')) throw httpError(403);
      const page = Number(params.page ?? 1); const pageSize = Number(params.pageSize ?? 20);
      const pageItems: AuditHistoryPage = { items: data.history.slice((page - 1) * pageSize, page * pageSize), page, pageSize, totalCount: data.history.length };
      return response(pageItems);
    }
    if (url === '/dashboard/manager') {
      data.calls.manager++;
      if (data.errors.manager) throw data.errors.manager;
      if (!user.roles.includes('Manager')) throw httpError(403);
      return response(data.manager);
    }
    if (url === '/dashboard/teacher') {
      data.calls.teacher++;
      if (data.errors.teacher) throw data.errors.teacher;
      if (!user.roles.includes('Teacher')) throw httpError(403);
      return response(data.teacher);
    }
    throw new Error(`Unexpected request: ${url}`);
  });
  apiClient.defaults.adapter = transport;
  return { ...auth, data, transport };
}
