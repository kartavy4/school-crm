import { useEffect, useState } from 'react';
import { Alert, Button, Card, Form, Input, Pagination, Space, Typography } from 'antd';
import { ticketCommentErrorMessage, ticketReadErrorMessage, TicketsApiError } from '../api/errors';
import { useAddTicketComment, useTicketComments } from '../hooks/useTicketActivity';

export function TicketComments({ id }: { id: string }) {
  const [params, setParams] = useState({ page: 1, pageSize: 20 });
  const query = useTicketComments(id, params);
  const [form] = Form.useForm<{ text: string }>();
  const [saved, setSaved] = useState(false);
  const [checkingFirstPage, setCheckingFirstPage] = useState(false);
  const operation = useAddTicketComment(id, () => { form.resetFields(); setParams(p => ({ ...p, page: 1 })); setSaved(true); });
  const uncertain = !!operation.error && (!(operation.error instanceof TicketsApiError) || operation.error.status === undefined || operation.error.status >= 500 || operation.error.status === 409);
  const { refetch } = query;
  const { reset } = operation;
  useEffect(() => {
    if (!checkingFirstPage || params.page !== 1) return;
    let active = true;
    // Refetch only after React has bound the query observer to the first-page key.
    void refetch().then(result => {
      if (!active) return;
      if (result.isSuccess && !result.isFetching && result.data?.page === 1) reset();
      setCheckingFirstPage(false);
    });
    return () => { active = false; };
  }, [checkingFirstPage, params.page, params.pageSize, refetch, reset]);
  const refresh = async () => {
    if (uncertain) {
      setParams(p => ({ ...p, page: 1 }));
      setCheckingFirstPage(true);
      return;
    }
    const result = await refetch();
    if (result.isSuccess) reset();
  };
  return <Card title="Комментарии"><Space orientation="vertical" className="page-stack" size={16}>
    <Button loading={query.isFetching || checkingFirstPage} onClick={() => void refresh()}>Обновить комментарии</Button>
    {query.isError ? <Alert type="error" showIcon title={ticketReadErrorMessage(query.error)} action={<Button onClick={() => void refresh()}>Повторить загрузку комментариев</Button>} />
      : query.isPending ? <Typography.Text>Загружаем комментарии…</Typography.Text>
      : <>
        {!query.data.items.length && <Typography.Text type="secondary">Комментариев пока нет.</Typography.Text>}
        {query.data.items.map(comment => <article key={comment.id} className="ticket-activity-entry">
          <Typography.Text strong>{comment.author.displayName}</Typography.Text>{' · '}
          <Typography.Text type="secondary">{new Date(comment.createdAt).toLocaleString('ru-RU')}</Typography.Text>
          <p className="ticket-description">{comment.text}</p>
        </article>)}
        <Pagination aria-label="Страницы комментариев" current={params.page} pageSize={params.pageSize} total={query.data.totalCount} disabled={checkingFirstPage} showSizeChanger pageSizeOptions={[10,20,50,100]} responsive
          onChange={(page, pageSize) => setParams({ page: pageSize !== params.pageSize ? 1 : page, pageSize })} />
      </>}
    {saved && <Alert type="success" showIcon title="Комментарий добавлен" />}
    {operation.isError && <Alert type="error" showIcon title={ticketCommentErrorMessage(operation.error)} />}
    <Form form={form} layout="vertical" onFinish={({ text }) => { setSaved(false); operation.submit(text); }}>
      <Form.Item name="text" label="Текст комментария" rules={[{ validator: (_, value: string | undefined) =>
        !value?.trim() || value.trim().length > 4000 || /[\u0000-\u0008\u000b\u000c\u000e-\u001f\u007f-\u009f]/.test(value)
          ? Promise.reject(new Error('Введите от 1 до 4000 символов без недопустимых управляющих символов.')) : Promise.resolve() }]}>
        <Input.TextArea rows={4} maxLength={4000} showCount disabled={operation.isPending} />
      </Form.Item>
      <Button type="primary" htmlType="submit" loading={operation.isPending} disabled={operation.isPending || uncertain || checkingFirstPage}>Отправить</Button>
    </Form>
  </Space></Card>;
}
