import { Tag } from 'antd';
import { equipmentStatuses, type EquipmentStatus } from '../types';
const colors = { Active: 'green', Repair: 'orange', Reserve: 'blue', Retired: 'default' } as const;
export function EquipmentStatusTag({ status }: { status: EquipmentStatus }) {
  return <Tag color={colors[status]}>{equipmentStatuses[status]}</Tag>;
}
