import { Alert, Button, Card, Col, Empty, Row, Space, Table, Tag, Typography } from 'antd';
import type { ColumnsType } from 'antd/es/table';
import { Link } from 'react-router-dom';
import { dashboardErrorMessage } from '../api/errors';
import { useTeacherDashboard } from '../hooks/useDashboard';
import { dashboardPriorityLabel, dashboardStatusLabel, type DashboardTicketItem, type DashboardTicketStatusChange } from '../types';
import { StatCards } from './StatCards';
import { ScrollableTable } from './ScrollableTable';
import { priorityColor } from './WorkItemTable';

const openColumns: ColumnsType<DashboardTicketItem> = [
  { title: 'Заявка', key: 'ticket', render: (_, item) => <Space wrap size={8}>
    <Link to={`/tickets/${item.id}`}>{item.title}</Link>
    <Typography.Text type="secondary">{item.number}</Typography.Text>
  </Space> },
  { title: 'Приоритет', dataIndex: 'priority', width: 130, render: (value: string) => <Tag color={priorityColor(value)}>{dashboardPriorityLabel(value)}</Tag> },
  { title: 'Статус', dataIndex: 'status', width: 130, render: (value: string) => dashboardStatusLabel('Ticket', value) },
  { title: 'Создана', dataIndex: 'createdAt', width: 180, render: (value: string) => new Date(value).toLocaleString('ru-RU') },
];

const changeColumns: ColumnsType<DashboardTicketStatusChange> = [
  { title: 'Заявка', key: 'ticket', render: (_, item) => <Space wrap size={8}>
    <Link to={`/tickets/${item.ticketId}`}>{item.ticketTitle}</Link>
    <Typography.Text type="secondary">{item.ticketNumber}</Typography.Text>
  </Space> },
  { title: 'Статус', key: 'status', render: (_, item) => `${item.oldStatus ? dashboardStatusLabel('Ticket', item.oldStatus) : '—'} → ${item.newStatus ? dashboardStatusLabel('Ticket', item.newStatus) : '—'}` },
  { title: 'Кто', dataIndex: 'actorName', width: 180 },
  { title: 'Когда', dataIndex: 'createdAt', width: 180, render: (value: string) => new Date(value).toLocaleString('ru-RU') },
];

// The teacher panel shows only the own tickets of the current teacher.
export function TeacherDashboardPanel() {
  const query = useTeacherDashboard();
  if (query.isError) return <Alert type="error" showIcon title={dashboardErrorMessage(query.error)}
    action={<Button onClick={() => void query.refetch()}>Повторить загрузку панели</Button>} />;
  if (query.isPending) return <Typography.Text>Загружаем панель преподавателя…</Typography.Text>;
  const data = query.data;
  return <Space orientation="vertical" className="page-stack" size={24}>
    <StatCards items={[
      { title: 'Открытые заявки', value: data.openTickets },
      { title: 'Всего заявок', value: data.totalTickets },
    ]} />
    <Card title="Быстро создать обращение" className="dashboard-card">
      <Space orientation="vertical" size={8}>
        <Typography.Text>Опишите проблему — заявка сразу попадёт в работу IT-службы.</Typography.Text>
        <Link to="/tickets#ticket-create"><Button type="primary">Создать заявку</Button></Link>
      </Space>
    </Card>
    <Row gutter={[20, 20]}>
      <Col xs={24} lg={12}>
        <Card title="Мои открытые заявки" className="dashboard-card">
          <ScrollableTable label="Мои открытые заявки">
            <Table<DashboardTicketItem> size="small" rowKey="id" columns={openColumns} dataSource={data.openTicketsList}
              pagination={false} scroll={{ x: 700 }}
              locale={{ emptyText: <Empty image={Empty.PRESENTED_IMAGE_SIMPLE} description="Открытых заявок нет." /> }} />
          </ScrollableTable>
        </Card>
      </Col>
      <Col xs={24} lg={12}>
        <Card title="Последние изменения статусов" className="dashboard-card">
          <ScrollableTable label="Последние изменения статусов">
            <Table<DashboardTicketStatusChange> size="small" rowKey={item => `${item.ticketId}-${item.eventId}`}
              columns={changeColumns} dataSource={data.recentStatusChanges} pagination={false} scroll={{ x: 700 }}
              locale={{ emptyText: <Empty image={Empty.PRESENTED_IMAGE_SIMPLE} description="Изменений статусов пока нет." /> }} />
          </ScrollableTable>
        </Card>
      </Col>
    </Row>
  </Space>;
}
