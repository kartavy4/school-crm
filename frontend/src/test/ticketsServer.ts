import { AxiosHeaders, type AxiosRequestConfig, type AxiosResponse } from 'axios';
import { vi } from 'vitest';
import { apiClient } from '../api/client';
import { httpError } from './authServer';
import { mockEquipmentServer } from './equipmentServer';
import type { TicketCreatedResponse } from '../features/tickets/types';

export function mockTicketsServer() {
  const existing = mockEquipmentServer();
  const tickets = { error: null as unknown, status: 201, number: 'IT-000847', created: [] as TicketCreatedResponse[],
    beforeRequest: null as ((config: AxiosRequestConfig) => Promise<void>) | null };
  const transport = vi.fn(async (config: AxiosRequestConfig): Promise<AxiosResponse> => {
    if (config.url !== '/tickets') return existing.transport(config);
    const author = existing.server.user;
    if (!author) throw httpError(401);
    if (!author.roles.includes('Teacher')) throw httpError(403);
    await tickets.beforeRequest?.(config);
    if (tickets.error) throw tickets.error;
    const body = JSON.parse(config.data);
    const created: TicketCreatedResponse = { ...body, id: `ticket-${tickets.created.length}`, number: tickets.number,
      status: 'New', priority: 'Normal', createdAt: '2026-10-24T09:00:00Z',
      classroomNumber: existing.classrooms.items.find(room => room.id === body.classroomId)?.number ?? null,
      equipmentName: existing.equipment.items.find(device => device.id === body.equipmentId)?.name ?? null };
    tickets.created.push(created);
    return { data: created, status: tickets.status, statusText: 'Created', headers: new AxiosHeaders(), config } as AxiosResponse;
  });
  apiClient.defaults.adapter = transport;
  return { ...existing, tickets, transport };
}
