import { useEffect, useState } from 'react';
import { Alert, Button, Card, Dropdown, Empty, Input, Select, Space, Table, Typography } from 'antd';
import type { ColumnsType } from 'antd/es/table';
import { useUsers } from '../hooks/useUsers';
import { usersErrorMessage } from '../api/errors';
import type { StaffRole, TemporaryPasswordResponse, UserListQuery, UserResponse } from '../types';
import { UserActionDialog, type UserAction } from './UserActionDialog';
import { UserDetailsDrawer } from './UserDetailsDrawer';
import { TemporaryPasswordDialog } from './TemporaryPasswordDialog';
import { localDate, staffRoleOptions, UserRoles, UserStatus } from './UserDisplay';

export function UsersPage() {
  const [params, setParams] = useState<UserListQuery>({ page: 1, pageSize: 20 });
  const [search, setSearch] = useState('');
  const [action, setAction] = useState<UserAction | null>(null);
  const [detail, setDetail] = useState<string | null>(null);
  const [password, setPassword] = useState<TemporaryPasswordResponse | null>(null);
  const [success, setSuccess] = useState(false);
  useEffect(() => {
    if ((search.trim() || undefined) === params.search) return;
    const timeout = window.setTimeout(() => setParams(value => ({ ...value, search: search.trim() || undefined, page: 1 })), 350);
    return () => window.clearTimeout(timeout);
  }, [search, params.search]);
  const query = useUsers(params);
  // A mutation can remove the last matching record on the last page.
  useEffect(() => {
    if (!query.isSuccess || query.data.items.length || params.page === 1) return;
    setParams(value => ({ ...value, page: Math.max(1, Math.ceil(query.data.totalCount / value.pageSize)) }));
  }, [query.isSuccess, query.data, params.page]);
  const begin = (next: UserAction) => { setSuccess(false); setAction(next); };
  const columns: ColumnsType<UserResponse> = [
    { title: 'Логин', dataIndex: 'userName', width: 170 },
    { title: 'Имя', dataIndex: 'displayName', width: 200 },
    { title: 'Роли', key: 'roles', width: 220, render: (_, user) => <UserRoles roles={user.roles} /> },
    { title: 'Статус', key: 'active', width: 120, render: (_, user) => <UserStatus active={user.isActive} /> },
    { title: 'Учтён в системе', dataIndex: 'createdAt', width: 160, render: localDate },
    { title: 'Действия', key: 'actions', width: 190, render: (_, user) => <Space orientation="vertical" align="start" size={0}>
      <Button type="link" onClick={() => setDetail(user.id)}>Сведения</Button>
      {user.roles.includes('Admin') ? <Typography.Text type="secondary" className="protected-admin">Аккаунт Admin защищён</Typography.Text> :
        <Dropdown trigger={['click']} menu={{ items: [
          { key: 'update', label: 'Редактировать', onClick: () => begin({ kind: 'update', id: user.id }) },
          { key: 'roles', label: 'Изменить роли', onClick: () => begin({ kind: 'roles', id: user.id }) },
          { key: 'active', label: user.isActive ? 'Отключить' : 'Включить', danger: user.isActive,
            onClick: () => begin({ kind: user.isActive ? 'disable' : 'enable', id: user.id }) },
          { key: 'reset-password', label: 'Сбросить пароль', danger: true, disabled: !user.isActive,
            onClick: () => begin({ kind: 'reset-password', id: user.id }) },
        ] }}><Button aria-label={`Действия: ${user.userName}`}>Действия</Button></Dropdown>}
    </Space> },
  ];
  const filtered = Boolean(params.search || params.role || params.isActive !== undefined);
  return <Space orientation="vertical" className="page-stack users-page" size={24}>
    <div className="page-heading users-heading">
      <div><Typography.Title level={2}>Сотрудники</Typography.Title>
        <Typography.Paragraph className="page-description" type="secondary">Учётные записи и доступ к SchoolCRM</Typography.Paragraph></div>
      <Button type="primary" onClick={() => begin({ kind: 'create' })}>Добавить сотрудника</Button>
    </div>
    {success && <Alert type="success" title="Изменения сохранены" showIcon closable onClose={() => setSuccess(false)} />}
    <Card>
      <Space wrap className="users-filters" size={12}>
        <Input aria-label="Поиск сотрудников" placeholder="Логин или имя" maxLength={256} allowClear value={search}
          onChange={event => { setSearch(event.target.value); }} />
        <Select<StaffRole | ''> aria-label="Фильтр по роли" value={params.role ?? ''}
          options={[{ value: '', label: 'Все роли' }, ...staffRoleOptions]}
          onChange={role => setParams(value => ({ ...value, page: 1, role: role || undefined }))} />
        <Select aria-label="Фильтр по активности" value={params.isActive === undefined ? 'all' : String(params.isActive)}
          options={[{ value: 'all', label: 'Все статусы' }, { value: 'true', label: 'Активные' }, { value: 'false', label: 'Отключённые' }]}
          onChange={active => setParams(value => ({ ...value, page: 1, isActive: active === 'all' ? undefined : active === 'true' }))} />
        <Button loading={query.isFetching} onClick={() => void query.refetch()}>Обновить список</Button>
      </Space>
      {query.isError ? <Alert type="error" showIcon title={usersErrorMessage(query.error)}
        action={<Button loading={query.isFetching} onClick={() => void query.refetch()}>Повторить</Button>} /> :
        <Table<UserResponse> rowKey="id" columns={columns} dataSource={query.data?.items ?? []}
          loading={{ spinning: query.isPending, tip: 'Загружаем сотрудников…' }} scroll={{ x: 1060 }}
          locale={{ emptyText: <Empty image={Empty.PRESENTED_IMAGE_SIMPLE} description={filtered ? 'Сотрудники не найдены' : 'Сотрудников пока нет'} /> }}
          pagination={{ current: params.page, pageSize: params.pageSize, total: query.data?.totalCount ?? 0,
            showSizeChanger: true, pageSizeOptions: [10, 20, 50, 100], showTotal: total => `Всего: ${total}`,
            onChange: (page, pageSize) => setParams(value => ({ ...value, page: pageSize === value.pageSize ? page : 1, pageSize })) }} />}
    </Card>
    {detail && <UserDetailsDrawer id={detail} onClose={() => setDetail(null)} />}
    {action && <UserActionDialog action={action} onClose={() => setAction(null)} onPassword={setPassword}
      onSuccess={() => { setAction(null); setSuccess(true); }} />}
    {password && <TemporaryPasswordDialog value={password} onClose={() => setPassword(null)} />}
  </Space>;
}
