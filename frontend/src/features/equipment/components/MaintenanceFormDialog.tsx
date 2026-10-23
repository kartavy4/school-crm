import { useEffect } from 'react';
import { Alert, Button, DatePicker, Form, Input, Modal, Space, type DatePickerProps } from 'antd';
import { EquipmentApiError, maintenanceErrorMessage } from '../api/errors';
import { useCreateMaintenance } from '../hooks/useMaintenance';

interface FormValues { performedOn: Exclude<DatePickerProps['value'], unknown[]>; description: string }
export function MaintenanceFormDialog({ equipmentId, onClose, onSuccess, onRefresh }: {
  equipmentId: string; onClose: () => void; onSuccess: () => void; onRefresh: () => void;
}) {
  const [form] = Form.useForm<FormValues>();
  const mutation = useCreateMaintenance(equipmentId, onSuccess);
  useEffect(() => {
    if (mutation.error instanceof EquipmentApiError) {
      form.setFields((['performedOn', 'description'] as const).map(name => ({ name, errors: mutation.error instanceof EquipmentApiError ? mutation.error.fields[name] ?? [] : [] })));
    }
  }, [mutation.error, form]);
  return <Modal open title="Добавить запись об обслуживании" footer={null} mask={{ closable: false }}
    onCancel={() => { if (!mutation.isPending) onClose(); }} closable={!mutation.isPending} keyboard={!mutation.isPending}>
    {mutation.isError && <Alert className="equipment-form-error" type="error" showIcon title={maintenanceErrorMessage(mutation.error, true)}
      action={<Button onClick={onRefresh}>Обновить историю</Button>} />}
    <Form form={form} layout="vertical" requiredMark={false} disabled={mutation.isPending}
      onFinish={values => mutation.submit({ performedOn: values.performedOn!.format('YYYY-MM-DD'), description: values.description.trim() })}>
      <Form.Item name="performedOn" label="Дата обслуживания" rules={[{ required: true, message: 'Укажите дату обслуживания' }]}>
        <DatePicker format="DD.MM.YYYY" className="maintenance-date" placeholder="ДД.ММ.ГГГГ" />
      </Form.Item>
      <Form.Item name="description" label="Выполненные работы" rules={[
        { required: true, whitespace: true, message: 'Опишите выполненные работы' },
        { transform: value => value?.trim(), max: 2000, message: 'Не более 2000 символов' },
        { pattern: /^[^\x00-\x08\x0B\x0C\x0E-\x1F\x7F-\x9F]*$/u, message: 'Недопустимые управляющие символы' },
      ]}><Input.TextArea rows={5} placeholder="Опишите выполненные работы: замена картриджа, очистка, диагностика, ремонт…" /></Form.Item>
      <Space wrap><Button disabled={mutation.isPending} onClick={onClose}>Отмена</Button>
        <Button type="primary" htmlType="submit" loading={mutation.isPending}>Сохранить</Button></Space>
    </Form>
  </Modal>;
}
