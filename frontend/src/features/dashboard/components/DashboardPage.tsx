import { useState } from 'react';
import { Alert, Space, Tabs, Typography } from 'antd';
import { useCurrentUser } from '../../auth/hooks/useCurrentUser';
import { AdminDashboardPanel } from './AdminDashboardPanel';
import { ManagerDashboardPanel } from './ManagerDashboardPanel';
import { ServiceHealthCard } from './ServiceHealthCard';
import { TeacherDashboardPanel } from './TeacherDashboardPanel';

type PanelKind = 'admin' | 'manager' | 'teacher';

function panelContent(kind: PanelKind) {
  if (kind === 'admin') return <AdminDashboardPanel />;
  if (kind === 'manager') return <ManagerDashboardPanel />;
  return <TeacherDashboardPanel />;
}

// Every applicable role gets its own clearly labelled panel. An additional role never widens the scope of a panel.
export function DashboardPage() {
  const { data: user } = useCurrentUser();
  const [active, setActive] = useState<string | undefined>(undefined);
  if (!user) return null;
  const panels: { key: PanelKind; label: string }[] = [];
  if (user.roles.includes('Admin')) panels.push({ key: 'admin', label: 'Администратор' });
  if (user.roles.includes('Manager')) panels.push({ key: 'manager', label: 'Руководитель' });
  if (user.roles.includes('Teacher')) panels.push({ key: 'teacher', label: 'Преподаватель' });
  return <Space orientation="vertical" className="page-stack" size={24}>
    <div className="page-heading">
      <div>
        <Typography.Text type="secondary">Главная</Typography.Text>
        <Typography.Title level={2}>Панель работы</Typography.Title>
        <Typography.Paragraph type="secondary" className="page-description">
          Заявки и поручения на сегодня: активное, срочное и просроченное.
        </Typography.Paragraph>
      </div>
    </div>
    {!panels.length && <Alert type="info" showIcon title="Панель недоступна для вашей роли." />}
    {panels.length === 1 && panelContent(panels[0].key)}
    {panels.length > 1 && <Tabs activeKey={active ?? panels[0].key} onChange={setActive}
      items={panels.map(panel => ({ key: panel.key, label: panel.label, children: panelContent(panel.key) }))} />}
    <ServiceHealthCard />
  </Space>;
}
