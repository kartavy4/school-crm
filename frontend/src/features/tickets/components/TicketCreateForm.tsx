import { useEffect, useState } from 'react';
import { Alert, Button, Form, Input, Select, Typography } from 'antd';
import { ClassroomPicker } from '../../equipment/components/ClassroomPicker';
import { ticketCategories, type CreateTicketRequest, type TicketCreatedResponse, type TicketAttachmentUploadResult } from '../types';
import { attachmentValidation } from '../api/attachments';
import { attachmentLimits } from './TicketAttachments';
import { TicketsApiError, ticketsErrorMessage } from '../api/errors';
import { useCreateTicket } from '../hooks/useCreateTicket';
import { EquipmentPicker } from './EquipmentPicker';

export function TicketCreateForm({ onCreated }: { onCreated: (ticket: TicketCreatedResponse, attachments: TicketAttachmentUploadResult[]) => void }) {
  const [form] = Form.useForm<CreateTicketRequest>();
  const mutation = useCreateTicket(onCreated);
  const [files, setFiles] = useState<File[]>([]);
  const [fileError, setFileError] = useState<string | null>(null);
  useEffect(() => {
    if (mutation.error instanceof TicketsApiError) {
      const fields = mutation.error.fields;
      form.setFields((['title', 'description', 'category', 'classroomId', 'equipmentId'] as const)
        .map(name => ({ name, errors: fields[name] ?? [] })));
    }
  }, [mutation.error, form]);
  return <>
    <Typography.Title level={3}>Создать заявку</Typography.Title>
    {mutation.createdNumber && mutation.isPending && <Alert type="info" showIcon title={`Заявка ${mutation.createdNumber} создана. Загружаем выбранные фотографии…`} />}
    {mutation.isError && <Alert className="ticket-form-error" type="error" showIcon title={ticketsErrorMessage(mutation.error)} />}
    <Form form={form} layout="vertical" requiredMark={false} disabled={mutation.isPending}
      onFinish={values => mutation.submit({ title: values.title.trim(), description: values.description.trim(),
        category: values.category, classroomId: values.classroomId ?? null, equipmentId: values.equipmentId ?? null }, files)}>
      <Form.Item name="title" label="Название" rules={[
        { required: true, whitespace: true, message: 'Укажите название проблемы' },
        { transform: value => value?.trim(), max: 200, message: 'Не более 200 символов' },
        { pattern: /^[^\x00-\x1F\x7F-\x9F]*$/u, message: 'Недопустимые управляющие символы' },
      ]}><Input maxLength={200} placeholder="Например: Не работает принтер в кабинете 207" /></Form.Item>
      <Form.Item name="category" label="Категория" rules={[{ required: true, message: 'Выберите категорию' }]}>
        <Select placeholder="Выберите категорию" options={Object.entries(ticketCategories).map(([value, label]) => ({ value, label }))} />
      </Form.Item>
      <Form.Item name="description" label="Описание проблемы" rules={[
        { required: true, whitespace: true, message: 'Опишите проблему' },
        { transform: value => value?.trim(), max: 4000, message: 'Не более 4000 символов' },
        { pattern: /^[^\x00-\x08\x0B\x0C\x0E-\x1F\x7F-\x9F]*$/u, message: 'Недопустимые управляющие символы' },
      ]}><Input.TextArea rows={5} maxLength={4000} showCount placeholder="Опишите, что произошло, когда возникла проблема и что отображается на экране или устройстве" /></Form.Item>
      <Form.Item name="classroomId" label="Кабинет" extra="Необязательно. Найдите кабинет по номеру или названию."><ClassroomPicker /></Form.Item>
      <Form.Item name="equipmentId" label="Оборудование" extra="Необязательно. Поиск по названию, модели, IP или инвентарному номеру."><EquipmentPicker /></Form.Item>
      <Form.Item label="Фотографии при создании" extra={attachmentLimits}>
        <input aria-label="Фотографии при создании" className="ticket-file-input" type="file" multiple accept=".jpg,.jpeg,.png,image/jpeg,image/png" disabled={mutation.isPending}
          onChange={event => { const selected = Array.from(event.target.files ?? []); const error = selected.length > 5 ? 'Выберите не более пяти файлов.' : selected.map(attachmentValidation).find(Boolean) ?? null;
            setFileError(error); setFiles(error ? [] : selected); }} />
        {files.length > 0 && <Typography.Text>Выбрано файлов: {files.length}</Typography.Text>}
        {fileError && <Alert type="error" title={fileError} />}
      </Form.Item>
      <Button type="primary" htmlType="submit" loading={mutation.isPending} disabled={!!fileError}>Отправить заявку</Button>
    </Form>
  </>;
}
