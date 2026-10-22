import axios from 'axios';

export class ClassroomsApiError extends Error {
  constructor(public readonly status: number | undefined, public readonly passwordChangeRequired = false,
    public readonly csrf = false, public readonly fields: Record<string, string[]> = {}) {
    super('Classrooms API request failed');
  }
}

export function safeClassroomsError(error: unknown): ClassroomsApiError {
  if (!axios.isAxiosError(error)) return new ClassroomsApiError(undefined);
  const problem = error.response?.data;
  // Only known validation fields and string messages are accepted; never retain Axios configuration.
  const fields: Record<string, string[]> = {};
  for (const field of ['Number', 'Name', 'Floor', 'Description']) {
    const messages: unknown = problem?.errors?.[field];
    if (Array.isArray(messages) && messages.every(message => typeof message === 'string')) fields[field.toLowerCase()] = messages;
  }
  return new ClassroomsApiError(error.response?.status, problem?.code === 'password_change_required',
    problem?.title === 'Недействительный CSRF-токен. Обновите токен и повторите запрос.', fields);
}

export function classroomsErrorMessage(error: unknown, changing = false): string {
  if (!(error instanceof ClassroomsApiError)) return 'Не удалось выполнить операцию. Обновите данные.';
  if (error.passwordChangeRequired) return 'Необходимо сменить временный пароль. Проверяем сессию…';
  if (error.status === undefined || error.status >= 500) return changing
    ? 'Ответ сервера не получен. Результат операции неизвестен: обновите список и проверьте кабинет перед повторным сохранением.'
    : 'Не удалось загрузить кабинеты. Проверьте соединение и повторите попытку.';
  if (error.status === 400 && error.csrf) return 'Не удалось проверить защитный токен. При следующей операции будет получен новый токен.';
  if (error.status === 400) return 'Проверьте поля формы. Сервер отклонил данные.';
  if (error.status === 401) return 'Сессия завершена. Войдите снова.';
  if (error.status === 403) return 'Доступ запрещён. Недостаточно прав.';
  if (error.status === 404) return 'Кабинет не найден. Обновите список.';
  if (error.status === 409) return 'Кабинет с таким номером уже существует';
  return 'Не удалось выполнить операцию. Обновите данные.';
}
