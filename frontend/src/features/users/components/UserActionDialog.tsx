import { Alert, Button, Checkbox, Form, Input, Modal, Space, Spin, Typography } from 'antd';
import { usersErrorMessage } from '../api/errors';
import { useUser, useUserOperation } from '../hooks/useUsers';
import type { CreateUserRequest, StaffRole, TemporaryPasswordResponse, UserOperation, UserResponse } from '../types';
import { staffRoleOptions } from './UserDisplay';

export type UserAction = { kind: 'create' } | { kind: Exclude<UserOperation['kind'], 'create'>; id: string };

const titles: Record<UserOperation['kind'], string> = {
  create: 'Добавить сотрудника', update: 'Редактировать сотрудника', roles: 'Изменить роли',
  disable: 'Отключить сотрудника', enable: 'Включить сотрудника', 'reset-password': 'Сбросить пароль',
};

interface DialogProps {
  action: UserAction;
  onClose: () => void;
  onPassword: (value: TemporaryPasswordResponse) => void;
  onSuccess: () => void;
}

export function UserActionDialog(props: DialogProps) {
  return props.action.kind === 'create' ? <ActionForm {...props} /> : <ExistingUserAction {...props} id={props.action.id} />;
}

function ExistingUserAction(props: DialogProps & { id: string }) {
  const query = useUser(props.id);
  if (query.isPending || query.isError || query.data.roles.includes('Admin')) return <Modal open title={titles[props.action.kind]}
    onCancel={props.onClose} footer={<Button onClick={props.onClose}>Закрыть</Button>}>
    {query.isPending ? <Spin aria-label="Загрузка сотрудника" /> : query.isError ? <Alert type="error" title={usersErrorMessage(query.error)}
      action={<Button onClick={() => void query.refetch()}>Повторить</Button>} />
      : <Alert type="info" title="Учётная запись Admin защищена от изменений через управление сотрудниками." />}
  </Modal>;
  return <ActionForm key={query.dataUpdatedAt} {...props} user={query.data} refresh={() => void query.refetch()} />;
}

function ActionForm({ action, user, refresh, onClose, onPassword, onSuccess }: DialogProps & { user?: UserResponse; refresh?: () => void }) {
  const mutation = useUserOperation(onPassword, onSuccess);
  const [form] = Form.useForm<CreateUserRequest>();
  const profile = action.kind === 'create' || action.kind === 'update';
  const roles = action.kind === 'create' || action.kind === 'roles';
  const submit = (values: CreateUserRequest) => {
    if (action.kind === 'create') mutation.submit({ kind: 'create', request: values });
    else if (action.kind === 'update') mutation.submit({ kind: 'update', id: action.id, request: { userName: values.userName, displayName: values.displayName } });
    else if (action.kind === 'roles') mutation.submit({ kind: 'roles', id: action.id, request: { roles: values.roles } });
    else mutation.submit({ kind: action.kind, id: action.id });
  };
  const blockedReset = action.kind === 'reset-password' && !user?.isActive;
  return <Modal open title={titles[action.kind]} footer={null} maskClosable={false}
    onCancel={() => { if (!mutation.isPending) onClose(); }} closable={!mutation.isPending} keyboard={!mutation.isPending}>
    <Space orientation="vertical" className="page-stack" size={16}>
      {user && <Typography.Text>{user.displayName} ({user.userName})</Typography.Text>}
      {action.kind === 'disable' && <Alert type="warning" showIcon title="Сотрудник потеряет возможность входа. Сервер отзовёт все существующие сессии." />}
      {action.kind === 'enable' && <Alert type="info" showIcon title="Сотрудник сможет войти заново. Старые сессии не восстановятся; временная блокировка после неверных паролей сохраняется." />}
      {action.kind === 'reset-password' && <Alert type="warning" showIcon title="Прежний пароль и все сессии будут отозваны. Новый временный пароль потребуется передать сотруднику, а при входе — сменить." />}
      {blockedReset && <Alert type="info" title="Сначала включите учётную запись. Сброс пароля отключённого сотрудника недоступен." />}
      {mutation.isError && <Alert type="error" showIcon title={usersErrorMessage(mutation.error, true)}
        action={refresh && <Button onClick={refresh}>Загрузить актуальные данные</Button>} />}
      <Form form={form} layout="vertical" requiredMark={false} disabled={mutation.isPending}
        initialValues={{ userName: user?.userName, displayName: user?.displayName, roles: user?.roles.filter((role): role is StaffRole => role !== 'Admin') ?? [] }}
        onFinish={submit}>
        {profile && <>
          <Form.Item name="userName" label="Логин" rules={[
            { required: true, message: 'Введите логин' },
            { max: 256, message: 'Логин должен содержать не более 256 символов' },
            { pattern: /^[a-zA-Z0-9._@+\-]+$/, message: 'Используйте латинские буквы, цифры и -._@+' },
          ]}><Input autoComplete="off" autoCapitalize="none" spellCheck={false} /></Form.Item>
          <Form.Item name="displayName" label="Имя сотрудника" rules={[
            { required: true, whitespace: true, message: 'Введите имя сотрудника' },
            { max: 200, message: 'Имя должно содержать не более 200 символов' },
            { pattern: /^[^\p{Cc}]*$/u, message: 'Имя не должно содержать управляющие символы' },
          ]}><Input autoComplete="off" /></Form.Item>
        </>}
        {roles && <Form.Item name="roles" label="Роли" rules={[
          { type: 'array', required: true, min: 1, message: 'Выберите хотя бы одну роль' },
          { validator: (_, value: StaffRole[] | undefined) => value?.every(role => role === 'Teacher' || role === 'Manager')
            ? Promise.resolve() : Promise.reject(new Error('Выберите разрешённые роли')) },
        ]}><Checkbox.Group options={staffRoleOptions} /></Form.Item>}
        <Space wrap>
          <Button onClick={onClose} disabled={mutation.isPending}>Отмена</Button>
          <Button type="primary" danger={action.kind === 'disable' || action.kind === 'reset-password'} htmlType="submit"
            loading={mutation.isPending} disabled={blockedReset}>{profile || roles ? 'Сохранить' : 'Подтвердить'}</Button>
        </Space>
      </Form>
    </Space>
  </Modal>;
}
