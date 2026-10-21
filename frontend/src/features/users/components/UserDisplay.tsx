import { Space, Tag } from 'antd';
import type { UserRole } from '../types';

export const roleLabels: Record<UserRole, string> = {
  Admin: 'IT-специалист', Teacher: 'Преподаватель', Manager: 'Руководитель',
};
export const staffRoleOptions = (['Teacher', 'Manager'] as const).map(value => ({ value, label: roleLabels[value] }));

export function UserRoles({ roles }: { roles: UserRole[] }) {
  return <Space size={[0, 4]} wrap>{roles.map(role => <Tag key={role}>{roleLabels[role] ?? role}</Tag>)}</Space>;
}

export function UserStatus({ active }: { active: boolean }) {
  return <Tag color={active ? 'green' : 'default'}>{active ? 'Активен' : 'Отключён'}</Tag>;
}

export function localDate(value: string | null) {
  return value ? new Intl.DateTimeFormat('ru-RU', { dateStyle: 'short', timeStyle: 'short' }).format(new Date(value)) : '—';
}
