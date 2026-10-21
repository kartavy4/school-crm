import { useState } from 'react';
import { Alert, Button, Input, Modal, Space, Typography } from 'antd';
import type { TemporaryPasswordResponse } from '../types';

export function TemporaryPasswordDialog({ value, onClose }: { value: TemporaryPasswordResponse; onClose: () => void }) {
  const [visible, setVisible] = useState(false);
  const [copyStatus, setCopyStatus] = useState('');
  const [copying, setCopying] = useState(false);
  const copy = async () => {
    setCopying(true);
    try {
      await navigator.clipboard.writeText(value.temporaryPassword);
      setCopyStatus('Пароль скопирован. Передайте его сотруднику лично безопасным способом.');
    } catch {
      setCopyStatus('Не удалось скопировать пароль. Покажите его и скопируйте вручную.');
    } finally { setCopying(false); }
  };
  return <Modal open title="Временный пароль" onCancel={onClose} maskClosable={false}
    footer={<Button type="primary" onClick={onClose}>Закрыть и удалить пароль</Button>}>
    <Space orientation="vertical" className="page-stack" size={16}>
      <Typography.Text>Сотрудник: {value.user.displayName} ({value.user.userName})</Typography.Text>
      <Alert type="warning" showIcon title="Сохраните временный пароль сейчас. После закрытия окна повторно посмотреть его нельзя. При потере потребуется новый сброс пароля" />
      <Input aria-label="Временный пароль сотрудника" readOnly type={visible ? 'text' : 'password'}
        value={value.temporaryPassword} autoComplete="off" spellCheck={false} />
      <Space wrap>
        <Button onClick={() => setVisible(show => !show)}>{visible ? 'Скрыть пароль' : 'Показать пароль'}</Button>
        <Button onClick={() => void copy()} loading={copying}>Скопировать</Button>
      </Space>
      <Typography.Text role="status">{copyStatus}</Typography.Text>
      <Typography.Text type="secondary">При следующем входе сотрудник должен сменить временный пароль.</Typography.Text>
    </Space>
  </Modal>;
}
