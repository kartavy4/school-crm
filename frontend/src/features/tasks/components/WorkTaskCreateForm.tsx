import { useEffect } from 'react';
import { Alert, Button, DatePicker, Form, Input, Modal, Select, Space, type DatePickerProps } from 'antd';
import { taskErrorMessage, unknownTaskOutcome, WorkTasksApiError } from '../api/errors';
import { useCreateWorkTask } from '../hooks/useWorkTasks';
import { taskPriorities, type WorkTaskDetail } from '../types';
import { TaskLookupPicker } from './TaskLookupPicker';

interface FormValues { title: string; description?: string; assignedToId: string; priority: keyof typeof taskPriorities;
  dueDate: Exclude<DatePickerProps['value'], unknown[]>; equipmentId?: string | null }
export function WorkTaskCreateForm({ onClose, onCreated }: { onClose: () => void; onCreated: (value: WorkTaskDetail) => void }) {
  const [form] = Form.useForm<FormValues>();
  const mutation = useCreateWorkTask(onCreated);
  const uncertain = mutation.isError && unknownTaskOutcome(mutation.error);
  useEffect(() => {
    if (mutation.error instanceof WorkTasksApiError) {
      const fields = mutation.error.fields;
      form.setFields((['title', 'description', 'assignedToId', 'priority', 'dueDate', 'equipmentId'] as const).map(name => ({ name, errors: fields[name] ?? [] })));
    }
  }, [mutation.error, form]);
  return <Modal open title="Создать поручение" footer={null} mask={{ closable: false }}
    onCancel={() => { if (!mutation.isPending) onClose(); }} closable={!mutation.isPending} keyboard={!mutation.isPending}>
    {mutation.isError && <Alert className="equipment-form-error" showIcon type={uncertain ? 'warning' : 'error'} title={taskErrorMessage(mutation.error, true)} />}
    <Form form={form} onKeyDown={event => {
      // DatePicker Enter confirms a calendar day; don't implicitly submit the containing form.
      if (event.key === 'Enter' && event.target instanceof HTMLElement && event.target.closest('.ant-picker')) event.preventDefault();
    }} layout="vertical" requiredMark={false} initialValues={{ priority: 'Normal' }} disabled={mutation.isPending || uncertain}
      onFinish={values => mutation.submit({ title: values.title.trim(), description: values.description?.trim() || null,
        assignedToId: values.assignedToId, priority: values.priority, dueDate: values.dueDate!.format('YYYY-MM-DD'), equipmentId: values.equipmentId || null })}>
      <Form.Item label="Название" name="title" rules={[
        { required: true, whitespace: true, message: 'Укажите название' },
        { transform: value => value?.trim(), max: 200, message: 'Не более 200 символов' },
        { pattern: /^[^\x00-\x1F\x7F-\x9F]*$/u, message: 'Недопустимые управляющие символы' },
      ]}><Input /></Form.Item>
      <Form.Item label="Описание" name="description" rules={[
        { transform: value => value?.trim(), max: 4000, message: 'Не более 4000 символов' },
        { pattern: /^[^\x00-\x08\x0B\x0C\x0E-\x1F\x7F-\x9F]*$/u, message: 'Недопустимые управляющие символы' },
      ]}><Input.TextArea rows={4} /></Form.Item>
      <Form.Item label="Исполнитель" name="assignedToId" rules={[{ required: true, message: 'Выберите исполнителя' }]}>
        <TaskLookupPicker kind="assignees" disabled={mutation.isPending || uncertain} /></Form.Item>
      <Form.Item label="Приоритет" name="priority" rules={[{ required: true, message: 'Выберите приоритет' }]}>
        <Select options={Object.entries(taskPriorities).map(([value, label]) => ({ value, label }))} /></Form.Item>
      <Form.Item label="Срок выполнения" name="dueDate" rules={[{ required: true, message: 'Укажите срок выполнения' }]}>
        <DatePicker format="DD.MM.YYYY" placeholder="ДД.ММ.ГГГГ" className="maintenance-date" /></Form.Item>
      <Form.Item label="Связанное оборудование (необязательно)" name="equipmentId"><TaskLookupPicker kind="equipment" disabled={mutation.isPending || uncertain} /></Form.Item>
      <Space wrap><Button disabled={mutation.isPending} onClick={onClose}>{uncertain ? 'Закрыть и проверить список' : 'Отмена'}</Button>
        <Button aria-label="Создать поручение" type="primary" htmlType="submit" loading={mutation.isPending} disabled={uncertain}>Создать поручение</Button></Space>
    </Form>
  </Modal>;
}
