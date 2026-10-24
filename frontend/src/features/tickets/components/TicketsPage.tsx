import { useState } from 'react';
import { Alert, Button, Card, Descriptions, Space, Typography } from 'antd';
import { useCurrentUser } from '../../auth/hooks/useCurrentUser';
import { ticketCategories, ticketPriorities, ticketStatuses, type TicketCreatedResponse } from '../types';
import { TicketCreateForm } from './TicketCreateForm';

export function TicketsPage() {
  const { data: user } = useCurrentUser();
  return user && <TicketCreation key={`${user.id}:${user.roles.join(',')}`} teacher={user.roles.includes('Teacher')} />;
}
function TicketCreation({ teacher }: { teacher: boolean }) {
  const [created, setCreated] = useState<TicketCreatedResponse | null>(null);
  return <Space orientation="vertical" className="page-stack tickets-page" size={24}>
    <div className="page-heading"><div><Typography.Title level={2}>Заявки</Typography.Title>
      <Typography.Paragraph type="secondary" className="page-description">Сообщите IT-специалисту о технической проблеме.</Typography.Paragraph></div></div>
    {!teacher ? <Alert type="info" showIcon title="Создание заявок доступно преподавателям. Просмотр и обработка обращений появятся в следующей итерации." /> :
      <Card>{created ? <section aria-label="Подтверждение создания заявки">
        <Alert type="success" showIcon title={`Заявка ${created.number} успешно создана. Статус: ${ticketStatuses[created.status]}`} />
        <Descriptions column={1} className="ticket-confirmation" items={[
          { key: 'number', label: 'Номер', children: created.number },
          { key: 'title', label: 'Название', children: created.title },
          { key: 'category', label: 'Категория', children: ticketCategories[created.category] },
          { key: 'description', label: 'Описание', children: created.description },
          { key: 'status', label: 'Статус', children: ticketStatuses[created.status] },
          { key: 'priority', label: 'Приоритет', children: ticketPriorities[created.priority] },
          { key: 'createdAt', label: 'Дата создания', children: new Date(created.createdAt).toLocaleString('ru-RU') },
          ...(created.classroomId ? [{ key: 'room', label: 'Кабинет', children: created.classroomNumber }] : []),
          ...(created.equipmentId ? [{ key: 'device', label: 'Оборудование', children: created.equipmentName }] : []),
        ]} />
        <Button type="primary" onClick={() => setCreated(null)}>Создать ещё заявку</Button>
      </section> : <TicketCreateForm onCreated={setCreated} />}</Card>}
  </Space>;
}
