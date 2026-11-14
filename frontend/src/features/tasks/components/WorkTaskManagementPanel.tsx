import { useEffect, useState } from 'react';
import { Button, Card, DatePicker, Modal, Select, Space } from 'antd';
import dayjs from 'dayjs';
import { taskPriorities, type WorkTaskDetail } from '../types';
import { TaskLookupPicker } from './TaskLookupPicker';

export interface TaskManagementValues { priority: keyof typeof taskPriorities; dueDate: string; assignedToId: string; version: number }

// Manager control of an own assignment: priority, calendar deadline and the active Admin assignee.
export function WorkTaskManagementPanel({ task, disabled, pending, savedCount, onSave, onCancel }: {
  task: WorkTaskDetail; disabled: boolean; pending: boolean; savedCount: number;
  onSave: (values: TaskManagementValues) => void; onCancel: () => void;
}) {
  const [priority, setPriority] = useState<keyof typeof taskPriorities>(task.priority);
  const [dueDate, setDueDate] = useState(task.dueDate);
  const [assignedToId, setAssignedToId] = useState(task.assignedTo.id);
  // The draft keeps the version it was started with: a background read of somebody else's change
  // must never be applied over the unsent input of the manager.
  const [version, setVersion] = useState(task.version);
  const [dirty, setDirty] = useState(false);
  const [confirming, setConfirming] = useState(false);
  // A background read must never overwrite an unsent input of the manager form.
  useEffect(() => {
    if (dirty) return;
    setPriority(task.priority); setDueDate(task.dueDate); setAssignedToId(task.assignedTo.id); setVersion(task.version);
  }, [task.priority, task.dueDate, task.assignedTo.id, task.version, dirty]);
  // A confirmed server change releases the form for the next edit.
  useEffect(() => { setDirty(false); }, [savedCount]);
  const cancellable = task.status === 'New' || task.status === 'InProgress' || task.status === 'Blocked';
  return <Card title="Контроль руководителя">
    <Space orientation="vertical" className="page-stack" size={16}>
      <Space wrap>
        <label>Приоритет<Select aria-label="Приоритет поручения" value={priority} disabled={disabled} style={{ minWidth: 160 }}
          options={Object.entries(taskPriorities).map(([value, label]) => ({ value, label }))}
          onChange={value => { setPriority(value as keyof typeof taskPriorities); setDirty(true); }} /></label>
        <label>Срок выполнения<DatePicker aria-label="Срок выполнения" format="DD.MM.YYYY" value={dueDate ? dayjs(dueDate) : null}
          disabled={disabled} onChange={value => { setDueDate(value ? value.format('YYYY-MM-DD') : ''); setDirty(true); }} /></label>
        <label>Исполнитель<TaskLookupPicker kind="assignees" value={assignedToId} disabled={disabled}
          currentLabel={`Текущий исполнитель: ${task.assignedTo.displayName}`}
          onChange={value => { setAssignedToId(value ?? ''); setDirty(true); }} /></label>
      </Space>
      <Space wrap>
        <Button type="primary" loading={pending} disabled={disabled || pending || !dueDate || !assignedToId}
          onClick={() => onSave({ priority, dueDate, assignedToId, version })}>Сохранить параметры</Button>
        {cancellable && <Button danger disabled={disabled || pending} onClick={() => setConfirming(true)}>Отменить поручение</Button>}
      </Space>
    </Space>
    <Modal open={confirming} title="Отменить поручение?" okText="Подтвердить отмену" cancelText="Вернуться"
      okButtonProps={{ disabled: disabled || pending }}
      onCancel={() => setConfirming(false)}
      onOk={() => { if (disabled || pending) return; setConfirming(false); onCancel(); }}>
      Поручение перестанет быть активным, исполнитель не сможет продолжить работу по нему.
    </Modal>
  </Card>;
}
