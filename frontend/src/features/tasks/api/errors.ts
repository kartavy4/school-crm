import axios from 'axios';

export class WorkTasksApiError extends Error {
  constructor(public readonly status?: number, public readonly passwordChangeRequired = false,
    public readonly csrf = false, public readonly fields: Record<string, string[]> = {}, public readonly code?: string) { super('WorkTasks API request failed'); }
}
export function safeTaskError(error: unknown) {
  if (!axios.isAxiosError(error)) return new WorkTasksApiError();
  const problem = error.response?.data;
  const fields: Record<string, string[]> = {};
  for (const field of ['Title', 'Description', 'AssignedToId', 'Priority', 'DueDate', 'EquipmentId', 'Text', 'Version']) {
    const messages: unknown = problem?.errors?.[field];
    if (Array.isArray(messages) && messages.every(message => typeof message === 'string')) fields[field[0].toLowerCase() + field.slice(1)] = messages;
  }
  return new WorkTasksApiError(error.response?.status, problem?.code === 'password_change_required',
    problem?.title === 'Недействительный CSRF-токен. Обновите токен и повторите запрос.', fields,
    ['work_task_stale_version', 'work_task_invalid_transition', 'work_task_invalid_assignee'].includes(problem?.code) ? problem.code : undefined);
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

export function taskStatusErrorMessage(error: unknown) {
  if (unknownTaskOutcome(error)) return 'Результат изменения неизвестен. Статус мог сохраниться. Обновите данные перед новым действием.';
  if (error instanceof WorkTasksApiError && error.status === 409)
    return error.code === 'work_task_invalid_transition' ? 'Переход из текущего статуса недоступен. Обновите данные.'
      : 'Поручение изменилось. Обновите данные перед новым действием.';
  return taskErrorMessage(error);
}

export function taskManagementErrorMessage(error: unknown) {
  if (unknownTaskOutcome(error)) return 'Результат изменения неизвестен. Параметры могли сохраниться. Обновите данные перед новым действием.';
  if (error instanceof WorkTasksApiError && error.status === 409)
    return error.code === 'work_task_invalid_assignee' ? 'Исполнитель больше недоступен. Выберите активного IT-администратора.'
      : error.code === 'work_task_invalid_transition' ? 'Действие недоступно в текущем состоянии поручения. Обновите данные.'
      : 'Поручение изменилось. Обновите данные перед новым действием.';
  return taskErrorMessage(error);
}

export function taskCancelErrorMessage(error: unknown) {
  if (unknownTaskOutcome(error)) return 'Результат отмены неизвестен. Поручение могло быть отменено. Обновите данные перед новым действием.';
  if (error instanceof WorkTasksApiError && error.status === 409)
    return error.code === 'work_task_invalid_transition' ? 'Отменить выполненное поручение нельзя. Обновите данные.'
      : 'Поручение изменилось. Обновите данные перед новым действием.';
  return taskErrorMessage(error);
}

export function taskCommentErrorMessage(error: unknown) {
  if (unknownTaskOutcome(error)) return 'Результат отправки неизвестен. Комментарий мог сохраниться. Проверьте список комментариев перед повторной отправкой.';
  if (error instanceof WorkTasksApiError && error.status === 400) return 'Проверьте текст комментария.';
  return taskErrorMessage(error);
}
