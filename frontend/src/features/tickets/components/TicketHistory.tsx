import { useState } from 'react';
import { Alert, Button, Card, Pagination, Space, Typography } from 'antd';
import { ticketReadErrorMessage } from '../api/errors';
import { useTicketHistory } from '../hooks/useTicketActivity';
import { ticketPriorities, ticketStatuses, type TicketHistoryEntry } from '../types';

function eventText(event: TicketHistoryEntry) {
  switch (event.eventType) {
    case 'Created': return 'Заявка создана';
    case 'Closed': return `Заявка закрыта: ${event.oldStatus ? ticketStatuses[event.oldStatus] : '—'} → Закрыта`;
    case 'StatusChanged': return `Статус: ${event.oldStatus ? ticketStatuses[event.oldStatus] : '—'} → ${event.newStatus ? ticketStatuses[event.newStatus] : '—'}`;
    case 'PriorityChanged': return `Приоритет: ${event.oldPriority ? ticketPriorities[event.oldPriority] : '—'} → ${event.newPriority ? ticketPriorities[event.newPriority] : '—'}`;
    case 'AssigneeChanged': return `Исполнитель: ${event.oldAssignee?.displayName ?? 'Не назначен'} → ${event.newAssignee?.displayName ?? 'Не назначен'}`;
  }
}
export function TicketHistory({ id }: { id: string }) {
  const [params, setParams] = useState({ page: 1, pageSize: 20 });
  const query = useTicketHistory(id, params);
  return <Card title="История изменений"><Space orientation="vertical" className="page-stack" size={16}>
    <Typography.Paragraph type="secondary">События фиксируются с этапа 4.3. Более ранние изменения могли не сохраняться. Имена участников показаны в текущем виде.</Typography.Paragraph>
    <Button loading={query.isFetching} onClick={() => void query.refetch()}>Обновить историю</Button>
    {query.isError ? <Alert type="error" showIcon title={ticketReadErrorMessage(query.error)} action={<Button onClick={() => void query.refetch()}>Повторить загрузку истории</Button>} />
      : query.isPending ? <Typography.Text>Загружаем историю…</Typography.Text>
      : <>
        {!query.data.items.length && <Typography.Text type="secondary">Записанных событий пока нет.</Typography.Text>}
        {query.data.items.map(event => <article className="ticket-activity-entry" key={event.id}>
          <Typography.Paragraph>{eventText(event)}</Typography.Paragraph>
          <Typography.Text type="secondary">{event.actor.displayName}{' · '}{new Date(event.createdAt).toLocaleString('ru-RU')}</Typography.Text>
        </article>)}
        <Pagination aria-label="Страницы истории" current={params.page} pageSize={params.pageSize} total={query.data.totalCount} showSizeChanger pageSizeOptions={[10,20,50,100]} responsive
          onChange={(page, pageSize) => setParams({ page: pageSize !== params.pageSize ? 1 : page, pageSize })} />
      </>}
  </Space></Card>;
}
