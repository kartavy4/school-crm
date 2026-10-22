import { useEffect, useState } from 'react';
import { Alert, Button, Card, Empty, Input, Space, Table, Typography } from 'antd';
import type { ColumnsType } from 'antd/es/table';
import { useCurrentUser } from '../../auth/hooks/useCurrentUser';
import { useClassrooms } from '../hooks/useClassrooms';
import { classroomsErrorMessage } from '../api/errors';
import type { ClassroomListQuery, ClassroomResponse } from '../types';
import { ClassroomDetailsDrawer } from './ClassroomDetailsDrawer';
import { ClassroomFormDialog } from './ClassroomFormDialog';

export function ClassroomsPage() {
  const { data: user } = useCurrentUser();
  return user && <ClassroomRegistry key={user.id} admin={user.roles.includes('Admin')} />;
}

function ClassroomRegistry({ admin }: { admin: boolean }) {
  const [params, setParams] = useState<ClassroomListQuery>({ page: 1, pageSize: 20 });
  const [search, setSearch] = useState('');
  const [detail, setDetail] = useState<string | null>(null);
  const [edit, setEdit] = useState<{ id?: string } | null>(null);
  const [success, setSuccess] = useState(false);
  useEffect(() => {
    if ((search.trim() || undefined) === params.search) return;
    const timeout = window.setTimeout(() => setParams(value => ({ ...value, search: search.trim() || undefined, page: 1 })), 350);
    return () => window.clearTimeout(timeout);
  }, [search, params.search]);
  const query = useClassrooms(params);
  useEffect(() => {
    if (!query.isSuccess || query.data.items.length || params.page === 1) return;
    setParams(value => ({ ...value, page: Math.max(1, Math.ceil(query.data.totalCount / value.pageSize)) }));
  }, [query.isSuccess, query.data, params.page]);
  const begin = (id?: string) => { setSuccess(false); setEdit({ id }); };
  const columns: ColumnsType<ClassroomResponse> = [
    { title: 'Номер', dataIndex: 'number', width: 120 },
    { title: 'Название', dataIndex: 'name', width: 220, render: value => value ?? '—' },
    { title: 'Этаж', dataIndex: 'floor', width: 90, render: value => value ?? '—' },
    { title: 'Описание', dataIndex: 'description', width: 260, render: (value: string | null) => value
      ? value.length > 120 ? value.slice(0, 120) + '…' : value : '—' },
    { title: 'Действия', key: 'actions', width: 180, render: (_, classroom) => <Space orientation="vertical" align="start" size={0}>
      <Button type="link" onClick={() => setDetail(classroom.id)}>Сведения</Button>
      {admin && <Button type="link" onClick={() => begin(classroom.id)}>Редактировать</Button>}
    </Space> },
  ];
  return <Space orientation="vertical" className="page-stack classrooms-page" size={24}>
    <div className="page-heading classrooms-heading">
      <div><Typography.Title level={2}>Кабинеты</Typography.Title>
        <Typography.Paragraph type="secondary" className="page-description">Реестр помещений школы</Typography.Paragraph></div>
      {admin && <Button type="primary" onClick={() => begin()}>Добавить кабинет</Button>}
    </div>
    {success && <Alert type="success" showIcon title="Кабинет сохранён" closable onClose={() => setSuccess(false)} />}
    <Card>
      <Space wrap className="classrooms-filters" size={12}>
        <Input aria-label="Поиск кабинетов" placeholder="Номер или название" allowClear maxLength={256} value={search}
          onChange={event => setSearch(event.target.value)} />
        <Button loading={query.isFetching} onClick={() => void query.refetch()}>Обновить список</Button>
      </Space>
      {query.isError ? <Alert showIcon type="error" title={classroomsErrorMessage(query.error)}
        action={<Button loading={query.isFetching} onClick={() => void query.refetch()}>Повторить</Button>} /> :
        <Table<ClassroomResponse> rowKey="id" columns={columns} dataSource={query.data?.items ?? []} scroll={{ x: 870 }}
          loading={{ spinning: query.isPending, description: 'Загружаем кабинеты…' }}
          locale={{ emptyText: <Empty image={Empty.PRESENTED_IMAGE_SIMPLE} description={params.search ? 'Кабинеты не найдены' : 'Кабинетов пока нет'} /> }}
          pagination={{ current: params.page, pageSize: params.pageSize, total: query.data?.totalCount ?? 0,
            showSizeChanger: true, pageSizeOptions: [10, 20, 50, 100], showTotal: total => `Всего: ${total}`,
            onChange: (page, pageSize) => setParams(value => ({ ...value, page: pageSize === value.pageSize ? page : 1, pageSize })) }} />}
    </Card>
    {detail && <ClassroomDetailsDrawer id={detail} onClose={() => setDetail(null)} />}
    {admin && edit && <ClassroomFormDialog id={edit.id} onClose={() => setEdit(null)}
      onSuccess={() => { setEdit(null); setSuccess(true); }} />}
  </Space>;
}
