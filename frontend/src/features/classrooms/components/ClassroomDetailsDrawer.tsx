import { Alert, Button, Descriptions, Drawer, Spin } from 'antd';
import { useClassroom } from '../hooks/useClassrooms';
import { classroomsErrorMessage } from '../api/errors';

export function ClassroomDetailsDrawer({ id, onClose }: { id: string; onClose: () => void }) {
  const query = useClassroom(id);
  const classroom = query.data;
  return <Drawer open title="Сведения о кабинете" size={480} onClose={onClose}
    extra={<Button loading={query.isFetching} onClick={() => void query.refetch()}>Обновить</Button>}>
    {query.isPending ? <Spin aria-label="Загрузка кабинета" /> : query.isError ? <Alert showIcon type="error"
      title={classroomsErrorMessage(query.error)} action={<Button onClick={() => void query.refetch()}>Повторить</Button>} /> : classroom &&
      <Descriptions column={1} className="classroom-details" items={[
        { key: 'number', label: 'Номер', children: classroom.number },
        { key: 'name', label: 'Название', children: classroom.name ?? '—' },
        { key: 'floor', label: 'Этаж', children: classroom.floor ?? '—' },
        { key: 'description', label: 'Описание', children: classroom.description ?? '—' },
        { key: 'created', label: 'Создан', children: new Date(classroom.createdAt).toLocaleString('ru-RU') },
        { key: 'updated', label: 'Обновлён', children: classroom.updatedAt ? new Date(classroom.updatedAt).toLocaleString('ru-RU') : '—' },
      ]} />}
  </Drawer>;
}
