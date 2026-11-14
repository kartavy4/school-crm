import { useState } from 'react';
import { Alert, Button, Card, Pagination, Space, Typography } from 'antd';
import { taskErrorMessage } from '../api/errors';
import { useTaskHistory } from '../hooks/useWorkTasks';
import { calendarDate, taskPriorities, taskStatuses, type TaskHistoryEntry } from '../types';

function eventText(event: TaskHistoryEntry) {
  switch (event.eventType) {
    case 'Created': return 'Поручение создано';
    case 'StatusChanged': return `Статус: ${event.oldStatus ? taskStatuses[event.oldStatus] : '—'} → ${event.newStatus ? taskStatuses[event.newStatus] : '—'}`;
    case 'Completed': return `Поручение выполнено: ${event.oldStatus ? taskStatuses[event.oldStatus] : '—'} → Выполнено`;
    case 'Cancelled': return `Поручение отменено: ${event.oldStatus ? taskStatuses[event.oldStatus] : '—'} → Отменено`;
    case 'PriorityChanged': return `Приоритет: ${event.oldPriority ? taskPriorities[event.oldPriority] : '—'} → ${event.newPriority ? taskPriorities[event.newPriority] : '—'}`;
    case 'DueDateChanged': return `Срок выполнения: ${event.oldDueDate ? calendarDate(event.oldDueDate) : '—'} → ${event.newDueDate ? calendarDate(event.newDueDate) : '—'}`;
    case 'AssigneeChanged': return `Исполнитель: ${event.oldAssignee?.displayName ?? 'Не назначен'} → ${event.newAssignee?.displayName ?? 'Не назначен'}`;
  }
}
export function WorkTaskHistory({ id }: { id: string }) {
  const [params, setParams] = useState({ page: 1, pageSize: 20 });
  const query = useTaskHistory(id, params);
  return <Card title="История изменений"><Space orientation="vertical" className="page-stack" size={16}>
    <Typography.Paragraph type="secondary">События фиксируются с этапа 5.3, более ранние изменения могли не сохраняться. Имена участников показаны в текущем виде.</Typography.Paragraph>
    <Button loading={query.isFetching} onClick={() => void query.refetch()}>Обновить историю</Button>
    {query.isError ? <Alert type="error" showIcon title={taskErrorMessage(query.error)} action={<Button onClick={() => void query.refetch()}>Повторить загрузку истории</Button>} />
      : query.isPending ? <Typography.Text>Загружаем историю…</Typography.Text>
      : <>
        {!query.data.items.length && <Typography.Text type="secondary">Записанных событий пока нет. Ретроспективные события не восстанавливаются.</Typography.Text>}
        {query.data.items.map(event => <article className="ticket-activity-entry" key={event.id}>
          <Typography.Paragraph>{eventText(event)}</Typography.Paragraph>
          <Typography.Text type="secondary">{event.actor.displayName}{' · '}{new Date(event.createdAt).toLocaleString('ru-RU')}</Typography.Text>
        </article>)}
        <Pagination aria-label="Страницы истории" current={params.page} pageSize={params.pageSize} total={query.data.totalCount} responsive
          onChange={(page, pageSize) => setParams({ page: pageSize !== params.pageSize ? 1 : page, pageSize })} />
      </>}
  </Space></Card>;
}
