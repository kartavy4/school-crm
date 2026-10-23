import { useEffect, useState } from 'react';
import { Alert, Button, Card, Empty, Space, Table, Typography } from 'antd';
import type { ColumnsType } from 'antd/es/table';
import { useCurrentUser } from '../../auth/hooks/useCurrentUser';
import { useEquipmentList } from '../hooks/useEquipment';
import { equipmentErrorMessage } from '../api/errors';
import { equipmentTypes, type EquipmentListItem, type EquipmentListQuery } from '../types';
import { EquipmentStatusTag } from './EquipmentStatusTag';
import { EquipmentDetailsDrawer } from './EquipmentDetailsDrawer';
import { EquipmentFormDialog } from './EquipmentFormDialog';
import { EquipmentFilters } from './EquipmentFilters';
import { EquipmentDeleteDialog } from './EquipmentDeleteDialog';

export function EquipmentPage() {
  const { data: user } = useCurrentUser();
  return user && <EquipmentRegistry key={user.id} admin={user.roles.includes('Admin')} />;
}
function EquipmentRegistry({ admin }: { admin: boolean }) {
  const [params, setParams] = useState<EquipmentListQuery>({ page: 1, pageSize: 20 });
  const [search, setSearch] = useState('');
  useEffect(() => {
    if (search.trim() === (params.search ?? '')) return;
    const timeout = window.setTimeout(() => setParams(value => ({ ...value, page: 1, search: search.trim() || undefined })), 350);
    return () => window.clearTimeout(timeout);
  }, [search, params.search]);
  const [detail, setDetail] = useState<string | null>(null);
  const [edit, setEdit] = useState<{ id?: string } | null>(null);
  const [deleting, setDeleting] = useState<EquipmentListItem | null>(null);
  const [success, setSuccess] = useState('');
  const query = useEquipmentList(params);
  useEffect(() => {
    if (!query.isSuccess || query.data.items.length || params.page === 1) return;
    setParams(value => ({ ...value, page: Math.max(1, Math.ceil(query.data.totalCount / value.pageSize)) }));
  }, [query.isSuccess, query.data, params.page]);
  const filtered = !!(params.search || params.type || params.status || params.classroomId || params.withoutClassroom);
  const reset = () => { setSearch(''); setParams(value => ({ page: 1, pageSize: value.pageSize })); };
  const begin = (id?: string) => { setSuccess(''); setEdit({ id }); };
  const columns: ColumnsType<EquipmentListItem> = [
    { title: 'Название', dataIndex: 'name', width: 220 },
    { title: 'Тип', dataIndex: 'type', width: 150, render: (value: EquipmentListItem['type']) => equipmentTypes[value] },
    { title: 'Производитель / модель', key: 'model', width: 200, render: (_, item) => [item.manufacturer, item.model].filter(Boolean).join(' / ') || '—' },
    { title: 'Инвентарный номер', dataIndex: 'inventoryNumber', width: 160, render: value => value ?? '—' },
    { title: 'IP-адрес', dataIndex: 'ipAddress', width: 170, render: value => value ?? '—' },
    { title: 'Серийный номер', dataIndex: 'serialNumber', width: 160, render: value => value ?? '—' },
    { title: 'Кабинет', dataIndex: 'classroomNumber', width: 120, render: value => value ?? 'Не указан' },
    { title: 'Статус', dataIndex: 'status', width: 210, render: (status: EquipmentListItem['status']) => <EquipmentStatusTag status={status} /> },
    { title: 'Действия', key: 'actions', width: 180, render: (_, item) => <Space orientation="vertical" align="start" size={0}>
      <Button type="link" onClick={() => setDetail(item.id)}>Сведения</Button>
      {admin && <><Button type="link" onClick={() => begin(item.id)}>Редактировать</Button>
        <Button type="link" danger onClick={() => { setSuccess(''); setDeleting(item); }}>Удалить</Button></>}
    </Space> },
  ];
  return <Space orientation="vertical" className="page-stack equipment-page" size={24}>
    <div className="page-heading equipment-heading"><div><Typography.Title level={2}>Оборудование</Typography.Title>
      <Typography.Paragraph type="secondary" className="page-description">Реестр школьной IT-техники</Typography.Paragraph></div>
      {admin && <Button type="primary" onClick={() => begin()}>Добавить оборудование</Button>}
    </div>
    {success && <Alert type="success" showIcon title={success} closable onClose={() => setSuccess('')} />}
    <Card><EquipmentFilters params={params} search={search} onSearch={setSearch} onReset={reset}
      onChange={change => setParams(value => ({ ...value, ...change, page: 1 }))} />
      <Button className="equipment-refresh" loading={query.isFetching} onClick={() => void query.refetch()}>Обновить список</Button>
      {query.isError ? <Alert showIcon type="error" title={equipmentErrorMessage(query.error)}
        action={<Button loading={query.isFetching} onClick={() => void query.refetch()}>Повторить</Button>} /> :
        <Table<EquipmentListItem> rowKey="id" columns={columns} dataSource={query.data?.items ?? []} scroll={{ x: 1570 }}
          loading={{ spinning: query.isPending, description: 'Загружаем оборудование…' }}
          locale={{ emptyText: <Empty image={Empty.PRESENTED_IMAGE_SIMPLE} description={filtered ? 'По заданным условиям оборудование не найдено. Сбросьте фильтры.' : 'В реестре нет оборудования.'} /> }}
          pagination={{ current: params.page, pageSize: params.pageSize, total: query.data?.totalCount ?? 0,
            showSizeChanger: true, pageSizeOptions: [10, 20, 50, 100], showTotal: total => `Всего: ${total}`,
            onChange: (page, pageSize) => setParams(value => ({ ...value, page: pageSize === value.pageSize ? page : 1, pageSize })) }} />}
    </Card>
    {detail && <EquipmentDetailsDrawer id={detail} onClose={() => setDetail(null)} />}
    {admin && edit && <EquipmentFormDialog id={edit.id} onClose={() => setEdit(null)} onSuccess={() => { setEdit(null); setSuccess('Оборудование сохранено'); }} />}
    {admin && deleting && <EquipmentDeleteDialog id={deleting.id} name={deleting.name} onClose={() => setDeleting(null)}
      onSuccess={() => { if (detail === deleting.id) setDetail(null); setDeleting(null); setSuccess('Оборудование удалено'); }} />}
  </Space>;
}
