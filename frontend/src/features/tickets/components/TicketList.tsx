import { useEffect, useState } from 'react';
import { Alert, Button, Card, Empty, Input, Select, Space, Table, Typography } from 'antd';
import type { ColumnsType } from 'antd/es/table';
import { Link } from 'react-router-dom';
import { ClassroomPicker } from '../../equipment/components/ClassroomPicker';
import { useTickets } from '../hooks/useTickets';
import { ticketReadErrorMessage } from '../api/errors';
import { ticketCategories, ticketStatuses, type TicketListItem, type TicketListQuery } from '../types';
import { TicketPriorityTag, TicketStatusTag } from './TicketDetails';

export function TicketList({ admin, teacher }: { admin: boolean; teacher: boolean }) {
  const [params, setParams] = useState<TicketListQuery>({ page: 1, pageSize: 20 });
  const [search, setSearch] = useState('');
  useEffect(() => {
    if (search.trim() === (params.search ?? '')) return;
    const timeout = window.setTimeout(() => setParams(p => ({ ...p, page: 1, search: search.trim() || undefined })), 350);
    return () => window.clearTimeout(timeout);
  }, [search, params.search]);
  const query = useTickets(params);
  useEffect(() => {
    if (query.isSuccess && !query.data.items.length && params.page > 1)
      setParams(p => ({ ...p, page: Math.max(1, Math.ceil(query.data.totalCount / p.pageSize)) }));
  }, [query.isSuccess, query.data, params.page]);
  const filtered = !!(params.search || params.status || params.category || params.classroomId);
  const columns: ColumnsType<TicketListItem> = [
    { title: 'Номер', dataIndex: 'number', width: 140, render: (number, row) => <Link to={`/tickets/${row.id}`}>{number}</Link> },
    { title: 'Название', dataIndex: 'title', width: 240 },
    { title: 'Категория', dataIndex: 'category', width: 220, render: (category: TicketListItem['category']) => ticketCategories[category] },
    { title: 'Статус', dataIndex: 'status', width: 140, render: (status: TicketListItem['status']) => <TicketStatusTag status={status} /> },
    { title: 'Приоритет', dataIndex: 'priority', width: 140, render: (priority: TicketListItem['priority']) => <TicketPriorityTag priority={priority} /> },
    { title: 'Автор', key: 'author', width: 180, render: (_, row) => row.author.displayName },
    { title: 'Кабинет', dataIndex: 'classroomNumber', width: 110, render: value => value ?? 'Не указан' },
    { title: 'Исполнитель', key: 'assignee', width: 180, render: (_, row) => row.assignee?.displayName ?? 'Не назначен' },
    { title: 'Создана', dataIndex: 'createdAt', width: 170, render: value => new Date(value).toLocaleString('ru-RU') },
  ];
  const update = (change: Partial<TicketListQuery>) => setParams(p => ({ ...p, ...change, page: 1 }));
  return <section id="ticket-list" className="page-stack">
    <div className="page-heading"><Typography.Title level={2}>{admin ? 'Все заявки' : 'Мои заявки'}</Typography.Title>
      {teacher && <Button href="#ticket-create">Создать заявку</Button>}</div>
    <Card><div className="ticket-filters">
      <Input aria-label="Поиск заявок" placeholder="Номер или название" value={search} allowClear maxLength={200} onChange={event => setSearch(event.target.value)} />
      <Select aria-label="Фильтр статуса" placeholder="Все статусы" value={params.status} allowClear options={Object.entries(ticketStatuses).map(([value, label]) => ({ value, label }))} onChange={status => update({ status })} />
      <Select aria-label="Фильтр категории" placeholder="Все категории" value={params.category} allowClear options={Object.entries(ticketCategories).map(([value, label]) => ({ value, label }))} onChange={category => update({ category })} />
      <div><label htmlFor="ticket-classroom-filter">Фильтр кабинета</label><ClassroomPicker placeholder="Все кабинеты" id="ticket-classroom-filter" value={params.classroomId} onChange={value => update({ classroomId: value ?? undefined })} /></div>
      <Button onClick={() => { setSearch(''); setParams(p => ({ page: 1, pageSize: p.pageSize })); }}>Сбросить фильтры</Button>
    </div><Space wrap className="equipment-refresh"><Button loading={query.isFetching} onClick={() => void query.refetch()}>Обновить список</Button></Space>
      {query.isError ? <Alert showIcon type="error" title={ticketReadErrorMessage(query.error)} action={<Button onClick={() => void query.refetch()}>Повторить</Button>} /> :
        <Table<TicketListItem> rowKey="id" columns={columns} dataSource={query.data?.items ?? []} scroll={{ x: 1620 }}
          loading={{ spinning: query.isPending, description: 'Загружаем заявки…' }}
          locale={{ emptyText: <Empty image={Empty.PRESENTED_IMAGE_SIMPLE} description={filtered ? 'По заданным условиям заявки не найдены. Сбросьте фильтры.' : 'Заявок пока нет.'} /> }}
          pagination={{ current: params.page, pageSize: params.pageSize, total: query.data?.totalCount ?? 0,
            showSizeChanger: true, pageSizeOptions: [10, 20, 50, 100], showTotal: total => `Всего: ${total}`,
            onChange: (page, pageSize) => setParams(p => ({ ...p, page: pageSize === p.pageSize ? page : 1, pageSize })) }} />}
    </Card>
  </section>;
}
