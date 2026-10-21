import { Alert, Button, Dropdown, Typography } from 'antd';
import { authErrorMessage } from '../api/errors';
import { useLogout } from '../hooks/useAuthMutations';
import { useCurrentUser } from '../hooks/useCurrentUser';

const roleNames: Record<string, string> = {
  Admin: 'IT-специалист', Manager: 'Руководитель', Teacher: 'Преподаватель',
};

export function UserMenu() {
  const { data: user } = useCurrentUser();
  const logout = useLogout();
  if (!user) return null;
  const roles = user.roles.map(role => roleNames[role] ?? role).join(', ') || 'Роли не назначены';
  return <>
    <Dropdown trigger={['click']} menu={{ items: [
      { key: 'user', label: user.displayName, disabled: true },
      { key: 'roles', label: roles, disabled: true },
      { type: 'divider' },
      { key: 'logout', label: 'Выйти', disabled: logout.isPending, onClick: () => logout.mutate() },
    ] }}>
      <Button type="text" className="user-menu" loading={logout.isPending} aria-label="Меню пользователя">
        <span className="user-menu-text">
          <Typography.Text strong>{user.displayName}</Typography.Text>
          <Typography.Text type="secondary" className="user-roles">{roles}</Typography.Text>
        </span>
        <span aria-hidden="true">⌄</span>
      </Button>
    </Dropdown>
    {logout.isError && <div className="logout-error"><Alert type="error" showIcon closable
      title={authErrorMessage(logout.error, 'logout')} onClose={() => logout.reset()}
      action={<Button loading={logout.isPending} onClick={() => logout.mutate()}>Повторить выход</Button>} /></div>}
  </>;
}
