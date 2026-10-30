import axios from 'axios';

export class WorkTasksApiError extends Error {
  constructor(public readonly status?: number, public readonly passwordChangeRequired = false,
    public readonly csrf = false, public readonly fields: Record<string, string[]> = {}) { super('WorkTasks API request failed'); }
}
export function safeTaskError(error: unknown) {
  if (!axios.isAxiosError(error)) return new WorkTasksApiError();
  const problem = error.response?.data;
  const fields: Record<string, string[]> = {};
  for (const field of ['Title', 'Description', 'AssignedToId', 'Priority', 'DueDate', 'EquipmentId']) {
    const messages: unknown = problem?.errors?.[field];
    if (Array.isArray(messages) && messages.every(message => typeof message === 'string')) fields[field[0].toLowerCase() + field.slice(1)] = messages;
  }
  return new WorkTasksApiError(error.response?.status, problem?.code === 'password_change_required',
    problem?.title === 'Недействительный CSRF-токен. Обновите токен и повторите запрос.', fields);
}
export const unknownTaskOutcome = (error: unknown) => !(error instanceof WorkTasksApiError) || error.status === undefined || error.status >= 500;
export function taskErrorMessage(error: unknown, creating = false): string {
  if (creating && unknownTaskOutcome(error)) return 'Результат создания неизвестен. Поручение могло сохраниться. Проверьте список «Мои поручения» перед повторной отправкой.';
  if (error instanceof WorkTasksApiError) {
    if (error.passwordChangeRequired) return 'Необходимо сменить временный пароль. Проверяем сессию…';
    if (error.csrf) return 'Не удалось проверить защитный токен. При следующей отправке будет получен новый токен.';
    if (error.status === 400) return 'Проверьте поля формы или параметры запроса.';
    if (error.status === 401) return 'Сессия завершена. Войдите снова.';
    if (error.status === 403) return 'Доступ к операции с поручениями не предоставлен.';
    if (error.status === 404) return 'Поручение не найдено или недоступно.';
    if (error.status === 409) return 'Исполнитель или оборудование больше недоступны. Проверьте выбранные данные.';
    if (error.status === 429) return 'Слишком много запросов. Подождите и повторите вручную.';
  }
  return 'Не удалось загрузить данные. Повторите запрос.';
}
