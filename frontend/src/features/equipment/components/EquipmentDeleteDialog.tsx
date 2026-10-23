import { Alert, Modal, Typography } from 'antd';
import { equipmentDeleteWarning } from '../types';
import { useEquipmentOperation } from '../hooks/useEquipment';
import { equipmentErrorMessage } from '../api/errors';
export function EquipmentDeleteDialog({ id, name, onClose, onSuccess }: {
  id: string; name: string; onClose: () => void; onSuccess: () => void;
}) {
  const mutation = useEquipmentOperation(onSuccess);
  return <Modal open title="Удалить оборудование?" okText="Удалить" cancelText="Отмена" okButtonProps={{ danger: true }}
    confirmLoading={mutation.isPending} cancelButtonProps={{ disabled: mutation.isPending }}
    closable={!mutation.isPending} keyboard={!mutation.isPending} mask={{ closable: false }}
    onCancel={() => { if (!mutation.isPending) onClose(); }} onOk={() => mutation.submit({ kind: 'delete', id })}>
    <Typography.Paragraph strong>{name}</Typography.Paragraph>
    <Typography.Paragraph>{equipmentDeleteWarning}</Typography.Paragraph>
    {mutation.isError && <Alert type="error" showIcon title={equipmentErrorMessage(mutation.error, true)} />}
  </Modal>;
}
