import axios from 'axios';

export class EquipmentApiError extends Error {
  constructor(public readonly status: number | undefined, public readonly passwordChangeRequired = false,
    public readonly csrf = false, public readonly fields: Record<string, string[]> = {}) {
    super('Equipment API request failed');
  }
}

export function safeEquipmentError(error: unknown): EquipmentApiError {
  if (!axios.isAxiosError(error)) return new EquipmentApiError(undefined);
  const problem = error.response?.data;
  // Only known validation fields and string messages are accepted; never retain Axios configuration.
  const fields: Record<string, string[]> = {};
  for (const field of ['Name', 'Manufacturer', 'Model', 'Type', 'SerialNumber', 'InventoryNumber', 'IpAddress', 'MacAddress', 'ClassroomId', 'LocationDescription', 'Status', 'Notes', 'Page', 'PageSize', 'Search', 'WithoutClassroom', 'SortBy', 'SortDirection']) {
    const messages: unknown = problem?.errors?.[field];
    if (Array.isArray(messages) && messages.every(message => typeof message === 'string')) fields[field[0].toLowerCase() + field.slice(1)] = messages;
  }
  return new EquipmentApiError(error.response?.status, problem?.code === 'password_change_required',
    problem?.title === 'Недействительный CSRF-токен. Обновите токен и повторите запрос.', fields);
}

export function equipmentErrorMessage(error: unknown, changing = false): string {
  if (!(error instanceof EquipmentApiError)) return 'Не удалось выполнить операцию. Обновите данные.';
  if (error.passwordChangeRequired) return 'Необходимо сменить временный пароль. Проверяем сессию…';
  if (error.status === undefined || error.status >= 500) return changing
    ? 'Ответ сервера не получен. Результат операции неизвестен: обновите список и проверьте оборудование перед повторной операцией.'
    : 'Не удалось загрузить оборудование. Проверьте соединение и повторите попытку.';
  if (error.status === 400 && error.csrf) return 'Не удалось проверить защитный токен. При следующей операции будет получен новый токен.';
  if (error.status === 400) return changing ? 'Проверьте поля формы. Сервер отклонил данные.' : 'Проверьте условия поиска и фильтры. Сервер отклонил параметры.';
  if (error.status === 401) return 'Сессия завершена. Войдите снова.';
  if (error.status === 403) return 'Доступ запрещён. Недостаточно прав.';
  if (error.status === 404) return 'Оборудование не найдено. Обновите список.';
  if (error.status === 409) return 'Операция конфликтует с текущим состоянием или связанными данными. Обновите сведения.';
  return 'Не удалось выполнить операцию. Обновите данные.';
}
