import { useEffect, useRef, useState } from 'react';
import { Alert, Button, Card, Space, Typography } from 'antd';
import { attachmentErrorMessage, attachmentValidation } from '../api/attachments';
import { ticketReadErrorMessage, TicketsApiError } from '../api/errors';
import { useAttachmentActions, useTicketAttachments } from '../hooks/useTicketAttachments';

export const attachmentLimits = 'JPEG или PNG, до 10 МиБ каждый, максимум 5 файлов на заявку. Имя до 180 символов без пути и двойного расширения.';
export function TicketAttachments({ id }: { id: string }) {
  const query = useTicketAttachments(id);
  const [file, setFile] = useState<File | null>(null); const [validation, setValidation] = useState<string | null>(null);
  const [saved, setSaved] = useState(false); const [checking, setChecking] = useState(false);
  const input = useRef<HTMLInputElement>(null);
  const mounted = useRef(false);
  useEffect(() => { mounted.current = true; return () => { mounted.current = false; }; }, []);
  const actions = useAttachmentActions(id, () => { setFile(null); if (input.current) input.current.value = ''; setSaved(true); });
  const uncertain = !!actions.error && (!(actions.error instanceof TicketsApiError) || actions.error.status === undefined || actions.error.status >= 500 || actions.error.status === 409);
  const limit = (query.data?.length ?? 0) >= 5;
  const refresh = async () => {
    setChecking(true);
    const result = await query.refetch();
    if (!mounted.current) return;
    if (result.isSuccess && !result.isFetching) actions.reset();
    setChecking(false);
  };
  return <Card title="Вложения"><Space orientation="vertical" className="page-stack" size={16}>
    <Button loading={query.isFetching} disabled={actions.pending || checking} onClick={() => void refresh()}>Обновить вложения</Button>
    {query.isError ? <Alert type="error" showIcon title={ticketReadErrorMessage(query.error)} action={<Button onClick={() => void refresh()}>Повторить загрузку списка вложений</Button>} />
      : query.isPending ? <Typography.Text>Загружаем вложения…</Typography.Text> : <>
        {!query.data.length && <Typography.Text type="secondary">Вложений пока нет.</Typography.Text>}
        {query.data.map(attachment => <article key={attachment.id} className="ticket-activity-entry ticket-attachment">
          <Typography.Text strong>{attachment.originalFileName}</Typography.Text>
          <div>{attachment.sizeBytes < 1024 * 1024 ? `${(attachment.sizeBytes / 1024).toFixed(1)} КБ` : `${(attachment.sizeBytes / (1024 * 1024)).toFixed(1)} МБ`}
            {' · '}{attachment.uploadedBy.displayName}{' · '}{new Date(attachment.createdAt).toLocaleString('ru-RU')}</div>
          <Button loading={actions.downloadId === attachment.id} disabled={actions.downloadId !== null} onClick={() => void actions.download(attachment)} aria-label={`Скачать ${attachment.originalFileName}`}>Скачать</Button>
        </article>)}
      </>}
    {saved && <Alert type="success" title="Вложение загружено" showIcon />}
    {!!actions.error && <Alert type="error" showIcon title={attachmentErrorMessage(actions.error)} />}
    {!!actions.downloadError && <Alert type="error" showIcon title={attachmentErrorMessage(actions.downloadError, true)} />}
    {limit && <Alert type="info" title="У заявки уже пять вложений." />}
    <Typography.Paragraph type="secondary">{attachmentLimits}</Typography.Paragraph>
    <label htmlFor={`ticket-file-${id}`}>Фотография</label>
    <input id={`ticket-file-${id}`} ref={input} className="ticket-file-input" type="file" accept=".jpg,.jpeg,.png,image/jpeg,image/png" disabled={actions.pending || uncertain || checking || limit}
      onChange={event => { const selected = event.target.files?.[0]; setSaved(false); setFile(null); setValidation(null); if (selected) { const error = attachmentValidation(selected); setValidation(error); if (!error) setFile(selected); } }} />
    {validation && <Alert type="error" title={validation} />}
    <Button type="primary" aria-label="Загрузить фотографию" loading={actions.pending} disabled={!file || actions.pending || uncertain || checking || limit || !query.isSuccess}
      onClick={() => { if (file) { setSaved(false); void actions.upload(file); } }}>Загрузить фотографию</Button>
  </Space></Card>;
}
