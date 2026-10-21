import { Alert, Button, Descriptions, Drawer, Space, Spin, Typography } from 'antd';
import { useUser } from '../hooks/useUsers';
import { usersErrorMessage } from '../api/errors';
import { localDate, UserRoles, UserStatus } from './UserDisplay';

export function UserDetailsDrawer({ id, onClose }: { id: string; onClose: () => void }) {
  const query = useUser(id);
  const user = query.data;
  return <Drawer open title="Сведения о сотруднике" onClose={onClose} size={480}
    extra={<Button onClick={() => void query.refetch()} loading={query.isFetching}>Обновить</Button>}>
    {query.isPending ? <Spin aria-label="Загрузка сотрудника" /> : query.isError ? <Alert type="error" showIcon
      title={usersErrorMessage(query.error)} action={<Button onClick={() => void query.refetch()}>Повторить</Button>} /> : user &&
      <Space orientation="vertical" className="page-stack" size={16}>
        <Descriptions column={1} items={[
          { key: 'login', label: 'Логин', children: user.userName },
          { key: 'name', label: 'Имя', children: user.displayName },
          { key: 'roles', label: 'Роли', children: <UserRoles roles={user.roles} /> },
          { key: 'active', label: 'Статус', children: <UserStatus active={user.isActive} /> },
          { key: 'created', label: 'Учтён в системе', children: localDate(user.createdAt) },
          { key: 'updated', label: 'Обновлён', children: localDate(user.updatedAt) },
          { key: 'password', label: 'Обязательная смена пароля', children: user.mustChangePassword ? 'Требуется' : 'Не требуется' },
        ]} />
        <Typography.Text type="secondary">Даты показаны в часовом поясе браузера. У прежних аккаунтов дата учёта соответствует миграции, а не исторической дате регистрации.</Typography.Text>
        {user.roles.includes('Admin') && <Alert type="info" title="Учётная запись Admin защищена от изменений через управление сотрудниками." />}
      </Space>}
  </Drawer>;
}
