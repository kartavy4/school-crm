import { AxiosHeaders, type AxiosRequestConfig, type AxiosResponse } from 'axios';
import { vi } from 'vitest';
import { apiClient } from '../api/client';
import { httpError, testUser } from './authServer';
import { mockEquipmentServer } from './equipmentServer';
import type { TicketCreatedResponse, TicketDetail, TicketPerson, TicketComment, TicketHistoryEntry, TicketAttachment } from '../features/tickets/types';

export const testTicket: TicketDetail = {
  id: 'ticket-42', number: 'IT-000042', title: 'Принтер с ошибкой', description: 'Проверка <script>text</script>\nВторая строка',
  category: 'PrintersScanners', status: 'New', priority: 'Normal', createdAt: '2026-10-24T09:00:00Z',
  author: { id: testUser.id, displayName: testUser.displayName }, assignee: null,
  classroomId: null, classroomNumber: null, equipmentId: null, equipmentName: null,
  updatedAt: null, resolvedAt: null, closedAt: null, version: 42,
};
export function mockTicketsServer() {
  const existing = mockEquipmentServer();
  const tickets = { attachments: [] as (TicketAttachment & { ticketId: string })[], attachmentError: null as unknown, attachmentReadError: null as unknown, downloadError: null as unknown, beforeAttachment: null as ((config: AxiosRequestConfig) => Promise<void>) | null, beforeAttachmentRead: null as ((config: AxiosRequestConfig) => Promise<void>) | null, comments: [] as (TicketComment & { ticketId: string })[], history: [] as (TicketHistoryEntry & { ticketId: string })[], commentError: null as unknown, activityError: null as unknown, beforeComment: null as ((config: AxiosRequestConfig) => Promise<void>) | null, error: null as unknown, readError: null as unknown, updateError: null as unknown, status: 201, number: 'IT-000847', created: [] as TicketCreatedResponse[], items: [] as TicketDetail[],
    candidates: [{ id: testUser.id, displayName: 'IT-администратор' }, { id: 'admin-2', displayName: 'Второй администратор' }] as TicketPerson[],
    beforeRequest: null as ((config: AxiosRequestConfig) => Promise<void>) | null,
    beforeRead: null as ((config: AxiosRequestConfig) => Promise<void>) | null,
    beforeUpdate: null as ((config: AxiosRequestConfig) => Promise<void>) | null };
  const transport = vi.fn(async (config: AxiosRequestConfig): Promise<AxiosResponse> => {
    if (!config.url?.startsWith('/tickets')) return existing.transport(config);
    const user = existing.server.user;
    if (!user) throw httpError(401);
    const response = (data: unknown, status = 200) => ({ data, status, statusText: 'OK', headers: new AxiosHeaders(), config }) as AxiosResponse;
    if (config.method === 'get') {
      if (!user.roles.some(role => ['Teacher', 'Admin'].includes(role))) throw httpError(403);
      await tickets.beforeRead?.(config); if (tickets.readError) throw tickets.readError;
      if (config.url === '/tickets/assignees') {
        if (!user.roles.includes('Admin')) throw httpError(403);
        const params = config.params ?? {}; const all = tickets.candidates.filter(p => !params.search || p.displayName.toLowerCase().includes(params.search.toLowerCase()));
        return response({ items: all.slice((params.page - 1) * params.pageSize, params.page * params.pageSize), ...params, totalCount: all.length });
      }
      const visible = tickets.items.filter(ticket => user.roles.includes('Admin') || ticket.author.id === user.id);
      const attachmentPath = config.url?.match(/^\/tickets\/(.+)\/attachments(?:\/(.+)\/download)?$/);
      if (attachmentPath) {
        if (!visible.some(t => t.id === attachmentPath[1])) throw httpError(404);
        if (attachmentPath[2]) {
          if (tickets.downloadError) throw tickets.downloadError;
          const file = tickets.attachments.find(a => a.id === attachmentPath[2] && a.ticketId === attachmentPath[1]);
          if (!file) throw httpError(404);
          return response(new Blob(['synthetic download'], { type: 'application/octet-stream' }));
        }
        await tickets.beforeAttachmentRead?.(config);
        if (tickets.attachmentReadError) throw tickets.attachmentReadError;
        return response(tickets.attachments.filter(a => a.ticketId === attachmentPath[1]));
      }
      const activity = config.url?.match(/^\/tickets\/(.+)\/(comments|history)$/);
      if (activity) {
        if (!visible.some(t => t.id === activity[1])) throw httpError(404);
        if (tickets.activityError) throw tickets.activityError;
        const params = config.params;
        const all = (activity[2] === 'comments' ? tickets.comments : tickets.history).filter(entry => entry.ticketId === activity[1]);
        return response({ items: all.slice((params.page - 1) * params.pageSize, params.page * params.pageSize), ...params, totalCount: all.length });
      }
      if (config.url !== '/tickets') {
        const found = visible.find(ticket => config.url === `/tickets/${ticket.id}`); if (!found) throw httpError(404); return response({ ...found });
      }
      const params = config.params; const all = visible.filter(t => (!params.search || `${t.number} ${t.title}`.toLowerCase().includes(params.search.toLowerCase())) &&
        (!params.status || t.status === params.status) && (!params.category || t.category === params.category) && (!params.classroomId || t.classroomId === params.classroomId));
      return response({ items: all.slice((params.page - 1) * params.pageSize, params.page * params.pageSize), ...params, totalCount: all.length });
    }
    if (config.method === 'put') {
      if (!user.roles.includes('Admin')) throw httpError(403);
      await tickets.beforeUpdate?.(config); if (tickets.updateError) throw tickets.updateError;
      const ticket = tickets.items.find(t => config.url?.startsWith(`/tickets/${t.id}/`)); if (!ticket) throw httpError(404);
      const body = JSON.parse(config.data); if (body.version !== ticket.version) throw httpError(409);
      tickets.history.unshift({ id: `history-${tickets.history.length}`, ticketId: ticket.id, eventType: config.url.endsWith('/status') ? (body.status === 'Closed' ? 'Closed' : 'StatusChanged') : config.url.endsWith('/priority') ? 'PriorityChanged' : 'AssigneeChanged',
        actor: { id: user.id, displayName: user.displayName }, createdAt: '2026-10-26T09:00:00Z',
        oldStatus: config.url.endsWith('/status') ? ticket.status : null, newStatus: body.status ?? null,
        oldPriority: config.url.endsWith('/priority') ? ticket.priority : null, newPriority: body.priority ?? null,
        oldAssignee: config.url.endsWith('/assignee') ? ticket.assignee : null, newAssignee: tickets.candidates.find(p => p.id === body.assignedToId) ?? null });
      if (config.url.endsWith('/status')) ticket.status = body.status;
      if (config.url.endsWith('/priority')) ticket.priority = body.priority;
      if (config.url.endsWith('/assignee')) ticket.assignee = tickets.candidates.find(p => p.id === body.assignedToId) ?? null;
      ticket.version++; ticket.updatedAt = '2026-10-26T09:00:00Z';
      return response({ ...ticket });
    }
    if (config.url?.endsWith('/attachments')) {
      if (!user.roles.some(role => role === 'Teacher' || role === 'Admin')) throw httpError(403);
      const ticket = tickets.items.find(t => config.url === `/tickets/${t.id}/attachments` && (user.roles.includes('Admin') || t.author.id === user.id));
      if (!ticket) throw httpError(404);
      await tickets.beforeAttachment?.(config); if (tickets.attachmentError) throw tickets.attachmentError;
      const file = (config.data as FormData).get('file') as File;
      const attachment = { id: `attachment-${tickets.attachments.length}`, ticketId: ticket.id, originalFileName: file.name,
        contentType: file.type, sizeBytes: file.size, uploadedBy: { id: user.id, displayName: user.displayName }, createdAt: '2026-10-27T09:00:00Z' };
      tickets.attachments.unshift(attachment); return response(attachment, 201);
    }
    if (config.url?.endsWith('/comments')) {
      if (!user.roles.some(role => role === 'Teacher' || role === 'Admin')) throw httpError(403);
      const ticket = tickets.items.find(t => config.url === `/tickets/${t.id}/comments` && (user.roles.includes('Admin') || t.author.id === user.id));
      if (!ticket) throw httpError(404);
      await tickets.beforeComment?.(config); if (tickets.commentError) throw tickets.commentError;
      const body = JSON.parse(config.data);
      const comment = { id: `comment-${tickets.comments.length}`, ticketId: ticket.id, text: body.text.trim(), author: { id: user.id, displayName: user.displayName }, createdAt: '2026-10-26T09:00:00Z' };
      tickets.comments.unshift(comment); return response(comment,201);
    }
    if (!user.roles.includes('Teacher')) throw httpError(403);
    await tickets.beforeRequest?.(config); if (tickets.error) throw tickets.error;
    const body = JSON.parse(config.data);
    const created: TicketCreatedResponse = { ...body, id: `ticket-${tickets.created.length}`, number: tickets.number,
      status: 'New', priority: 'Normal', createdAt: '2026-10-24T09:00:00Z',
      classroomNumber: existing.classrooms.items.find(room => room.id === body.classroomId)?.number ?? null,
      equipmentName: existing.equipment.items.find(device => device.id === body.equipmentId)?.name ?? null };
    tickets.created.push(created); tickets.items.push({ ...testTicket, ...created, author: { id: user.id, displayName: user.displayName } });
    return response(created, tickets.status);
  });
  apiClient.defaults.adapter = transport;
  return { ...existing, tickets, transport };
}
