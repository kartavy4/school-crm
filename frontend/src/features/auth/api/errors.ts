import axios from 'axios';

interface ProblemDetails {
  title?: string;
}

export function authErrorMessage(error: unknown, operation: 'login' | 'logout' | 'session'): string {
  if (axios.isAxiosError<ProblemDetails>(error)) {
    if (!error.response) return 'Не удалось связаться с сервером. Проверьте соединение и повторите попытку.';
    const { status, data } = error.response;
    if (status === 401 && operation === 'login') return 'Неверный логин или пароль';
    if (status === 403) return 'Доступ запрещён. Обратитесь к IT-специалисту.';
    if (status === 429) return 'Слишком много попыток входа. Попробуйте позже';
    if (status === 400 && data?.title === 'Недействительный CSRF-токен. Обновите токен и повторите запрос.') {
      return 'Не удалось проверить защитный токен. Повторите операцию — новый токен будет получен автоматически.';
    }
    if (status === 400 && operation === 'login') return 'Проверьте логин и пароль: каждое поле должно содержать от 1 до 256 символов.';
    if (status >= 500) return 'Сервер временно недоступен. Попробуйте позже.';
  }
  return operation === 'logout' ? 'Не удалось выйти. Повторите попытку.'
    : operation === 'session' ? 'Не удалось проверить сессию. Повторите попытку.'
      : 'Не удалось выполнить вход. Повторите попытку.';
}
