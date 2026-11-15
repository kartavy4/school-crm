import { useState } from 'react';
import { Alert, Button, Card, Empty, Pagination, Space, Table, Tag, Typography } from 'antd';
import type { ColumnsType } from 'antd/es/table';
import { Link } from 'react-router-dom';
import { dashboardErrorMessage } from '../api/errors';
import { useAdminHistory } from '../hooks/useDashboard';
import { dashboardCalendarDate, dashboardEventLabel, dashboardPriorityLabel, dashboardStatusLabel, type DashboardAuditItem } from '../types';
import { ScrollableTable } from './ScrollableTable';

function eventText(item: DashboardAuditItem): string {
  const kind = item.kind;
  switch (item.eventType) {
    case 'Created': return kind === 'Ticket' ? 'Заявка создана' : 'Поручение создано';
    case 'StatusChanged': return `Статус: ${item.oldStatus ? dashboardStatusLabel(kind, item.oldStatus) : '—'} → ${item.newStatus ? dashboardStatusLabel(kind, item.newStatus) : '—'}`;
    case 'Closed': return `Заявка закрыта: ${item.oldStatus ? dashboardStatusLabel(kind, item.oldStatus) : '—'} → Закрыта`;
    case 'Completed': return `Поручение выполнено: ${item.oldStatus ? dashboardStatusLabel(kind, item.oldStatus) : '—'} → Выполнено`;
    case 'Cancelled': return `Поручение отменено: ${item.oldStatus ? dashboardStatusLabel(kind, item.oldStatus) : '—'} → Отменено`;
    case 'PriorityChanged': return `Приоритет: ${item.oldPriority ? dashboardPriorityLabel(item.oldPriority) : '—'} → ${item.newPriority ? dashboardPriorityLabel(item.newPriority) : '—'}`;
    case 'DueDateChanged': return `Срок: ${item.oldDueDate ? dashboardCalendarDate(item.oldDueDate) : '—'} → ${item.newDueDate ? dashboardCalendarDate(item.newDueDate) : '—'}`;
    case 'AssigneeChanged': return 'Исполнитель изменён';
    default: return dashboardEventLabel(item.eventType);
  }
}

const columns: ColumnsType<DashboardAuditItem> = [
  { title: 'Запись', key: 'record', render: (_, item) => <Space wrap size={8}>
    <Tag>{item.kind === 'Ticket' ? 'Заявка' : 'Поручение'}</Tag>
    <Link to={item.kind === 'Ticket' ? `/tickets/${item.entityId}` : `/tasks/${item.entityId}`}>{item.title}</Link>
    {item.reference && <Typography.Text type="secondary">{item.reference}</Typography.Text>}
  </Space> },
  { title: 'Событие', key: 'event', render: (_, item) => eventText(item) },
  { title: 'Кто', dataIndex: 'actorName', width: 180 },
  { title: 'Когда', dataIndex: 'createdAt', width: 180, render: (value: string) => new Date(value).toLocaleString('ru-RU') },
];

// The history reuses the recorded events of tickets and assignments: no separate audit storage exists.
export function AuditHistoryList() {
  const [params, setParams] = useState({ page: 1, pageSize: 20 });
  const query = useAdminHistory(params);
  return <Card title="История значимых действий" className="dashboard-card">
    <Space orientation="vertical" className="page-stack" size={16}>
      <Space wrap>
        <Button loading={query.isFetching} onClick={() => void query.refetch()}>Обновить историю</Button>
      </Space>
      {query.isError ? <Alert type="error" showIcon title={dashboardErrorMessage(query.error)}
        action={<Button onClick={() => void query.refetch()}>Повторить загрузку</Button>} />
        : query.isPending ? <Typography.Text>Загружаем историю…</Typography.Text>
          : <>
            <Typography.Text type="secondary">События всех заявок и поручений, назначенных вам.</Typography.Text>
            <ScrollableTable label="История значимых действий">
              <Table<DashboardAuditItem> size="small" rowKey={item => `${item.kind}-${item.eventId}`}
                columns={columns} dataSource={query.data.items} pagination={false} scroll={{ x: 820 }}
                locale={{ emptyText: <Empty image={Empty.PRESENTED_IMAGE_SIMPLE} description="Записанных событий пока нет." /> }} />
            </ScrollableTable>
            <Pagination aria-label="Страницы истории действий" current={params.page} pageSize={params.pageSize}
              total={query.data.totalCount} responsive
              onChange={(page, pageSize) => setParams(current => ({ page: pageSize !== current.pageSize ? 1 : page, pageSize }))} />
          </>}
    </Space>
  </Card>;
}
