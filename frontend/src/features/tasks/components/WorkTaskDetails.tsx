import { Alert, Button, Card, Descriptions, Skeleton, Space, Typography } from 'antd';
import { Link } from 'react-router-dom';
import { useWorkTask } from '../hooks/useWorkTasks';
import { taskErrorMessage } from '../api/errors';
import { calendarDate, taskPriorities, taskStatuses } from '../types';

export function WorkTaskDetails({ id }: { id: string }) {
  const query = useWorkTask(id);
  const task = query.data;
  return <Space orientation="vertical" className="page-stack" size={24}>
    <Link to="/tasks">К списку поручений</Link>
    {query.isError ? <Alert type="error" showIcon title={taskErrorMessage(query.error)} action={<Button onClick={() => void query.refetch()}>Повторить</Button>} /> :
      query.isPending ? <Skeleton active title={{ width: '60%' }} /> : task && <Card>
        <Typography.Title level={2}>{task.title}</Typography.Title>
        <Descriptions column={1} items={[
          { key: 'description', label: 'Описание', children: <span className="task-description">{task.description ?? 'Не указано'}</span> },
          { key: 'creator', label: 'Руководитель', children: task.createdBy.displayName },
          { key: 'assignee', label: 'Исполнитель', children: task.assignedTo.displayName },
          { key: 'priority', label: 'Приоритет', children: taskPriorities[task.priority] },
          { key: 'date', label: 'Срок выполнения', children: calendarDate(task.dueDate) },
          { key: 'status', label: 'Статус', children: taskStatuses[task.status] },
          { key: 'equipment', label: 'Связанное оборудование', children: task.equipment ? [task.equipment.name,
            task.equipment.classroomNumber ? `каб. ${task.equipment.classroomNumber}` : null].filter(Boolean).join(' · ') : 'Не указано' },
          { key: 'created', label: 'Дата создания', children: new Date(task.createdAt).toLocaleString('ru-RU') },
        ]} />
      </Card>}
  </Space>;
}
