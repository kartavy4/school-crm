import { useRef, useState } from 'react';
import { Alert, Button, Card, Descriptions, Skeleton, Space, Tag, Typography } from 'antd';
import { Link } from 'react-router-dom';
import { useCurrentUser } from '../../auth/hooks/useCurrentUser';
import { useCancelWorkTask, useWorkTask, useWorkTaskManagement, useWorkTaskStatus } from '../hooks/useWorkTasks';
import { taskCancelErrorMessage, taskErrorMessage, taskManagementErrorMessage, taskStatusErrorMessage, unknownTaskOutcome, WorkTasksApiError } from '../api/errors';
import { calendarDate, taskPriorities, taskStatuses, type WorkTaskItem } from '../types';
import { WorkTaskManagementPanel, type TaskManagementValues } from './WorkTaskManagementPanel';
import { WorkTaskComments } from './WorkTaskComments';
import { WorkTaskHistory } from './WorkTaskHistory';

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
  const [message, setMessage] = useState<string | null>(null);
  const [savedCount, setSavedCount] = useState(0);
  const [pending, setPending] = useState(false);
  // One synchronous guard for every change of the assignment: the status, the manager fields, the
  // cancellation and the explicit refresh never overlap, even inside the same tick.
  const busy = useRef(false);
  // A conflict or an unknown outcome blocks every parent action until a successful explicit refresh.
  const blocked = useRef(false);
  const query = useWorkTask(id, !needsRefresh && !pending);
  const begin = (allowBlocked = false) => {
    if (busy.current || (blocked.current && !allowBlocked)) return false;
    busy.current = true; setPending(true); return true;
  };
  const settle = () => { busy.current = false; setPending(false); };
  // One guard for every change of the assignment: an unknown outcome or a conflict blocks all parent actions.
  const failure = (error: unknown) => {
    if (unknownTaskOutcome(error) || error instanceof WorkTasksApiError && error.status === 409) {
      blocked.current = true; setNeedsRefresh(true);
    }
  };
  const confirmed = (text: string) => {
    blocked.current = false; setMessage(text); setNeedsRefresh(false); setSavedCount(count => count + 1);
  };
  const operation = useWorkTaskStatus(() => confirmed('Статус поручения сохранён.'), failure, settle);
  const management = useWorkTaskManagement(() => confirmed('Параметры поручения сохранены.'), failure, settle);
  const cancellation = useCancelWorkTask(() => confirmed('Поручение отменено.'), failure, settle);
  const reload = async () => {
    if (!begin(true)) return;
    try {
      const result = await query.refetch();
      // Only a successful explicit refresh releases the block and resets the draft of the manager.
      if (result.isSuccess) {
        blocked.current = false; setNeedsRefresh(false);
        operation.reset(); management.reset(); cancellation.reset();
        setMessage(null); setSavedCount(count => count + 1);
      }
    } finally { settle(); }
  };
  const task = query.data;
  const canExecute = user?.roles.includes('Admin') && task?.assignedTo.id === user.id;
  const canManage = user?.roles.includes('Manager') && task?.createdBy.id === user.id;
  const parentPending = pending || operation.isPending || management.isPending || cancellation.isPending;
  // A revoked or rejected access hides the private card; a temporary failure keeps the card and the draft.
  const accessError = query.isError && !unknownTaskOutcome(query.error);
  const transientError = query.isError && unknownTaskOutcome(query.error);
  const parentBlocked = needsRefresh || parentPending || query.isFetching || query.isError;
  return <Space orientation="vertical" className="page-stack" size={24}>
    <Link to="/tasks">К списку поручений</Link>
    <Button loading={query.isFetching} disabled={parentPending} onClick={() => void reload()}>Обновить данные</Button>
    {message && <Alert type="success" showIcon title={message} />}
    {operation.isError && <Alert type={needsRefresh ? 'warning' : 'error'} showIcon title={taskStatusErrorMessage(operation.error)} />}
    {management.isError && <Alert type={needsRefresh ? 'warning' : 'error'} showIcon title={taskManagementErrorMessage(management.error)} />}
    {cancellation.isError && <Alert type={needsRefresh ? 'warning' : 'error'} showIcon title={taskCancelErrorMessage(cancellation.error)} />}
    {transientError && <Alert type="warning" showIcon title={taskErrorMessage(query.error)} action={<Button disabled={parentPending} onClick={() => void reload()}>Повторить</Button>} />}
    {accessError ? <Alert type="error" showIcon title={taskErrorMessage(query.error)} action={<Button disabled={parentPending} onClick={() => void reload()}>Повторить</Button>} /> :
      query.isPending ? <Skeleton active title={{ width: '60%' }} />
      // The card keeps its own stack: a flat fragment would change the number of the outer children and remount the panels.
      : task ? <Space orientation="vertical" className="page-stack" size={24}>
        <Card>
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
              loading={operation.isPending && operation.variables?.status === action.status} disabled={parentBlocked}
              onClick={() => { if (!begin()) return; setMessage(null); operation.submit({ id, status: action.status, version: task.version }); }}>{action.label}</Button>)}
          </Space>}
        </Card>
        {canManage && <WorkTaskManagementPanel task={task} disabled={parentBlocked} pending={parentPending}
          savedCount={savedCount}
          onSave={(values: TaskManagementValues) => { if (!begin()) return; setMessage(null); management.submit({ id, ...values }); }}
          onCancel={() => { if (!begin()) return; setMessage(null); cancellation.submit({ id, version: task.version }); }} />}
        <WorkTaskComments id={id} />
        <WorkTaskHistory id={id} />
      </Space> : null}
  </Space>;
}
