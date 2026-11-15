import { Empty, Space, Table, Tag, Typography } from 'antd';
import type { ColumnsType } from 'antd/es/table';
import { Link } from 'react-router-dom';
import { dashboardCalendarDate, dashboardPriorityLabel, dashboardStatusLabel, type DashboardWorkItem } from '../types';
import { ScrollableTable } from './ScrollableTable';

export function priorityColor(priority: string): string | undefined {
  return priority === 'Critical' ? 'red' : priority === 'High' ? 'orange' : undefined;
}

const columns: ColumnsType<DashboardWorkItem> = [
  { title: 'Название', key: 'title', render: (_, item) => <Space wrap size={8}>
    <Link to={item.kind === 'Ticket' ? `/tickets/${item.id}` : `/tasks/${item.id}`}>{item.title}</Link>
    <Typography.Text type="secondary">{item.kind === 'Ticket' ? 'Заявка' : 'Поручение'}{item.reference ? ` · ${item.reference}` : ''}</Typography.Text>
  </Space> },
  { title: 'Приоритет', dataIndex: 'priority', width: 130, render: (value: string) => <Tag color={priorityColor(value)}>{dashboardPriorityLabel(value)}</Tag> },
  { title: 'Статус', dataIndex: 'status', width: 140, render: (value: string, item) => dashboardStatusLabel(item.kind, value) },
  { title: 'Срок', dataIndex: 'dueDate', width: 160, render: (value: string | null, item) => value
    ? <Typography.Text type={item.isOverdue ? 'danger' : undefined}>{dashboardCalendarDate(value)}{item.isOverdue ? ' (просрочено)' : ''}</Typography.Text>
    : <Typography.Text type="secondary">Не задан</Typography.Text> },
];

// A link is only rendered for a record the current user may open: tickets of the school for an administrator,
// own requests for a teacher and own assignments for an administrator or a manager.
export function WorkItemTable({ items, empty, label = 'Заявки и поручения' }: {
  items: DashboardWorkItem[];
  empty: string;
  label?: string;
}) {
  return <ScrollableTable label={label}>
    <Table<DashboardWorkItem> size="small" rowKey={item => `${item.kind}-${item.id}`} columns={columns}
      dataSource={items} pagination={false} scroll={{ x: 720 }}
      locale={{ emptyText: <Empty image={Empty.PRESENTED_IMAGE_SIMPLE} description={empty} /> }} />
  </ScrollableTable>;
}
