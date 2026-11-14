export const taskPriorities = { Low: 'Низкий', Normal: 'Обычный', High: 'Высокий', Critical: 'Критический' } as const;
export const taskStatuses = { New: 'Новое', InProgress: 'Выполняется', Blocked: 'Заблокировано', Completed: 'Выполнено', Cancelled: 'Отменено' } as const;
export type TaskScope = 'created' | 'assigned';
export interface TaskPerson { id: string; displayName: string }
export interface TaskEquipment { id: string; name: string; classroomNumber: string | null }
export interface WorkTaskItem {
  id: string; title: string; priority: keyof typeof taskPriorities; status: keyof typeof taskStatuses;
  isOverdue: boolean; version: number; dueDate: string; createdAt: string; createdBy: TaskPerson; assignedTo: TaskPerson; equipment: TaskEquipment | null;
}
export interface WorkTaskDetail extends WorkTaskItem { description: string | null; updatedAt: string | null; completedAt: string | null }
export interface TaskPage<T> { items: T[]; page: number; pageSize: number; totalCount: number }
export interface TaskListQuery {
  scope: TaskScope; page: number; pageSize: number; priority?: keyof typeof taskPriorities;
  dueFrom?: string; dueTo?: string; overdueOnly?: boolean; sort?: 'createdDesc' | 'urgency';
}
export interface ChangeTaskStatus { id: string; status: keyof typeof taskStatuses; version: number }
export interface ManageWorkTask { id: string; priority: keyof typeof taskPriorities; dueDate: string; assignedToId: string; version: number }
export interface CancelWorkTask { id: string; version: number }
export interface TaskLookupQuery { page: number; pageSize: number; search: string }
export interface CreateWorkTask {
  title: string; description: string | null; assignedToId: string; priority: keyof typeof taskPriorities;
  dueDate: string; equipmentId: string | null;
}
export interface TaskActivityQuery { page: number; pageSize: number }
export interface TaskComment { id: string; text: string; author: TaskPerson; createdAt: string }
export interface TaskCommentPage extends TaskActivityQuery { items: TaskComment[]; totalCount: number }
export type TaskHistoryEventType = 'Created' | 'PriorityChanged' | 'DueDateChanged' | 'AssigneeChanged' | 'StatusChanged' | 'Completed' | 'Cancelled';
export interface TaskHistoryEntry {
  id: string; eventType: TaskHistoryEventType; actor: TaskPerson; createdAt: string;
  oldStatus: keyof typeof taskStatuses | null; newStatus: keyof typeof taskStatuses | null;
  oldPriority: keyof typeof taskPriorities | null; newPriority: keyof typeof taskPriorities | null;
  oldDueDate: string | null; newDueDate: string | null;
  oldAssignee: TaskPerson | null; newAssignee: TaskPerson | null;
}
export interface TaskHistoryPage extends TaskActivityQuery { items: TaskHistoryEntry[]; totalCount: number }
// Calendar dates never pass through JS Date or UTC conversion.
export const calendarDate = (value: string) => value.split('-').reverse().join('.');
