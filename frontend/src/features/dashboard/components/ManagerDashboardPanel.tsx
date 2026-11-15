import { Alert, Button, Card, Col, Row, Space, Table, Typography } from 'antd';
import { dashboardErrorMessage } from '../api/errors';
import { useManagerDashboard } from '../hooks/useDashboard';
import { dashboardPriorityLabel, type DashboardPriorityCount } from '../types';
import { StatCards } from './StatCards';
import { WorkItemTable } from './WorkItemTable';

const distributionColumns = [
  { title: 'Приоритет', dataIndex: 'priority', key: 'priority', render: (value: string) => dashboardPriorityLabel(value) },
  { title: 'Поручений', dataIndex: 'count', key: 'count', align: 'right' as const },
];

// The manager panel shows only the assignments created by the current manager.
export function ManagerDashboardPanel() {
  const query = useManagerDashboard();
  if (query.isError) return <Alert type="error" showIcon title={dashboardErrorMessage(query.error)}
    action={<Button onClick={() => void query.refetch()}>Повторить загрузку панели</Button>} />;
  if (query.isPending) return <Typography.Text>Загружаем панель руководителя…</Typography.Text>;
  const data = query.data;
  return <Space orientation="vertical" className="page-stack" size={24}>
    <StatCards items={[
      { title: 'Активные поручения', value: data.activeTasks },
      { title: 'Просроченные поручения', value: data.overdueTasks, tone: data.overdueTasks > 0 ? 'danger' : undefined },
      { title: 'Выполненные поручения', value: data.completedTasks },
      { title: 'Всего поручений', value: data.totalTasks },
    ]} />
    <Row gutter={[20, 20]}>
      <Col xs={24} lg={10}>
        <Card title="Распределение по приоритетам" className="dashboard-card">
          <Table<DashboardPriorityCount> size="small" rowKey="priority" columns={distributionColumns}
            dataSource={data.priorityDistribution} pagination={false}
            locale={{ emptyText: 'Активных поручений нет.' }} />
        </Card>
      </Col>
      <Col xs={24} lg={14}>
        <Card title="Срочные поручения" className="dashboard-card">
          <WorkItemTable items={data.urgentTasks} empty="Активных поручений нет." label="Срочные поручения" />
        </Card>
      </Col>
    </Row>
  </Space>;
}
