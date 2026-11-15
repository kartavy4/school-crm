import { Alert, Button, Card, Col, Empty, Row, Space, Table, Tag, Typography } from 'antd';
import type { ColumnsType } from 'antd/es/table';
import { Link } from 'react-router-dom';
import { dashboardErrorMessage } from '../api/errors';
import { useAdminDashboard } from '../hooks/useDashboard';
import { dashboardPriorityLabel, dashboardStatusLabel, type DashboardTicketItem } from '../types';
import { StatCards } from './StatCards';
import { ScrollableTable } from './ScrollableTable';
import { WorkItemTable, priorityColor } from './WorkItemTable';
import { UnifiedWorkList } from './UnifiedWorkList';
import { AuditHistoryList } from './AuditHistoryList';

const recentColumns: ColumnsType<DashboardTicketItem> = [
  { title: 'Заявка', key: 'ticket', render: (_, item) => <Space wrap size={8}>
    <Link to={`/tickets/${item.id}`}>{item.title}</Link>
    <Typography.Text type="secondary">{item.number}</Typography.Text>
  </Space> },
  { title: 'Приоритет', dataIndex: 'priority', width: 130, render: (value: string) => <Tag color={priorityColor(value)}>{dashboardPriorityLabel(value)}</Tag> },
  { title: 'Статус', dataIndex: 'status', width: 130, render: (value: string) => dashboardStatusLabel('Ticket', value) },
  { title: 'Автор', dataIndex: 'authorName', width: 180 },
  { title: 'Создана', dataIndex: 'createdAt', width: 180, render: (value: string) => new Date(value).toLocaleString('ru-RU') },
];

// The administrator panel: all tickets of the school and only the assignments addressed to the administrator.
export function AdminDashboardPanel() {
  const query = useAdminDashboard();
  if (query.isError) return <Alert type="error" showIcon title={dashboardErrorMessage(query.error)}
    action={<Button onClick={() => void query.refetch()}>Повторить загрузку панели</Button>} />;
  if (query.isPending) return <Typography.Text>Загружаем панель администратора…</Typography.Text>;
  const data = query.data;
  return <Space orientation="vertical" className="page-stack" size={24}>
    <StatCards items={[
      { title: 'Новые заявки', value: data.newTickets },
      { title: 'Заявки в работе', value: data.inProgressTickets },
      { title: 'Активные заявки', value: data.activeTickets },
      { title: 'Активные поручения', value: data.activeTasks },
      { title: 'Просроченные поручения', value: data.overdueTasks, tone: data.overdueTasks > 0 ? 'danger' : undefined },
      { title: 'Критические заявки', value: data.criticalTickets, tone: data.criticalTickets > 0 ? 'danger' : undefined },
      { title: 'Критические поручения', value: data.criticalTasks, tone: data.criticalTasks > 0 ? 'danger' : undefined },
    ]} />
    <Row gutter={[20, 20]}>
      <Col xs={24} lg={12}>
        <Card title="Последние обращения" className="dashboard-card">
          <ScrollableTable label="Последние обращения">
            <Table<DashboardTicketItem> size="small" rowKey="id" columns={recentColumns} dataSource={data.recentTickets}
              pagination={false} scroll={{ x: 760 }}
              locale={{ emptyText: <Empty image={Empty.PRESENTED_IMAGE_SIMPLE} description="Заявок пока нет." /> }} />
          </ScrollableTable>
        </Card>
      </Col>
      <Col xs={24} lg={12}>
        <Card title="Критические и срочные" className="dashboard-card">
          <Space orientation="vertical" size={8}>
            <Typography.Text type="secondary">
              Критические заявки школы и ваши активные поручения со срочным приоритетом или просроченным сроком. Не более десяти записей.
            </Typography.Text>
            <WorkItemTable items={data.urgentItems} empty="Критических и срочных записей нет." label="Критические и срочные" />
          </Space>
        </Card>
      </Col>
    </Row>
    <UnifiedWorkList />
    <AuditHistoryList />
  </Space>;
}
