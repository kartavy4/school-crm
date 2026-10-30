import { useState } from 'react';
import { Button, Layout, Menu, Space, Typography } from 'antd';
import { Link, Outlet, useLocation } from 'react-router-dom';
import { UserMenu } from '../../features/auth/components/UserMenu';
import { useCurrentUser } from '../../features/auth/hooks/useCurrentUser';

const navigation = [
  { key: '/', title: 'Главная' },
  { key: '/tickets', title: 'Заявки' },
  { key: '/equipment', title: 'Оборудование' },
  { key: '/classrooms', title: 'Кабинеты' },
  { key: '/tasks', title: 'Поручения' },
];

export function AppLayout() {
  const { data: user } = useCurrentUser();
  const visibleNavigation = navigation.filter(item => item.key !== '/tasks' || user?.roles.some(role => role === 'Manager' || role === 'Admin'));
  const items = user?.roles.includes('Admin') ? [...visibleNavigation, { key: '/users', title: 'Сотрудники' }] : visibleNavigation;
  const { pathname } = useLocation();
  const [collapsed, setCollapsed] = useState(false);
  return (
    <Layout className="app-shell">
      <Layout.Sider width={224} theme="light" breakpoint="lg" collapsedWidth={0}
        collapsed={collapsed} onBreakpoint={setCollapsed} trigger={null} inert={collapsed}>
        <Link to="/" className="brand" aria-label="SchoolCRM — главная">
          <span className="brand-mark" aria-hidden="true">S</span>
          <span>SchoolCRM</span>
        </Link>
        <div className="navigation-label">РАБОЧЕЕ ПРОСТРАНСТВО</div>
        <nav id="primary-navigation" aria-label="Основная навигация">
          <Menu mode="inline" selectedKeys={[pathname]} items={items.map(item => ({
            key: item.key,
            label: <Link to={item.key}>{item.title}</Link>,
          }))} />
        </nav>
        <div className="sidebar-caption">IT-служба школы</div>
      </Layout.Sider>
      <Layout>
        <Layout.Header className="app-header">
          <Space>
            <Button className="menu-toggle" aria-label={collapsed ? 'Открыть меню' : 'Закрыть меню'}
              aria-expanded={!collapsed} aria-controls="primary-navigation"
              onClick={() => setCollapsed(value => !value)}>Меню</Button>
            <Typography.Text className="header-caption">Система IT-поддержки</Typography.Text>
          </Space>
          <UserMenu />
        </Layout.Header>
        <Layout.Content className="app-content" id="main-content">
          <Outlet />
        </Layout.Content>
        <Layout.Footer className="app-footer">SchoolCRM · IT-служба школы</Layout.Footer>
      </Layout>
    </Layout>
  );
}
