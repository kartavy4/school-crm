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
