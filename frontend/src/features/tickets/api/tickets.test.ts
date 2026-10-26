import { AxiosError } from 'axios';
import { beforeEach, expect, it } from 'vitest';
import { mockTicketsServer } from '../../../test/ticketsServer';
import { httpError } from '../../../test/authServer';
import { createTicket } from './tickets';
import { safeTicketsError, TicketsApiError } from './errors';
import type { CreateTicketRequest } from '../types';

let mock: ReturnType<typeof mockTicketsServer>;
beforeEach(() => { mock = mockTicketsServer(); });
const request: CreateTicketRequest = { title: 'Проблема', description: 'Описание', category: 'Other', classroomId: null, equipmentId: null };
it('uses the existing client with a fresh CSRF, signal, five-field allowlist and server response', async () => {
  const controller = new AbortController();
  for (let i = 0; i < 2; i++) {
    const response = await createTicket({ ...request, number: 'spoof', createdById: 'spoof', status: 'Closed', priority: 'Critical' } as CreateTicketRequest, controller.signal);
    expect(response.number).toBe('IT-000847');
  }
  const posts = mock.transport.mock.calls.map(([config]) => config).filter(config => config.url === '/tickets');
  expect(posts).toHaveLength(2); expect(mock.server.csrfCalls).toBe(2);
  for (const post of posts) {
    expect(JSON.parse(post.data)).toEqual(request); expect(post.signal).toBe(controller.signal); expect(post.headers?.['X-CSRF-TOKEN']).toBe('user-csrf');
  }
});
it('does not post after CSRF fails and accepts only an actual 201', async () => {
  mock.server.csrfError = httpError(400); await expect(createTicket(request, new AbortController().signal)).rejects.toBeInstanceOf(TicketsApiError);
  expect(mock.tickets.created).toHaveLength(0);
  mock.server.csrfError = null; mock.tickets.status = 200;
  await expect(createTicket(request, new AbortController().signal)).rejects.toBeInstanceOf(TicketsApiError);
});
it('discards Axios internals and unknown fields while preserving known validation and session errors', () => {
  const error = httpError(400); error.response!.data.errors = { Title: ['Уточните название'], PasswordHash: ['secret'], Description: [12] };
  error.config = { headers: {} } as AxiosError['config'];
  expect(safeTicketsError(error).fields).toEqual({ title: ['Уточните название'] });
  expect(safeTicketsError(error)).not.toHaveProperty('config');
  const required = httpError(403); required.response!.data.code = 'password_change_required';
  expect(safeTicketsError(required).passwordChangeRequired).toBe(true);
});

it('passes all list filters and abort signals and uses distinct read endpoints', async () => {
  const { listTickets, getTicket, listTicketAssignees } = await import('./tickets');
  const { testTicket } = await import('../../../test/ticketsServer'); mock.tickets.items = [{ ...testTicket }];
  const signal = new AbortController().signal; const params = { page: 2, pageSize: 10, search: '%_\\', category: 'PrintersScanners', status: 'New', classroomId: 'room' } as const;
  await listTickets(params, signal); await getTicket(testTicket.id, signal); await listTicketAssignees({ page: 1, pageSize: 20, search: 'IT' }, signal);
  const calls = mock.transport.mock.calls.map(([config]) => config).filter(c => c.url?.startsWith('/tickets'));
  expect(calls.map(c => c.url)).toEqual(['/tickets', '/tickets/ticket-42', '/tickets/assignees']); expect(calls[0].params).toEqual(params); expect(calls.every(c => c.signal === signal)).toBe(true);
});
it('uses a separate allowlist for each PUT with a fresh CSRF and required version', async () => {
  const { changeTicket } = await import('./tickets'); const { testTicket } = await import('../../../test/ticketsServer'); mock.tickets.items = [{ ...testTicket }];
  const signal = new AbortController().signal;
  await changeTicket({ kind: 'status', id: testTicket.id, version: 42, status: 'Waiting' }, signal);
  await changeTicket({ kind: 'priority', id: testTicket.id, version: 43, priority: 'Critical' }, signal);
  await changeTicket({ kind: 'assignee', id: testTicket.id, version: 44, assignedToId: null }, signal);
  const puts = mock.transport.mock.calls.map(([config]) => config).filter(c => c.method === 'put');
  expect(puts.map(c => JSON.parse(c.data))).toEqual([{ status: 'Waiting', version: 42 }, { priority: 'Critical', version: 43 }, { assignedToId: null, version: 44 }]);
  expect(mock.server.csrfCalls).toBe(3); expect(puts.every(c => c.signal === signal && c.headers?.['X-CSRF-TOKEN'] === 'user-csrf')).toBe(true);
});
