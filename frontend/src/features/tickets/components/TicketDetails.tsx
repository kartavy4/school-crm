import { useState } from 'react';
import { Alert, Button, Card, Descriptions, Select, Space, Tag, Typography } from 'antd';
import { Link } from 'react-router-dom';
import { useTicket, useTicketOperation } from '../hooks/useTickets';
import { ticketReadErrorMessage, ticketUpdateErrorMessage, TicketsApiError } from '../api/errors';
import { ticketCategories, ticketPriorities, ticketStatuses, type TicketDetail, type TicketOperation } from '../types';
import { TicketComments } from './TicketComments';
import { TicketAttachments } from './TicketAttachments';
import { TicketHistory } from './TicketHistory';
import { TicketAssigneePicker } from './TicketAssigneePicker';

const date = (value: string | null) => value ? new Date(value).toLocaleString('ru-RU') : '—';
export function TicketStatusTag({ status }: { status: TicketDetail['status'] }) {
  return <Tag color={{ New: 'blue', InProgress: 'processing', Waiting: 'orange', Resolved: 'green', Closed: 'default' }[status]}>{ticketStatuses[status]}</Tag>;
}
export function TicketPriorityTag({ priority }: { priority: TicketDetail['priority'] }) {
  return <Tag color={{ Low: 'default', Normal: 'blue', High: 'orange', Critical: 'red' }[priority]}>{ticketPriorities[priority]}</Tag>;
}
export function TicketDetails({ id, admin }: { id: string; admin: boolean }) {
  const query = useTicket(id);
  const [saved, setSaved] = useState(false);
  const [refresh, setRefresh] = useState(0);
  const reload = async () => { await query.refetch(); setRefresh(value => value + 1); };
  return <Space orientation="vertical" className="page-stack tickets-page" size={24}>
    <Link to="/tickets">К списку заявок</Link>
    <Typography.Title level={2}>Карточка заявки</Typography.Title>
    <Button loading={query.isFetching} onClick={() => void reload()}>Обновить данные</Button>
    {saved && <Alert type="success" title="Изменение сохранено" showIcon closable onClose={() => setSaved(false)} />}
    {query.isError ? <Alert type="error" showIcon title={ticketReadErrorMessage(query.error)} action={<Button onClick={() => void reload()}>Повторить</Button>} />
      : query.isPending ? <Card loading /> : <>
        <Card title={query.data.number}><Descriptions column={1} items={[
          { key: 'title', label: 'Название', children: query.data.title },
          { key: 'description', label: 'Описание', children: <span className="ticket-description">{query.data.description}</span> },
          { key: 'category', label: 'Категория', children: ticketCategories[query.data.category] },
          { key: 'author', label: 'Автор', children: query.data.author.displayName },
          { key: 'status', label: 'Статус', children: <TicketStatusTag status={query.data.status} /> },
          { key: 'priority', label: 'Приоритет', children: <TicketPriorityTag priority={query.data.priority} /> },
          { key: 'assignee', label: 'Исполнитель', children: query.data.assignee?.displayName ?? 'Не назначен' },
          { key: 'classroom', label: 'Кабинет', children: query.data.classroomNumber ?? 'Не указан' },
          { key: 'equipment', label: 'Оборудование', children: query.data.equipmentName ?? 'Не указано' },
          { key: 'created', label: 'Создана', children: date(query.data.createdAt) },
          { key: 'updated', label: 'Изменена', children: date(query.data.updatedAt) },
          { key: 'resolved', label: 'Выполнена', children: date(query.data.resolvedAt) },
          { key: 'closed', label: 'Закрыта', children: date(query.data.closedAt) },
        ]} /></Card>
        {admin && <TicketProcessing key={`${id}:${query.data.version}:${refresh}`} ticket={query.data} onRefresh={reload} onSaved={() => setSaved(true)} onStart={() => setSaved(false)} />}
        <TicketComments id={id} />
        <TicketAttachments id={id} />
        <TicketHistory id={id} />
      </>}
  </Space>;
}
function TicketProcessing({ ticket, onRefresh, onSaved, onStart }: { ticket: TicketDetail; onRefresh: () => Promise<void>; onSaved: () => void; onStart: () => void }) {
  const [status, setStatus] = useState(ticket.status);
  const [priority, setPriority] = useState(ticket.priority);
  const [assignedToId, setAssignedToId] = useState(ticket.assignee?.id ?? null);
  const operation = useTicketOperation(onSaved);
  const uncertain = operation.error && (!(operation.error instanceof TicketsApiError) || operation.error.status === undefined || operation.error.status >= 500 || operation.error.status === 409);
  const disabled = operation.isPending || !!uncertain;
  const save = (value: Omit<Extract<TicketOperation, {kind:'status'}>, 'id' | 'version'> | Omit<Extract<TicketOperation, {kind:'priority'}>, 'id' | 'version'> | Omit<Extract<TicketOperation, {kind:'assignee'}>, 'id' | 'version'>) => {
    onStart(); operation.submit({ ...value, id: ticket.id, version: ticket.version });
  };
  return <Card title="Обработка заявки"><Space orientation="vertical" className="page-stack" size={16}>
    {operation.isError && <Alert type="error" showIcon title={ticketUpdateErrorMessage(operation.error)}
      action={<Button onClick={() => void onRefresh()}>Обновить данные</Button>} />}
    <fieldset disabled={disabled} className="ticket-processing-fields">
      <label htmlFor="ticket-status">Новый статус</label>
      <Select id="ticket-status" aria-label="Новый статус" value={status} disabled={disabled} options={Object.entries(ticketStatuses).map(([value, label]) => ({ value, label }))} onChange={setStatus} />
      <Button loading={operation.isPending} disabled={disabled} onClick={() => save({ kind: 'status', status })}>Сохранить статус</Button>
      <label htmlFor="ticket-priority">Новый приоритет</label>
      <Select id="ticket-priority" aria-label="Новый приоритет" value={priority} disabled={disabled} options={Object.entries(ticketPriorities).map(([value, label]) => ({ value, label }))} onChange={setPriority} />
      <Button loading={operation.isPending} disabled={disabled} onClick={() => save({ kind: 'priority', priority })}>Сохранить приоритет</Button>
      <span>Новый исполнитель</span>
      <TicketAssigneePicker disabled={disabled} value={assignedToId} onChange={setAssignedToId} initial={ticket.assignee} />
      <Button loading={operation.isPending} disabled={disabled} onClick={() => save({ kind: 'assignee', assignedToId })}>Сохранить исполнителя</Button>
    </fieldset>
  </Space></Card>;
}
