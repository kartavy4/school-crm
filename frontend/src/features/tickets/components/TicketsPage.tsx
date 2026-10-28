import { useState } from 'react';
import { Link, useParams } from 'react-router-dom';
import { TicketList } from './TicketList';
import { TicketDetails } from './TicketDetails';
import { Alert, Button, Card, Descriptions, Space, Typography } from 'antd';
import { useCurrentUser } from '../../auth/hooks/useCurrentUser';
import { ticketCategories, ticketPriorities, ticketStatuses, type TicketCreatedResponse, type TicketAttachmentUploadResult } from '../types';
import { TicketCreateForm } from './TicketCreateForm';

export function TicketsPage() {
  const { data: user } = useCurrentUser();
  const { id } = useParams();
  return user && <TicketsContent key={`${user.id}:${user.roles.join(',')}`} teacher={user.roles.includes('Teacher')} admin={user.roles.includes('Admin')} id={id} />;
}
function TicketsContent({ teacher, admin, id }: { teacher: boolean; admin: boolean; id?: string }) {
  if (!teacher && !admin) return <Alert type="info" showIcon title="Доступ к заявкам не предоставлен. Раздел доступен преподавателям и IT-администраторам." />;
  if (id) return <TicketDetails key={id} id={id} admin={admin} />;
  return <Space orientation="vertical" className="page-stack tickets-page" size={24}>
    <TicketList admin={admin} teacher={teacher} />
    {teacher && <TicketCreation />}
  </Space>;
}
function TicketCreation() {
  const [created, setCreated] = useState<TicketCreatedResponse | null>(null);
  const [attachments, setAttachments] = useState<TicketAttachmentUploadResult[]>([]);
  return <Space orientation="vertical" className="page-stack tickets-page" size={24}>
    <div id="ticket-create" className="page-heading"><div><Typography.Title level={2}>Новое обращение</Typography.Title>
      <Typography.Paragraph type="secondary" className="page-description">Сообщите IT-специалисту о технической проблеме.</Typography.Paragraph></div></div>
    <Card>{created ? <section aria-label="Подтверждение создания заявки">
        <Alert type="success" showIcon title={`Заявка ${created.number} успешно создана. Статус: ${ticketStatuses[created.status]}`} />
        {!!attachments.length && <div className="ticket-activity-entry">
          {attachments.map((file, index) => <p key={index}>{file.name}: {({ uploaded: 'загрузка подтверждена', failed: 'загрузка отклонена', unknown: 'результат загрузки неизвестен, сначала проверьте список в карточке', notSent: 'не отправлен' })[file.status]}</p>)}
          {attachments.some(file => file.status !== 'uploaded') && <Alert type="warning" showIcon title="Заявка сохранена. Откройте её карточку, проверьте вложения и при необходимости загрузите оставшиеся вручную." />}
        </div>}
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
        <Space wrap><Button type="primary" onClick={() => setCreated(null)}>Создать ещё заявку</Button><Link to={`/tickets/${created.id}`}>Открыть заявку</Link><a href="#ticket-list">К списку заявок</a></Space>
      </section> : <TicketCreateForm onCreated={(ticket, files) => { setAttachments(files); setCreated(ticket); }} />}</Card>
  </Space>;
}
