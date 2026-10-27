import axios from 'axios';

export class TicketsApiError extends Error {
  constructor(public readonly status: number | undefined, public readonly passwordChangeRequired = false,
    public readonly csrf = false, public readonly fields: Record<string, string[]> = {}) {
    super('Tickets API request failed');
  }
}
export function safeTicketsError(error: unknown): TicketsApiError {
  if (!axios.isAxiosError(error)) return new TicketsApiError(undefined);
  const problem = error.response?.data;
  const fields: Record<string, string[]> = {};
  for (const field of ['Title', 'Description', 'Category', 'ClassroomId', 'EquipmentId', 'Text']) {
    const messages: unknown = problem?.errors?.[field];
    if (Array.isArray(messages) && messages.every(message => typeof message === 'string'))
      fields[field[0].toLowerCase() + field.slice(1)] = messages;
  }
  return new TicketsApiError(error.response?.status, problem?.code === 'password_change_required',
    problem?.title === 'Недействительный CSRF-токен. Обновите токен и повторите запрос.', fields);
}
export function ticketsErrorMessage(error: unknown): string {
  if (!(error instanceof TicketsApiError) || error.status === undefined || error.status >= 500)
    return 'Не удалось подтвердить создание заявки. Возможно, обращение сохранилось. Обновите список «Мои заявки» и проверьте результат перед повторной отправкой.';
  if (error.passwordChangeRequired) return 'Необходимо сменить временный пароль. Проверяем сессию…';
  if (error.csrf) return 'Не удалось проверить защитный токен. При следующей отправке будет получен новый токен.';
  if (error.status === 400) return 'Проверьте поля формы. Сервер отклонил данные.';
  if (error.status === 401) return 'Сессия завершена. Войдите снова.';
  if (error.status === 403) return 'Создание заявки доступно только преподавателю.';
  if (error.status === 409) return 'Связанные данные изменились. Проверьте выбранные кабинет и оборудование перед повторной отправкой.';
  if (error.status === 429) return 'Слишком много запросов. Подождите и отправьте заявку вручную.';
  return 'Не удалось создать заявку. Проверьте данные перед повторной отправкой.';
}

export function ticketReadErrorMessage(error: unknown): string {
  if (error instanceof TicketsApiError) {
    if (error.passwordChangeRequired) return 'Необходимо сменить временный пароль. Проверяем сессию…';
    if (error.status === 400) return 'Проверьте параметры запроса.';
    if (error.status === 401) return 'Сессия завершена. Войдите снова.';
    if (error.status === 403) return 'Доступ к заявкам не предоставлен.';
    if (error.status === 404) return 'Заявка не найдена или недоступна.';
    if (error.status === 429) return 'Слишком много запросов. Подождите и повторите вручную.';
  }
  return 'Не удалось загрузить данные. Повторите запрос.';
}
export function ticketUpdateErrorMessage(error: unknown): string {
  if (!(error instanceof TicketsApiError) || error.status === undefined || error.status >= 500)
    return 'Не удалось подтвердить сохранение. Результат неизвестен. Обновите данные и проверьте их перед повторным сохранением.';
  if (error.csrf) return 'Не удалось проверить защитный токен. При следующем сохранении будет получен новый токен.';
  if (error.status === 409) return 'Заявка уже была изменена или исполнитель больше недоступен. Обновите данные перед сохранением.';
  if (error.status === 400) return 'Сервер отклонил данные. Проверьте выбранное значение и обновите карточку.';
  if (error.status === 403 && !error.passwordChangeRequired) return 'Обработка заявок доступна только IT-администратору.';
  return ticketReadErrorMessage(error);
}

export function ticketCommentErrorMessage(error: unknown): string {
  if (!(error instanceof TicketsApiError) || error.status === undefined || error.status >= 500)
    return 'Не удалось подтвердить отправку. Комментарий мог сохраниться. Обновите комментарии и проверьте результат перед повторной отправкой.';
  if (error.csrf) return 'Не удалось проверить защитный токен. При следующей отправке будет получен новый токен.';
  if (error.status === 400) return 'Проверьте текст комментария. Сервер отклонил данные.';
  if (error.status === 409) return 'Заявка или автор больше недоступны. Обновите комментарии перед повторной отправкой.';
  return ticketReadErrorMessage(error);
}
