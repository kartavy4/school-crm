export const dashboardPriorities = { Low: 'Низкий', Normal: 'Обычный', High: 'Высокий', Critical: 'Критический' } as const;
export const dashboardTicketStatuses = { New: 'Новая', InProgress: 'В работе', Waiting: 'Ожидание', Resolved: 'Выполнена', Closed: 'Закрыта' } as const;
export const dashboardTaskStatuses = { New: 'Новое', InProgress: 'Выполняется', Blocked: 'Заблокировано', Completed: 'Выполнено', Cancelled: 'Отменено' } as const;

export type DashboardPriority = keyof typeof dashboardPriorities;
export type DashboardTicketStatus = keyof typeof dashboardTicketStatuses;
export type DashboardTaskStatus = keyof typeof dashboardTaskStatuses;
export type DashboardKind = 'Ticket' | 'WorkTask';
export type DashboardEventType = 'Created' | 'StatusChanged' | 'PriorityChanged' | 'AssigneeChanged' | 'Closed'
  | 'DueDateChanged' | 'Completed' | 'Cancelled';

export const dashboardEventTypes: Record<DashboardEventType, string> = {
  Created: 'Создание',
  StatusChanged: 'Изменение статуса',
  PriorityChanged: 'Изменение приоритета',
  AssigneeChanged: 'Изменение исполнителя',
  Closed: 'Закрытие заявки',
  DueDateChanged: 'Изменение срока',
  Completed: 'Завершение поручения',
  Cancelled: 'Отмена поручения',
};

export interface DashboardTicketItem {
  id: string; number: string; title: string; status: string; priority: string; createdAt: string; authorName: string;
}
export interface DashboardWorkItem {
  kind: DashboardKind; id: string; title: string; reference: string | null; priority: string; status: string;
  dueDate: string | null; isOverdue: boolean; createdAt: string;
}
export interface DashboardAuditItem {
  kind: DashboardKind; eventId: string; entityId: string; reference: string | null; title: string; eventType: string; createdAt: string;
  actorName: string; oldStatus: string | null; newStatus: string | null; oldPriority: string | null;
  newPriority: string | null; oldDueDate: string | null; newDueDate: string | null;
}
export interface DashboardTicketStatusChange {
  eventId: string; ticketId: string; ticketNumber: string; ticketTitle: string; eventType: string; oldStatus: string | null;
  newStatus: string | null; createdAt: string; actorName: string;
}
export interface DashboardPriorityCount { priority: string; count: number }

export interface AdminDashboard {
  newTickets: number; inProgressTickets: number; activeTickets: number; activeTasks: number; overdueTasks: number;
  criticalTickets: number; criticalTasks: number; recentTickets: DashboardTicketItem[]; urgentItems: DashboardWorkItem[];
}
export interface ManagerDashboard {
  activeTasks: number; overdueTasks: number; completedTasks: number; totalTasks: number;
  priorityDistribution: DashboardPriorityCount[]; urgentTasks: DashboardWorkItem[];
}
export interface TeacherDashboard {
  openTickets: number; totalTickets: number; openTicketsList: DashboardTicketItem[];
  recentStatusChanges: DashboardTicketStatusChange[];
}
export interface UnifiedWorkPage { items: DashboardWorkItem[]; page: number; pageSize: number; totalCount: number }
export interface AuditHistoryPage { items: DashboardAuditItem[]; page: number; pageSize: number; totalCount: number }

export interface DashboardWorkQuery { page: number; pageSize: number; kind?: 'all' | 'ticket' | 'task' }
export interface DashboardHistoryQuery { page: number; pageSize: number }

export const dashboardCalendarDate = (value: string) => value.split('-').reverse().join('.');
export const dashboardDateTime = (value: string) => new Date(value).toLocaleString('ru-RU');

export function dashboardStatusLabel(kind: DashboardKind, status: string): string {
  return kind === 'Ticket'
    ? dashboardTicketStatuses[status as DashboardTicketStatus] ?? status
    : dashboardTaskStatuses[status as DashboardTaskStatus] ?? status;
}

export function dashboardPriorityLabel(priority: string): string {
  return dashboardPriorities[priority as DashboardPriority] ?? priority;
}

export function dashboardEventLabel(eventType: string): string {
  return dashboardEventTypes[eventType as DashboardEventType] ?? eventType;
}
