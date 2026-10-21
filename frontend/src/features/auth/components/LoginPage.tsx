import { Alert, Button, Card, Form, Input, Typography } from 'antd';
import { authErrorMessage } from '../api/errors';
import { useLogin } from '../hooks/useAuthMutations';
import type { LoginRequest } from '../types';

export function LoginPage() {
  const login = useLogin();
  const [form] = Form.useForm<LoginRequest>();

  return (
    <main className="login-screen">
      <div className="login-container">
        <div className="login-brand">
          <span className="brand-mark" aria-hidden="true">S</span>
          <span>SchoolCRM</span>
        </div>
        <Typography.Paragraph className="login-subtitle">Система IT-заявок и управления оборудованием</Typography.Paragraph>
        <Card className="login-card">
          <Typography.Title level={1}>Вход в систему</Typography.Title>
          <Typography.Paragraph type="secondary">Используйте учётную запись сотрудника</Typography.Paragraph>
          {login.isError && <Alert className="auth-alert" type="error" showIcon
            title={authErrorMessage(login.error, 'login')} />}
          <Form form={form} layout="vertical" requiredMark={false} disabled={login.isPending}
            onFinish={values => login.mutate(values, { onSuccess: () => form.resetFields(['password']) })}>
            <Form.Item<LoginRequest> name="userName" label="Логин" rules={[
              { required: true, whitespace: true, message: 'Введите логин' },
              { max: 256, message: 'Логин должен содержать не более 256 символов' },
            ]}>
              <Input autoComplete="username" autoCapitalize="none" spellCheck={false} size="large" autoFocus />
            </Form.Item>
            <Form.Item<LoginRequest> name="password" label="Пароль" rules={[
              { required: true, message: 'Введите пароль' },
              { max: 256, message: 'Пароль должен содержать не более 256 символов' },
            ]}>
              <Input.Password autoComplete="current-password" size="large" />
            </Form.Item>
            <Button type="primary" htmlType="submit" size="large" block loading={login.isPending}>Войти</Button>
          </Form>
        </Card>
        <Typography.Paragraph className="login-help" type="secondary">Для получения доступа обратитесь к IT-специалисту школы.</Typography.Paragraph>
      </div>
    </main>
  );
}
