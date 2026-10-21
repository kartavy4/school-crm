import axios from 'axios';

interface UserProblem {
  title?: string;
  code?: string;
}

// Keep Axios responses/configs (and any unexpected response content) out of mutation state.
export class UsersApiError extends Error {
  constructor(public readonly status: number | undefined, public readonly passwordChangeRequired: boolean,
    public readonly csrf: boolean) {
    super('Users API request failed');
  }
}

export function safeUsersError(error: unknown): UsersApiError {
  if (axios.isAxiosError<UserProblem>(error)) {
    const problem = error.response?.data;
    return new UsersApiError(error.response?.status, problem?.code === 'password_change_required',
      problem?.title === 'Недействительный CSRF-токен. Обновите токен и повторите запрос.');
  }
  return new UsersApiError(undefined, false, false);
}

export function usersErrorMessage(error: unknown, changing = false): string {
  if (!(error instanceof UsersApiError)) return 'Не удалось выполнить операцию. Обновите данные.';
  if (error.passwordChangeRequired) return 'Необходимо сменить временный пароль. Проверяем сессию…';
  if (error.status === undefined || error.status >= 500) return changing
    ? 'Ответ сервера не получен. Результат операции неизвестен: обновите данные перед новым действием. Если временный пароль потерян, потребуется новый сброс пароля.'
    : 'Не удалось загрузить сотрудников. Проверьте соединение и повторите попытку.';
  if (error.status === 401) return 'Сессия завершена. Войдите снова.';
  if (error.status === 403) return 'Доступ запрещён. Недостаточно прав или учётная запись Admin защищена.';
  if (error.status === 404) return 'Сотрудник не найден. Обновите список.';
  if (error.status === 409) return 'Логин занят, состояние недопустимо или запись изменена. Обновите данные перед повторной операцией.';
  if (error.status === 429) return 'Слишком много запросов. Попробуйте позже.';
  if (error.status === 400 && error.csrf) return 'Не удалось проверить защитный токен. При следующей операции будет получен новый токен.';
  if (error.status === 400) return 'Проверьте логин, имя и выбранные роли. Сервер отклонил данные.';
  return 'Не удалось выполнить операцию. Обновите данные.';
}
