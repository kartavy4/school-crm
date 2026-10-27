import axios from 'axios';
import { apiClient } from '../../../api/client';
import { csrfHeaders } from '../../auth/api/auth';
import type { CreateTicketRequest, TicketCreatedResponse, TicketListQuery, TicketPage, TicketDetail, TicketAssigneeQuery, TicketAssigneePage, TicketOperation, TicketActivityQuery, TicketCommentPage, TicketHistoryPage } from '../types';
import { safeTicketsError, TicketsApiError } from './errors';

export async function createTicket(body: CreateTicketRequest, signal: AbortSignal): Promise<TicketCreatedResponse> {
  try {
    const headers = await csrfHeaders(signal);
    const response = await apiClient.post<TicketCreatedResponse>('/tickets', {
      title: body.title, description: body.description, category: body.category,
      classroomId: body.classroomId, equipmentId: body.equipmentId,
    }, { headers, signal });
    if (response.status !== 201) throw new TicketsApiError(undefined);
    return response.data;
  } catch (error) {
    if (axios.isCancel(error) || error instanceof TicketsApiError) throw error;
    throw safeTicketsError(error);
  }
}

export async function listTickets(params: TicketListQuery, signal: AbortSignal) {
  try { return (await apiClient.get<TicketPage>('/tickets', { params, signal })).data; }
  catch (error) { if (axios.isCancel(error)) throw error; throw safeTicketsError(error); }
}
export async function getTicket(id: string, signal: AbortSignal) {
  try { return (await apiClient.get<TicketDetail>(`/tickets/${id}`, { signal })).data; }
  catch (error) { if (axios.isCancel(error)) throw error; throw safeTicketsError(error); }
}
export async function listTicketAssignees(params: TicketAssigneeQuery, signal: AbortSignal) {
  try { return (await apiClient.get<TicketAssigneePage>('/tickets/assignees', { params, signal })).data; }
  catch (error) { if (axios.isCancel(error)) throw error; throw safeTicketsError(error); }
}
export async function changeTicket(operation: TicketOperation, signal: AbortSignal): Promise<void> {
  try {
    const headers = await csrfHeaders(signal);
    const body = operation.kind === 'status' ? { status: operation.status, version: operation.version }
      : operation.kind === 'priority' ? { priority: operation.priority, version: operation.version }
      : { assignedToId: operation.assignedToId, version: operation.version };
    const response = await apiClient.put(`/tickets/${operation.id}/${operation.kind}`, body, { headers, signal });
    if (response.status !== 200) throw new TicketsApiError(undefined);
  } catch (error) {
    if (axios.isCancel(error) || error instanceof TicketsApiError) throw error;
    throw safeTicketsError(error);
  }
}

export async function listTicketComments(id: string, params: TicketActivityQuery, signal: AbortSignal) {
  try { return (await apiClient.get<TicketCommentPage>(`/tickets/${id}/comments`, { params, signal })).data; }
  catch (error) { if (axios.isCancel(error)) throw error; throw safeTicketsError(error); }
}
export async function listTicketHistory(id: string, params: TicketActivityQuery, signal: AbortSignal) {
  try { return (await apiClient.get<TicketHistoryPage>(`/tickets/${id}/history`, { params, signal })).data; }
  catch (error) { if (axios.isCancel(error)) throw error; throw safeTicketsError(error); }
}
export async function addTicketComment(id: string, text: string, signal: AbortSignal): Promise<void> {
  try {
    const headers = await csrfHeaders(signal);
    const response = await apiClient.post(`/tickets/${id}/comments`, { text }, { headers, signal });
    if (response.status !== 201) throw new TicketsApiError(undefined);
  } catch (error) {
    if (axios.isCancel(error) || error instanceof TicketsApiError) throw error;
    throw safeTicketsError(error);
  }
}
