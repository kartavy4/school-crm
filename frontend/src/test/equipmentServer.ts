import { AxiosHeaders, type AxiosRequestConfig, type AxiosResponse } from 'axios';
import { vi } from 'vitest';
import { apiClient } from '../api/client';
import { httpError } from './authServer';
import { mockClassroomsServer } from './classroomsServer';
import type { EquipmentResponse } from '../features/equipment/types';
import type { MaintenanceRecord } from '../features/equipment/maintenanceTypes';
export const testEquipment: EquipmentResponse = { id: 'fictional-equipment', name: 'Принтер 207', manufacturer: 'Kyocera', model: 'P3150dn',
  type: 'Printer', serialNumber: '00123', inventoryNumber: 'ИНВ-01', ipAddress: '192.168.10.103', macAddress: '00:11:22:AA:BB:CC',
  classroomId: 'fictional-classroom', classroomNumber: '101А', classroomName: 'Информатика', locationDescription: 'У окна',
  status: 'Active', notes: '<b>Обычный текст</b>\nВторая строка', createdAt: '2026-10-22T08:00:00Z', updatedAt: null };
export function mockEquipmentServer() {
  const classrooms = mockClassroomsServer();
  const equipment = { items: structuredClone([testEquipment]), error: null as unknown,
    beforeRequest: null as ((config: AxiosRequestConfig) => Promise<void>) | null };
  const maintenance = { items: [] as MaintenanceRecord[], error: null as unknown,
    beforeRequest: null as ((config: AxiosRequestConfig) => Promise<void>) | null };
  const transport = vi.fn(async (config: AxiosRequestConfig): Promise<AxiosResponse> => {
    if (!config.url?.startsWith('/equipment')) return classrooms.transport(config);
    await equipment.beforeRequest?.(config);
    if (equipment.error) throw equipment.error;
    if (!classrooms.server.user) throw httpError(401);
    const id = config.url.split('/')[2]; const record = equipment.items.find(item => item.id === id);
    let data: unknown; let status = 200;
    if (config.url.endsWith('/maintenance')) {
      await maintenance.beforeRequest?.(config);
      if (maintenance.error) throw maintenance.error;
      if (!record) throw httpError(404);
      if (config.method === 'get') {
        const { page, pageSize } = config.params;
        const items = maintenance.items.filter(item => item.equipmentId === id);
        data = { items: structuredClone(items.slice((page - 1) * pageSize, page * pageSize)), totalCount: items.length, page, pageSize };
      } else {
        if (!classrooms.server.user.roles.includes('Admin')) throw httpError(403);
        const body = JSON.parse(config.data);
        const created: MaintenanceRecord = { ...body, id: `record-${maintenance.items.length}`, equipmentId: id,
          createdByDisplayName: classrooms.server.user.displayName, createdAt: '2026-10-23T09:00:00Z' };
        maintenance.items.unshift(created); data = created; status = 201;
      }
    } else if (config.method === 'get' && !id) {
      const { page, pageSize, search, type, status, classroomId, withoutClassroom, sortBy, sortDirection } = config.params;
      const term = search?.toLocaleLowerCase();
      const items = equipment.items.filter(item => (!term || [item.name, item.manufacturer, item.model, item.ipAddress, item.serialNumber, item.inventoryNumber]
        .some(value => value?.toLocaleLowerCase().includes(term))) && (!type || item.type === type) && (!status || item.status === status)
        && (!classroomId || item.classroomId === classroomId) && (!withoutClassroom || item.classroomId === null));
      if (sortBy) items.sort((a, b) => {
        const left = a[sortBy as keyof EquipmentResponse]; const right = b[sortBy as keyof EquipmentResponse];
        if (left == null || right == null) return left == null ? (right == null ? a.id.localeCompare(b.id) : 1) : -1;
        return String(left).localeCompare(String(right)) * (sortDirection === 'desc' ? -1 : 1) || a.id.localeCompare(b.id);
      });
      data = { items: structuredClone(items.slice((page - 1) * pageSize, page * pageSize)), totalCount: items.length, page, pageSize };
    } else if (config.method === 'get') {
      if (!record) throw httpError(404);
      data = structuredClone(record);
    } else {
      if (!classrooms.server.user.roles.includes('Admin')) throw httpError(403);
      if (config.method === 'delete') {
        if (!record) throw httpError(404);
        equipment.items = equipment.items.filter(item => item.id !== id); status = 204;
      } else {
        const body = JSON.parse(config.data);
        if (config.method === 'post') {
          const created = { ...testEquipment, ...body, id: 'created-equipment' }; equipment.items.push(created); data = created; status = 201;
        } else {
          if (!record) throw httpError(404);
          Object.assign(record, body); data = structuredClone(record);
        }
      }
    }
    return { data, status, statusText: 'OK', headers: new AxiosHeaders(), config } as AxiosResponse;
  });
  apiClient.defaults.adapter = transport;
  return { ...classrooms, equipment, maintenance, transport };
}
