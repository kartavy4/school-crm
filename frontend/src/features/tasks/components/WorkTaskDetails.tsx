import { useState } from 'react';
import { Alert, Button, Card, Descriptions, Skeleton, Space, Tag, Typography } from 'antd';
import { Link } from 'react-router-dom';
import { useCurrentUser } from '../../auth/hooks/useCurrentUser';
import { useWorkTask, useWorkTaskStatus } from '../hooks/useWorkTasks';
import { taskErrorMessage, taskStatusErrorMessage, unknownTaskOutcome, WorkTasksApiError } from '../api/errors';
import { calendarDate, taskPriorities, taskStatuses, type WorkTaskItem } from '../types';

export function TaskStatusTag({ status }: { status: WorkTaskItem['status'] }) {
  return <Tag color={{ New: 'blue', InProgress: 'processing', Blocked: 'orange', Completed: 'green', Cancelled: 'default' }[status]}>{taskStatuses[status]}</Tag>;
}
export function TaskOverdueTag({ task }: { task: WorkTaskItem }) {
  return task.isOverdue && task.status !== 'Completed' && task.status !== 'Cancelled' ? <Tag color="red">Просрочено</Tag> : null;
}
const actions: Record<WorkTaskItem['status'], { status: WorkTaskItem['status']; label: string }[]> = {
  New: [{ status: 'InProgress', label: 'Взять в работу' }, { status: 'Blocked', label: 'Заблокировано' }, { status: 'Completed', label: 'Выполнено' }],
  InProgress: [{ status: 'Blocked', label: 'Заблокировано' }, { status: 'Completed', label: 'Выполнено' }],
  Blocked: [{ status: 'InProgress', label: 'Продолжить работу' }, { status: 'Completed', label: 'Выполнено' }],
  Completed: [], Cancelled: [],
};
const date = (value: string | null) => value ? new Date(value).toLocaleString('ru-RU') : '—';
export function WorkTaskDetails({ id }: { id: string }) {
  const { data: user } = useCurrentUser();
  const [needsRefresh, setNeedsRefresh] = useState(false);
  const [saved, setSaved] = useState(false);
  const query = useWorkTask(id, !needsRefresh);
  const operation = useWorkTaskStatus(() => { setSaved(true); setNeedsRefresh(false); }, error => {
    setNeedsRefresh(unknownTaskOutcome(error) || error instanceof WorkTasksApiError && error.status === 409);
  });
  const reload = async () => {
    const result = await query.refetch();
    if (result.isSuccess) { operation.reset(); setNeedsRefresh(false); setSaved(false); }
  };
  const task = query.data;
  const canExecute = user?.roles.includes('Admin') && task?.assignedTo.id === user.id;
  return <Space orientation="vertical" className="page-stack" size={24}>
    <Link to="/tasks">К списку поручений</Link>
    <Button loading={query.isFetching} disabled={operation.isPending} onClick={() => void reload()}>Обновить данные</Button>
    {saved && <Alert type="success" showIcon title="Статус поручения сохранён." />}
    {operation.isError && <Alert type={needsRefresh ? 'warning' : 'error'} showIcon title={taskStatusErrorMessage(operation.error)} />}
    {query.isError ? <Alert type="error" showIcon title={taskErrorMessage(query.error)} action={<Button disabled={operation.isPending} onClick={() => void reload()}>Повторить</Button>} /> :
      query.isPending ? <Skeleton active title={{ width: '60%' }} /> : task && <Card>
        <Typography.Title level={2}>{task.title}</Typography.Title>
        <TaskOverdueTag task={task} />
        <Descriptions column={1} items={[
          { key: 'description', label: 'Описание', children: <span className="task-description">{task.description ?? 'Не указано'}</span> },
          { key: 'creator', label: 'Руководитель', children: task.createdBy.displayName },
          { key: 'assignee', label: 'Исполнитель', children: task.assignedTo.displayName },
          { key: 'priority', label: 'Приоритет', children: taskPriorities[task.priority] },
          { key: 'date', label: 'Срок выполнения', children: calendarDate(task.dueDate) },
          { key: 'status', label: 'Статус', children: <TaskStatusTag status={task.status} /> },
          { key: 'equipment', label: 'Связанное оборудование', children: task.equipment ? [task.equipment.name,
            task.equipment.classroomNumber ? `каб. ${task.equipment.classroomNumber}` : null].filter(Boolean).join(' · ') : 'Не указано' },
          { key: 'created', label: 'Дата создания', children: date(task.createdAt) },
          { key: 'updated', label: 'Дата изменения', children: date(task.updatedAt) },
          { key: 'completed', label: 'Дата завершения', children: date(task.completedAt) },
        ]} />
        {canExecute && actions[task.status].length > 0 && <Space wrap className="task-status-actions" aria-label="Выполнение поручения">
          {actions[task.status].map(action => <Button key={action.status} type={action.status === 'Completed' ? 'primary' : 'default'}
            loading={operation.isPending && operation.variables?.status === action.status} disabled={operation.isPending || needsRefresh || query.isFetching}
            onClick={() => { setSaved(false); setNeedsRefresh(true); operation.submit({ id, status: action.status, version: task.version }); }}>{action.label}</Button>)}
        </Space>}
      </Card>}
  </Space>;
}
