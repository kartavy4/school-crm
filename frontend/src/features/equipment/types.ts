export const equipmentTypes = { Printer: 'Принтер', Switch: 'Коммутатор', Computer: 'Компьютер', Scanner: 'Сканер',
  Projector: 'Проектор', Router: 'Маршрутизатор', AccessPoint: 'Точка доступа', Other: 'Другое' } as const;
export const equipmentStatuses = { Active: 'Используется', Repair: 'Неисправно / в ремонте', Reserve: 'В резерве', Retired: 'Выведено из эксплуатации' } as const;
export type EquipmentType = keyof typeof equipmentTypes;
export type EquipmentStatus = keyof typeof equipmentStatuses;

export interface EquipmentRequest {
  name: string;
  manufacturer: string | null;
  model: string | null;
  type: EquipmentType;
  serialNumber: string | null;
  inventoryNumber: string | null;
  ipAddress: string | null;
  macAddress: string | null;
  classroomId: string | null;
  locationDescription: string | null;
  status: EquipmentStatus;
  notes: string | null;
}
export interface EquipmentListItem {
  id: string;
  name: string;
  manufacturer: string | null;
  model: string | null;
  type: EquipmentType;
  inventoryNumber: string | null;
  ipAddress: string | null;
  serialNumber: string | null;
  classroomId: string | null;
  classroomNumber: string | null;
  classroomName: string | null;
  status: EquipmentStatus;
}
export interface EquipmentResponse extends EquipmentRequest {
  id: string;
  classroomNumber: string | null;
  classroomName: string | null;
  createdAt: string;
  updatedAt: string | null;
}
export const equipmentSortFields = { createdAt: 'Дата добавления', name: 'Название', manufacturer: 'Производитель',
  model: 'Модель', type: 'Тип', status: 'Статус', classroomNumber: 'Номер кабинета', inventoryNumber: 'Инвентарный номер' } as const;
export interface EquipmentListQuery {
  page: number;
  pageSize: number;
  search?: string;
  type?: EquipmentType;
  status?: EquipmentStatus;
  classroomId?: string;
  withoutClassroom?: boolean;
  sortBy?: keyof typeof equipmentSortFields;
  sortDirection?: 'asc' | 'desc';
}
export interface EquipmentPage { items: EquipmentListItem[]; page: number; pageSize: number; totalCount: number }
export type EquipmentOperation = { kind: 'create'; request: EquipmentRequest }
  | { kind: 'update'; id: string; request: EquipmentRequest } | { kind: 'delete'; id: string };
export const equipmentLimits = { name: 200, manufacturer: 120, model: 200, serialNumber: 100, inventoryNumber: 100,
  ipAddress: 45, macAddress: 17, locationDescription: 200, notes: 2000 } as const;
export const emptyEquipment: EquipmentRequest = { name: '', manufacturer: null, model: null, type: 'Printer',
  serialNumber: null, inventoryNumber: null, ipAddress: null, macAddress: null, classroomId: null,
  locationDescription: null, status: 'Active', notes: null };
export const equipmentDeleteWarning = 'Оборудование будет удалено из реестра. Для техники, выведенной из эксплуатации, рекомендуется установить статус “Выведено из эксплуатации” вместо удаления';
