export const ticketCategories = {
  PrintersScanners: 'Принтеры и сканеры', Computers: 'Компьютеры', NetworkInternet: 'Сеть и интернет',
  Software: 'Программное обеспечение', ProjectorsInteractiveBoards: 'Проекторы и интерактивные доски',
  Accounts: 'Учётные записи', Other: 'Прочее',
} as const;
export const ticketStatuses = { New: 'Новая', InProgress: 'В работе', Waiting: 'Ожидание', Resolved: 'Выполнена', Closed: 'Закрыта' } as const;
export const ticketPriorities = { Low: 'Низкий', Normal: 'Обычный', High: 'Высокий', Critical: 'Критический' } as const;
export interface CreateTicketRequest {
  title: string; description: string; category: keyof typeof ticketCategories;
  classroomId: string | null; equipmentId: string | null;
}
export interface TicketCreatedResponse extends CreateTicketRequest {
  id: string; number: string; status: keyof typeof ticketStatuses; priority: keyof typeof ticketPriorities;
  createdAt: string; classroomNumber: string | null; equipmentName: string | null;
}

export interface TicketPerson { id: string; displayName: string }
export interface TicketListItem {
  id: string; number: string; title: string; category: keyof typeof ticketCategories;
  status: keyof typeof ticketStatuses; priority: keyof typeof ticketPriorities; createdAt: string;
  author: TicketPerson; assignee: TicketPerson | null; classroomId: string | null; classroomNumber: string | null;
}
export interface TicketDetail extends TicketListItem {
  description: string; equipmentId: string | null; equipmentName: string | null;
  updatedAt: string | null; resolvedAt: string | null; closedAt: string | null; version: number;
}
export interface TicketListQuery {
  page: number; pageSize: number; search?: string; status?: keyof typeof ticketStatuses;
  category?: keyof typeof ticketCategories; classroomId?: string;
}
export interface TicketPage { items: TicketListItem[]; page: number; pageSize: number; totalCount: number }
export interface TicketAssigneeQuery { page: number; pageSize: number; search?: string }
export interface TicketAssigneePage { items: TicketPerson[]; page: number; pageSize: number; totalCount: number }
export type TicketOperation = { id: string; version: number } & (
  { kind: 'status'; status: keyof typeof ticketStatuses } |
  { kind: 'priority'; priority: keyof typeof ticketPriorities } |
  { kind: 'assignee'; assignedToId: string | null });

export interface TicketActivityQuery { page: number; pageSize: number }
export interface TicketComment { id: string; text: string; author: TicketPerson; createdAt: string }
export interface TicketCommentPage extends TicketActivityQuery { items: TicketComment[]; totalCount: number }
export interface TicketHistoryEntry {
  id: string; eventType: 'Created' | 'StatusChanged' | 'PriorityChanged' | 'AssigneeChanged' | 'Closed';
  actor: TicketPerson; createdAt: string;
  oldStatus: keyof typeof ticketStatuses | null; newStatus: keyof typeof ticketStatuses | null;
  oldPriority: keyof typeof ticketPriorities | null; newPriority: keyof typeof ticketPriorities | null;
  oldAssignee: TicketPerson | null; newAssignee: TicketPerson | null;
}
export interface TicketHistoryPage extends TicketActivityQuery { items: TicketHistoryEntry[]; totalCount: number }
export interface TicketAttachment {
  id: string; originalFileName: string; contentType: string; sizeBytes: number;
  uploadedBy: TicketPerson; createdAt: string;
}
export interface TicketAttachmentUploadResult { name: string; status: 'uploaded' | 'failed' | 'unknown' | 'notSent' }
