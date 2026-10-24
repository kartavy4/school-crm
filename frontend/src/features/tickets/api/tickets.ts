import axios from 'axios';
import { apiClient } from '../../../api/client';
import { csrfHeaders } from '../../auth/api/auth';
import type { CreateTicketRequest, TicketCreatedResponse } from '../types';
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
