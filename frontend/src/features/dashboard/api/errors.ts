import axios from 'axios';

export class DashboardApiError extends Error {
  constructor(public readonly status: number | undefined, public readonly passwordChangeRequired = false) {
    super('Dashboard API request failed');
  }
}

export function safeDashboardError(error: unknown): DashboardApiError {
  if (!axios.isAxiosError(error)) return new DashboardApiError(undefined);
  const problem = error.response?.data;
  return new DashboardApiError(error.response?.status, problem?.code === 'password_change_required');
}

export function dashboardErrorMessage(error: unknown): string {
  if (!(error instanceof DashboardApiError) || error.status === undefined || error.status >= 500)
    return 'Не удалось загрузить данные панели. Повторите запрос.';
  if (error.passwordChangeRequired) return 'Необходимо сменить временный пароль. Проверяем сессию…';
  if (error.status === 401) return 'Сессия завершена. Войдите снова.';
  if (error.status === 403) return 'Эта панель недоступна для вашей роли.';
  if (error.status === 400) return 'Проверьте параметры запроса.';
  if (error.status === 429) return 'Слишком много запросов. Подождите и повторите вручную.';
  return 'Не удалось загрузить данные панели. Повторите запрос.';
}
