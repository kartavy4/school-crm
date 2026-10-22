import { useEffect } from 'react';
import { Alert, Button, Form, Input, InputNumber, Modal, Space, Spin } from 'antd';
import { ClassroomsApiError, classroomsErrorMessage } from '../api/errors';
import { useClassroom, useSaveClassroom } from '../hooks/useClassrooms';
import { classroomLimits, type ClassroomRequest, type ClassroomResponse } from '../types';

interface Props { id?: string; onClose: () => void; onSuccess: () => void }

export function ClassroomFormDialog(props: Props) {
  return props.id ? <ExistingClassroom {...props} id={props.id} /> : <ClassroomForm {...props} />;
}

function ExistingClassroom(props: Props & { id: string }) {
  const query = useClassroom(props.id);
  if (query.isPending || query.isError) return <Modal open title="Редактировать кабинет" onCancel={props.onClose}
    footer={<Button onClick={props.onClose}>Закрыть</Button>}>
    {query.isPending ? <Spin aria-label="Загрузка кабинета" /> : <Alert type="error" title={classroomsErrorMessage(query.error)}
      action={<Button onClick={() => void query.refetch()}>Повторить</Button>} />}
  </Modal>;
  return <ClassroomForm {...props} classroom={query.data} />;
}

function ClassroomForm({ id, classroom, onClose, onSuccess }: Props & { classroom?: ClassroomResponse }) {
  const [form] = Form.useForm<ClassroomRequest>();
  const mutation = useSaveClassroom(onSuccess);
  useEffect(() => {
    if (mutation.error instanceof ClassroomsApiError) {
      const fields = mutation.error.fields;
      form.setFields((['number', 'name', 'floor', 'description'] as const).map(name => ({ name, errors: fields[name] ?? [] })));
    }
  }, [mutation.error, form]);
  const submit = (values: ClassroomRequest) => {
    const request: ClassroomRequest = { number: values.number.trim(), name: values.name?.trim() || null,
      floor: values.floor ?? null, description: values.description?.trim() || null };
    mutation.submit(id ? { kind: 'update', id, request } : { kind: 'create', request });
  };
  return <Modal open title={id ? 'Редактировать кабинет' : 'Добавить кабинет'} footer={null} mask={{ closable: false }}
    onCancel={() => { if (!mutation.isPending) onClose(); }} closable={!mutation.isPending} keyboard={!mutation.isPending}>
    {mutation.isError && <Alert className="classroom-form-error" showIcon type="error" title={classroomsErrorMessage(mutation.error, true)} />}
    <Form form={form} layout="vertical" requiredMark={false} disabled={mutation.isPending}
      initialValues={classroom ?? { number: '', name: null, floor: null, description: null }} onFinish={submit}>
      <Form.Item name="number" label="Номер кабинета" rules={[
        { required: true, whitespace: true, message: 'Введите номер кабинета' },
        { transform: value => value?.trim(), max: classroomLimits.number, message: 'Номер должен содержать не более 32 символов' },
        { pattern: /^[^\p{Cc}]*$/u, message: 'Номер не должен содержать управляющие символы' },
      ]}><Input autoComplete="off" /></Form.Item>
      <Form.Item name="name" label="Название" rules={[
        { transform: value => value?.trim(), max: classroomLimits.name, message: 'Название должно содержать не более 200 символов' },
        { pattern: /^[^\p{Cc}]*$/u, message: 'Название не должно содержать управляющие символы' },
      ]}><Input autoComplete="off" /></Form.Item>
      <Form.Item name="floor" label="Этаж" rules={[{ validator: (_, value: number | null) => value == null ||
        (Number.isInteger(value) && value >= -2147483648 && value <= 2147483647)
        ? Promise.resolve() : Promise.reject(new Error('Укажите целый этаж от -2147483648 до 2147483647')) }]}>
        <InputNumber className="classroom-floor" /></Form.Item>
      <Form.Item name="description" label="Описание" rules={[
        { transform: value => value?.trim(), max: classroomLimits.description, message: 'Описание должно содержать не более 2000 символов' },
      ]}><Input.TextArea rows={4} /></Form.Item>
      <Space wrap>
        <Button disabled={mutation.isPending} onClick={onClose}>Отмена</Button>
        <Button type="primary" htmlType="submit" loading={mutation.isPending}>Сохранить</Button>
      </Space>
    </Form>
  </Modal>;
}
