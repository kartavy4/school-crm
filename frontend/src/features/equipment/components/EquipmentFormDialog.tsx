import { useEffect } from 'react';
import { Alert, Button, Col, Divider, Form, Input, Modal, Row, Select, Space, Spin } from 'antd';
import { EquipmentApiError, equipmentErrorMessage } from '../api/errors';
import { useEquipment, useEquipmentOperation } from '../hooks/useEquipment';
import { emptyEquipment, equipmentLimits, equipmentStatuses, equipmentTypes, type EquipmentRequest, type EquipmentResponse } from '../types';
import { validIp } from './validation';
import { ClassroomPicker } from './ClassroomPicker';

interface Props { id?: string; onClose: () => void; onSuccess: () => void }
export function EquipmentFormDialog(props: Props) {
  return props.id ? <ExistingEquipment {...props} id={props.id} /> : <EquipmentForm {...props} />;
}
function ExistingEquipment(props: Props & { id: string }) {
  const query = useEquipment(props.id);
  if (query.isPending || query.isFetching || query.isError) return <Modal open title="Редактировать оборудование" onCancel={props.onClose}
    footer={<Button onClick={props.onClose}>Закрыть</Button>}>
    {query.isPending || query.isFetching ? <Spin aria-label="Загрузка оборудования" /> : <Alert type="error" title={equipmentErrorMessage(query.error)}
      action={<Button onClick={() => void query.refetch()}>Повторить</Button>} />}
  </Modal>;
  return <EquipmentForm {...props} equipment={query.data} />;
}
function EquipmentForm({ id, equipment, onClose, onSuccess }: Props & { equipment?: EquipmentResponse }) {
  const [form] = Form.useForm<EquipmentRequest>();
  const mutation = useEquipmentOperation(onSuccess);
  useEffect(() => {
    if (mutation.error instanceof EquipmentApiError) {
      const fields = mutation.error.fields;
      form.setFields((Object.keys(emptyEquipment) as (keyof EquipmentRequest)[]).map(name => ({ name, errors: fields[name] ?? [] })));
    }
  }, [mutation.error, form]);
  const submit = (values: EquipmentRequest) => {
    // Explicit fields only: never send detail DTO timestamps, IDs or classroom labels back to the API.
    const optional = (value: string | null) => value?.trim() || null;
    const request: EquipmentRequest = { name: values.name.trim(), type: values.type, status: values.status,
      manufacturer: optional(values.manufacturer), model: optional(values.model), serialNumber: optional(values.serialNumber),
      inventoryNumber: optional(values.inventoryNumber), ipAddress: optional(values.ipAddress), macAddress: optional(values.macAddress),
      classroomId: values.classroomId ?? null, locationDescription: optional(values.locationDescription), notes: optional(values.notes) };
    mutation.submit(id ? { kind: 'update', id, request } : { kind: 'create', request });
  };
  const textField = (name: keyof typeof equipmentLimits, label: string, multiline = false) => <Form.Item name={name} label={label} rules={[
    ...(name === 'name' ? [{ required: true, whitespace: true, message: 'Введите название оборудования' }] : []),
    { transform: value => value?.trim(), max: equipmentLimits[name], message: `Не более ${equipmentLimits[name]} символов` },
    { pattern: multiline ? /^[^\x00-\x08\x0B\x0C\x0E-\x1F\x7F-\x9F]*$/u : /^[^\p{Cc}]*$/u, message: 'Недопустимые управляющие символы' },
    ...(name === 'ipAddress' ? [{ validator: (_: unknown, value: string | null) => validIp(value) ? Promise.resolve() : Promise.reject(new Error('Укажите корректный IPv4 или IPv6 без порта и зоны')) }] : []),
    ...(name === 'macAddress' ? [{ pattern: /^(?:[0-9a-f]{2}([:-])(?:[0-9a-f]{2}\1){4}[0-9a-f]{2})?$/i,
      transform: (value: string | null) => value?.trim(), message: 'Формат: 00:11:22:AA:BB:CC или 00-11-22-AA-BB-CC' }] : []),
  ]}>{multiline ? <Input.TextArea rows={3} /> : <Input autoComplete="off" />}</Form.Item>;
  return <Modal open width={760} title={id ? 'Редактировать оборудование' : 'Добавить оборудование'} footer={null}
    mask={{ closable: false }} onCancel={() => { if (!mutation.isPending) onClose(); }} closable={!mutation.isPending} keyboard={!mutation.isPending}>
    {mutation.isError && <Alert className="equipment-form-error" showIcon type="error" title={equipmentErrorMessage(mutation.error, true)} />}
    <Form form={form} layout="vertical" requiredMark={false} disabled={mutation.isPending}
      initialValues={equipment ?? emptyEquipment} onFinish={submit}>
      <Divider titlePlacement="start">Основное</Divider>
      {textField('name', 'Название')}
      <Row gutter={16}><Col xs={24} sm={12}><Form.Item name="type" label="Тип" rules={[{ required: true, message: 'Выберите тип' }]}>
        <Select options={Object.entries(equipmentTypes).map(([value, label]) => ({ value, label }))} /></Form.Item></Col>
        <Col xs={24} sm={12}><Form.Item name="status" label="Статус" rules={[{ required: true, message: 'Выберите статус' }]}>
          <Select options={Object.entries(equipmentStatuses).map(([value, label]) => ({ value, label }))} /></Form.Item></Col></Row>
      <Divider titlePlacement="start">Характеристики</Divider>
      <Row gutter={16}><Col xs={24} sm={12}>{textField('manufacturer', 'Производитель')}</Col><Col xs={24} sm={12}>{textField('model', 'Модель')}</Col></Row>
      <Row gutter={16}><Col xs={24} sm={12}>{textField('serialNumber', 'Серийный номер')}</Col><Col xs={24} sm={12}>{textField('inventoryNumber', 'Инвентарный номер')}</Col></Row>
      <Row gutter={16}><Col xs={24} sm={12}>{textField('ipAddress', 'IP-адрес')}</Col><Col xs={24} sm={12}>{textField('macAddress', 'MAC-адрес')}</Col></Row>
      <Divider titlePlacement="start">Размещение</Divider>
      <Form.Item name="classroomId" label="Кабинет"><ClassroomPicker initialLabel={equipment?.classroomNumber
        ? `${equipment.classroomNumber}${equipment.classroomName ? ' — ' + equipment.classroomName : ''}` : undefined} /></Form.Item>
      {textField('locationDescription', 'Точное местоположение')}
      <Divider titlePlacement="start">Дополнительно</Divider>
      {textField('notes', 'Комментарий', true)}
      <Space wrap><Button disabled={mutation.isPending} onClick={onClose}>Отмена</Button>
        <Button type="primary" htmlType="submit" loading={mutation.isPending}>Сохранить</Button></Space>
    </Form>
  </Modal>;
}
