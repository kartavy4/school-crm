import { useState } from 'react';
import { Alert, Button, Card, Empty, Space, Table, Tabs, Tag, Typography } from 'antd';
import type { ColumnsType } from 'antd/es/table';
import { Link, useNavigate, useParams } from 'react-router-dom';
import { useCurrentUser } from '../../auth/hooks/useCurrentUser';
import { taskIdentity, useWorkTasks } from '../hooks/useWorkTasks';
import { taskErrorMessage } from '../api/errors';
import { calendarDate, taskPriorities, taskStatuses, type TaskScope, type WorkTaskItem } from '../types';
import { WorkTaskCreateForm } from './WorkTaskCreateForm';
import { WorkTaskDetails } from './WorkTaskDetails';

export function WorkTasksPage() {
  const { data: user } = useCurrentUser(); const { id } = useParams();
  return user && <TaskContent key={taskIdentity(user)} id={id} manager={user.roles.includes('Manager')} admin={user.roles.includes('Admin')} />;
}
function TaskContent({ id, manager, admin }: { id?: string; manager: boolean; admin: boolean }) {
  const [scope, setScope] = useState<TaskScope>(manager ? 'created' : 'assigned');
  const [creating, setCreating] = useState(false);
  const [created, setCreated] = useState(false);
  const navigate = useNavigate();
  if (!manager && !admin) return <Alert showIcon type="info" title="Доступ к поручениям не предоставлен. Раздел доступен руководителям и IT-администраторам." />;
  return <Space orientation="vertical" className="page-stack tasks-page" size={24}>
    {created && <Alert type="success" showIcon title="Поручение успешно создано." closable afterClose={() => setCreated(false)} />}
    {id ? <WorkTaskDetails key={id} id={id} /> : <>
      <div className="page-heading"><Typography.Title level={2}>{scope === 'created' ? 'Мои поручения' : 'Назначенные мне'}</Typography.Title>
        {manager && <Button type="primary" onClick={() => setCreating(true)}>Создать поручение</Button>}</div>
      {manager && admin && <Tabs activeKey={scope} onChange={key => setScope(key as TaskScope)} items={[
        { key: 'created', label: 'Мои поручения' }, { key: 'assigned', label: 'Назначенные мне' },
      ]} />}
      <WorkTaskList key={scope} scope={scope} />
    </>}
    {creating && <WorkTaskCreateForm onClose={() => setCreating(false)} onCreated={value => { setCreating(false); setCreated(true); navigate(`/tasks/${value.id}`); }} />}
  </Space>;
}
function WorkTaskList({ scope }: { scope: TaskScope }) {
  const [params, setParams] = useState({ scope, page: 1, pageSize: 20 });
  const query = useWorkTasks(params);
  const columns: ColumnsType<WorkTaskItem> = [
    { title: 'Название', dataIndex: 'title', width: 240, render: (title, row) => <Link to={`/tasks/${row.id}`}>{title}</Link> },
    { title: 'Руководитель', key: 'creator', width: 180, render: (_, row) => row.createdBy.displayName },
    { title: 'Исполнитель', key: 'assignee', width: 180, render: (_, row) => row.assignedTo.displayName },
    { title: 'Приоритет', dataIndex: 'priority', width: 140, render: (priority: WorkTaskItem['priority']) => <Tag color={{ Low: 'default', Normal: 'blue', High: 'orange', Critical: 'red' }[priority]}>{taskPriorities[priority]}</Tag> },
    { title: 'Статус', dataIndex: 'status', width: 150, render: (status: WorkTaskItem['status']) => taskStatuses[status] },
    { title: 'Срок', dataIndex: 'dueDate', width: 130, render: calendarDate },
    { title: 'Создано', dataIndex: 'createdAt', width: 180, render: value => new Date(value).toLocaleString('ru-RU') },
  ];
  return <Card><Button className="equipment-refresh" loading={query.isFetching} onClick={() => void query.refetch()}>Обновить список</Button>
    {query.isError ? <Alert type="error" showIcon title={taskErrorMessage(query.error)} action={<Button onClick={() => void query.refetch()}>Повторить</Button>} /> :
      <Table<WorkTaskItem> rowKey="id" columns={columns} dataSource={query.data?.items ?? []} scroll={{ x: 1200 }} loading={{ spinning: query.isPending, description: 'Загружаем поручения…' }}
        locale={{ emptyText: <Empty image={Empty.PRESENTED_IMAGE_SIMPLE} description="Поручений пока нет." /> }}
        pagination={{ current: params.page, pageSize: params.pageSize, total: query.data?.totalCount ?? 0, showSizeChanger: true,
          pageSizeOptions: [10, 20, 50, 100], showTotal: total => `Всего: ${total}`, onChange: (page, pageSize) => setParams(p => ({ ...p, page: p.pageSize === pageSize ? page : 1, pageSize })) }} />}
  </Card>;
}
