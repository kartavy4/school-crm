import { useState } from 'react';
import { Alert, Button, Descriptions, Drawer, Spin } from 'antd';
import { useEquipment } from '../hooks/useEquipment';
import { equipmentErrorMessage } from '../api/errors';
import { equipmentTypes } from '../types';
import { EquipmentStatusTag } from './EquipmentStatusTag';
import { ClassroomDetailsDrawer } from '../../classrooms/components/ClassroomDetailsDrawer';
import { EquipmentMaintenanceHistory } from './EquipmentMaintenanceHistory';

export function EquipmentDetailsDrawer({ id, onClose }: { id: string; onClose: () => void }) {
  const query = useEquipment(id);
  const equipment = query.data;
  const [classroom, setClassroom] = useState<string | null>(null);
  return <Drawer open title="Сведения об оборудовании" size={520} onClose={onClose}
    extra={<Button loading={query.isFetching} onClick={() => void query.refetch()}>Обновить</Button>}>
    {query.isPending ? <Spin aria-label="Загрузка оборудования" /> : query.isError ? <Alert showIcon type="error"
      title={equipmentErrorMessage(query.error)} action={<Button onClick={() => void query.refetch()}>Повторить</Button>} /> : equipment &&
      <><Descriptions column={1} className="equipment-details" items={[
        { key: 'name', label: 'Название', children: equipment.name },
        { key: 'type', label: 'Тип', children: equipmentTypes[equipment.type] },
        { key: 'status', label: 'Статус', children: <EquipmentStatusTag status={equipment.status} /> },
        ...([['manufacturer', 'Производитель'], ['model', 'Модель'], ['serialNumber', 'Серийный номер'],
          ['inventoryNumber', 'Инвентарный номер'], ['ipAddress', 'IP-адрес'], ['macAddress', 'MAC-адрес']] as const)
          .map(([key, label]) => ({ key, label, children: equipment[key] ?? 'Не указан' })),
        { key: 'classroom', label: 'Кабинет', children: equipment.classroomId
          ? <Button type="link" onClick={() => setClassroom(equipment.classroomId)}>{equipment.classroomNumber}{equipment.classroomName ? ' — ' + equipment.classroomName : ''}</Button> : 'Не указан' },
        { key: 'location', label: 'Точное местоположение', children: equipment.locationDescription ?? 'Не указано' },
        { key: 'notes', label: 'Комментарий', children: equipment.notes ?? 'Не указан' },
        { key: 'created', label: 'Добавлено', children: new Date(equipment.createdAt).toLocaleString('ru-RU') },
        { key: 'updated', label: 'Обновлено', children: equipment.updatedAt ? new Date(equipment.updatedAt).toLocaleString('ru-RU') : 'Не изменялось' },
      ]} /><EquipmentMaintenanceHistory key={id} equipmentId={id} /></>}
    {classroom && <ClassroomDetailsDrawer id={classroom} onClose={() => setClassroom(null)} />}
  </Drawer>;
}
