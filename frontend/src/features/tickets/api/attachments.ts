import axios from 'axios';
import { apiClient } from '../../../api/client';
import { csrfHeaders } from '../../auth/api/auth';
import { safeTicketsError, TicketsApiError } from './errors';
import type { TicketAttachment } from '../types';

export const attachmentMaxSize = 10 * 1024 * 1024;
export function attachmentValidation(file: File): string | null {
  if (!file.size) return 'Нельзя загрузить пустой файл.';
  if (file.size > attachmentMaxSize) return 'Размер файла не должен превышать 10 МиБ.';
  const extension = file.name.match(/^[^.\/\\:<>"|?*\u0000-\u001f\u007f-\u009f]+\.(jpe?g|png)$/i)?.[1].toLowerCase();
  if (!extension || file.name.length > 180 || file.name !== file.name.trim()) return 'Выберите JPG, JPEG или PNG с простым именем до 180 символов, без пути и двойного расширения.';
  if (file.type !== (extension === 'png' ? 'image/png' : 'image/jpeg')) return 'Тип файла должен соответствовать расширению JPEG или PNG.';
  return null;
}
export async function listTicketAttachments(id: string, signal: AbortSignal) {
  try { return (await apiClient.get<TicketAttachment[]>(`/tickets/${id}/attachments`, { signal })).data; }
  catch (error) { if (axios.isCancel(error)) throw error; throw safeTicketsError(error); }
}
export async function uploadTicketAttachment(id: string, file: File, signal: AbortSignal): Promise<void> {
  try {
    const headers = await csrfHeaders(signal);
    const body = new FormData(); body.append('file', file);
    const response = await apiClient.post(`/tickets/${id}/attachments`, body, { headers, signal, timeout: 60_000 });
    if (response.status !== 201) throw new TicketsApiError(undefined);
  } catch (error) {
    if (axios.isCancel(error) || error instanceof TicketsApiError) throw error;
    throw safeTicketsError(error);
  }
}
export async function downloadTicketAttachment(id: string, attachmentId: string, signal: AbortSignal): Promise<Blob> {
  try {
    const response = await apiClient.get<Blob>(`/tickets/${id}/attachments/${attachmentId}/download`, { signal, responseType: 'blob', timeout: 60_000 });
    if (response.data.size > attachmentMaxSize) throw new TicketsApiError(undefined);
    return response.data;
  } catch (error) {
    if (axios.isCancel(error) || error instanceof TicketsApiError) throw error;
    // Axios returns ProblemDetails as Blob too; preserve the required-password auth flow.
    if (axios.isAxiosError(error) && error.response?.data instanceof Blob && error.response.data.size < 16_384) {
      try { error.response.data = JSON.parse(await error.response.data.text()); } catch { /* Safe status-only error. */ }
    }
    throw safeTicketsError(error);
  }
}
export function attachmentErrorMessage(error: unknown, download = false): string {
  if (!(error instanceof TicketsApiError) || error.status === undefined || error.status >= 500)
    return download ? 'Не удалось скачать файл. Повторите скачивание вручную.' : 'Результат загрузки неизвестен. Файл мог сохраниться. Обновите вложения и проверьте список перед повторной загрузкой.';
  if (error.passwordChangeRequired) return 'Необходимо сменить временный пароль. Проверяем сессию…';
  if (error.csrf) return 'Не удалось проверить защитный токен. Повторная загрузка получит новый токен.';
  if (error.status === 400) return 'Сервер отклонил файл. Проверьте его имя и содержимое.';
  if (error.status === 401) return 'Сессия завершена. Войдите снова.';
  if (error.status === 403) return 'Доступ к вложениям не предоставлен.';
  if (error.status === 404) return 'Заявка или вложение не найдены либо недоступны.';
  if (error.status === 409) return 'Достигнут лимит вложений или данные изменились. Обновите вложения.';
  if (error.status === 413) return 'Размер файла не должен превышать 10 МиБ.';
  if (error.status === 415) return 'Сервер принимает только корректные JPEG и PNG.';
  return 'Запрос не выполнен. Повторите вручную после проверки данных.';
}
