import { Alert, Button, Card, Form, Input, Typography } from 'antd';
import { authErrorMessage } from '../api/errors';
import { useLogout, useRequiredPasswordChange } from '../hooks/useAuthMutations';
import type { ChangePasswordRequest } from '../types';

export function RequiredPasswordChangePage() {
  const logout = useLogout();
  const [form] = Form.useForm<ChangePasswordRequest & { confirmation: string }>();
  const change = useRequiredPasswordChange();
  return <main className="login-screen">
    <Card className="login-card login-container">
      <Typography.Title level={1}>Смените временный пароль</Typography.Title>
      <Typography.Paragraph>Для доступа к системе задайте свой пароль. После смены войдите заново.</Typography.Paragraph>
      <Typography.Paragraph type="secondary">Не менее 12 символов, 4 разных символа, заглавная и строчная буквы, цифра и спецсимвол.</Typography.Paragraph>
      {change.isError && <Alert type="error" showIcon className="auth-alert" title={authErrorMessage(change.error, 'password-change')} />}
      {logout.isError && <Alert type="error" showIcon className="auth-alert" title={authErrorMessage(logout.error, 'logout')} />}
      <Form form={form} layout="vertical" disabled={change.isPending || logout.isPending}
        onFinish={({ currentPassword, newPassword }) => change.mutate({ currentPassword, newPassword })}>
        <Form.Item name="currentPassword" label="Временный пароль" rules={[
          { required: true, message: 'Введите временный пароль' }, { max: 256, message: 'Не более 256 символов' },
        ]}><Input.Password autoComplete="current-password" autoFocus /></Form.Item>
        <Form.Item name="newPassword" label="Новый пароль" rules={[
          { required: true, message: 'Введите новый пароль' },
          { min: 12, max: 256, message: 'От 12 до 256 символов' },
        ]}><Input.Password autoComplete="new-password" /></Form.Item>
        <Form.Item name="confirmation" label="Повторите новый пароль" dependencies={['newPassword']} rules={[
          { required: true, message: 'Повторите новый пароль' },
          ({ getFieldValue }) => ({ validator: (_, value) => !value || value === getFieldValue('newPassword')
            ? Promise.resolve() : Promise.reject(new Error('Пароли не совпадают')) }),
        ]}><Input.Password autoComplete="new-password" /></Form.Item>
        <Button block type="primary" htmlType="submit" loading={change.isPending}>Сменить пароль</Button>
      </Form>
      <Button block type="link" disabled={change.isPending} loading={logout.isPending} onClick={() => logout.mutate()}>Выйти</Button>
    </Card>
  </main>;
}
