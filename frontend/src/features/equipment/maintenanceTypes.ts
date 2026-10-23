export interface MaintenanceRecord {
  id: string;
  equipmentId: string;
  performedOn: string;
  description: string;
  createdByDisplayName: string;
  createdAt: string;
}
export interface CreateMaintenanceRecordRequest { performedOn: string; description: string }
export interface MaintenanceListQuery { page: number; pageSize: number }
export interface MaintenanceRecordPage extends MaintenanceListQuery { items: MaintenanceRecord[]; totalCount: number }

// Calendar date, independent of the browser's timezone. Never pass this through Date/toISOString.
export function formatPerformedOn(value: string) {
  const [year, month, day] = value.split('-');
  return `${day}.${month}.${year}`;
}
