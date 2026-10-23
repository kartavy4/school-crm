import { useEffect, useState } from 'react';
import { Alert, Button, Divider, Empty, Pagination, Space, Spin, Typography } from 'antd';
import { useCurrentUser } from '../../auth/hooks/useCurrentUser';
import { maintenanceErrorMessage } from '../api/errors';
import { useMaintenance } from '../hooks/useMaintenance';
import { formatPerformedOn, type MaintenanceListQuery } from '../maintenanceTypes';
import { MaintenanceFormDialog } from './MaintenanceFormDialog';

export function EquipmentMaintenanceHistory({ equipmentId }: { equipmentId: string }) {
  const { data: user } = useCurrentUser();
  const [params, setParams] = useState<MaintenanceListQuery>({ page: 1, pageSize: 20 });
  const [adding, setAdding] = useState(false);
  const [success, setSuccess] = useState(false);
  const query = useMaintenance(equipmentId, params);
  useEffect(() => {
    if (!query.isSuccess || query.data.items.length || params.page === 1) return;
    setParams(value => ({ ...value, page: Math.max(1, Math.ceil(query.data.totalCount / value.pageSize)) }));
  }, [query.isSuccess, query.data, params.page]);
  return <section aria-label="История обслуживания" className="maintenance-history">
    <Divider />
    <Typography.Title level={4}>История обслуживания</Typography.Title>
    <Space wrap className="maintenance-actions">
      {user?.roles.includes('Admin') && !user.mustChangePassword && <Button type="primary" onClick={() => { setSuccess(false); setAdding(true); }}>Добавить запись об обслуживании</Button>}
      <Button loading={query.isFetching} onClick={() => void query.refetch()}>Обновить историю</Button>
    </Space>
    {success && <Alert type="success" showIcon title="Запись об обслуживании добавлена" />}
    {query.isPending ? <Spin aria-label="Загрузка истории обслуживания" /> : query.isError ? <Alert type="error" showIcon title={maintenanceErrorMessage(query.error)}
      action={<Button onClick={() => void query.refetch()}>Повторить</Button>} /> : <>
      {query.data.items.length === 0 ? <Empty image={Empty.PRESENTED_IMAGE_SIMPLE} description="История обслуживания пока пуста" /> :
        <ul className="maintenance-records">{query.data.items.map(record => <li key={record.id}>
          <Typography.Text strong>Дата обслуживания: {formatPerformedOn(record.performedOn)}</Typography.Text>
          <Typography.Paragraph className="maintenance-description">{record.description}</Typography.Paragraph>
          <div>Добавил: {record.createdByDisplayName}</div>
          <Typography.Text type="secondary">Создано: {new Date(record.createdAt).toLocaleString('ru-RU')}</Typography.Text>
        </li>)}</ul>}
      {query.data.totalCount > 0 && <Pagination size="small" current={params.page} pageSize={params.pageSize} total={query.data.totalCount}
        showSizeChanger pageSizeOptions={[10, 20, 50, 100]} showTotal={total => `Всего записей: ${total}`}
        onChange={(page, pageSize) => setParams(value => ({ page: pageSize === value.pageSize ? page : 1, pageSize }))} />}
    </>}
    {adding && user?.roles.includes('Admin') && !user.mustChangePassword && <MaintenanceFormDialog equipmentId={equipmentId}
      onClose={() => setAdding(false)} onRefresh={() => void query.refetch()}
      onSuccess={() => { setAdding(false); setSuccess(true); setParams(value => ({ ...value, page: 1 })); }} />}
  </section>;
}
