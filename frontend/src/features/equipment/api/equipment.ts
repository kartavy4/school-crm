import axios from 'axios';
import { apiClient } from '../../../api/client';
import { csrfHeaders } from '../../auth/api/auth';
import type { EquipmentListQuery, EquipmentOperation, EquipmentPage, EquipmentResponse } from '../types';
import { safeEquipmentError } from './errors';
import type { CreateMaintenanceRecordRequest, MaintenanceListQuery, MaintenanceRecordPage } from '../maintenanceTypes';

async function request<T>(run: () => Promise<T>): Promise<T> {
  try { return await run(); }
  catch (error) {
    if (axios.isCancel(error)) throw error;
    throw safeEquipmentError(error);
  }
}

export function listEquipment(params: EquipmentListQuery, signal: AbortSignal) {
  return request(async () => (await apiClient.get<EquipmentPage>('/equipment', { params, signal })).data);
}

export function getEquipment(id: string, signal: AbortSignal) {
  return request(async () => (await apiClient.get<EquipmentResponse>(`/equipment/${encodeURIComponent(id)}`, { signal })).data);
}

export function changeEquipment(operation: EquipmentOperation, signal: AbortSignal): Promise<void> {
  return request(async () => {
    const headers = await csrfHeaders(signal);
    if (operation.kind === 'create') await apiClient.post('/equipment', operation.request, { headers, signal });
    else if (operation.kind === 'delete') await apiClient.delete(`/equipment/${encodeURIComponent(operation.id)}`, { headers, signal });
    else await apiClient.put(`/equipment/${encodeURIComponent(operation.id)}`, operation.request, { headers, signal });
  });
}

export function listMaintenance(equipmentId: string, params: MaintenanceListQuery, signal: AbortSignal) {
  return request(async () => (await apiClient.get<MaintenanceRecordPage>(`/equipment/${encodeURIComponent(equipmentId)}/maintenance`, { params, signal })).data);
}

export function createMaintenance(equipmentId: string, body: CreateMaintenanceRecordRequest, signal: AbortSignal): Promise<void> {
  return request(async () => {
    const headers = await csrfHeaders(signal);
    await apiClient.post(`/equipment/${encodeURIComponent(equipmentId)}/maintenance`,
      { performedOn: body.performedOn, description: body.description }, { headers, signal });
  });
}
