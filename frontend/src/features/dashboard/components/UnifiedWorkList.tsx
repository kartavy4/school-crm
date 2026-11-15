import { Alert, Button, Card, Pagination, Select, Space, Typography } from 'antd';
import { dashboardErrorMessage } from '../api/errors';
import { useAdminWork } from '../hooks/useDashboard';
import type { DashboardWorkQuery } from '../types';
import { WorkItemTable } from './WorkItemTable';
import { useState } from 'react';

// The unified list of the assignments of the current administrator: tickets and assignments in one order.
export function UnifiedWorkList() {
  const [params, setParams] = useState<DashboardWorkQuery>({ page: 1, pageSize: 20, kind: 'all' });
  const query = useAdminWork(params);
  return <Card title="Единый список назначенной работы" className="dashboard-card">
    <Space orientation="vertical" className="page-stack" size={16}>
      <Space wrap>
        <Select aria-label="Тип работы" value={params.kind} style={{ width: 200 }}
          options={[{ value: 'all', label: 'Заявки и поручения' }, { value: 'ticket', label: 'Только заявки' },
            { value: 'task', label: 'Только поручения' }]}
          onChange={kind => setParams(current => ({ ...current, page: 1, kind }))} />
        <Button loading={query.isFetching} onClick={() => void query.refetch()}>Обновить</Button>
      </Space>
      {query.isError ? <Alert type="error" showIcon title={dashboardErrorMessage(query.error)}
        action={<Button onClick={() => void query.refetch()}>Повторить загрузку</Button>} />
        : query.isPending ? <Typography.Text>Загружаем список работы…</Typography.Text>
          : <>
            <Typography.Text type="secondary">Сортировка: приоритет, затем ближайший срок, затем новые записи.</Typography.Text>
            <WorkItemTable items={query.data.items} empty="Назначенной активной работы пока нет."
              label="Единый список назначенной работы" />
            <Pagination aria-label="Страницы назначенной работы" current={params.page} pageSize={params.pageSize}
              total={query.data.totalCount} responsive
              onChange={(page, pageSize) => setParams(current => ({ ...current, page: pageSize !== current.pageSize ? 1 : page, pageSize }))} />
          </>}
    </Space>
  </Card>;
}
