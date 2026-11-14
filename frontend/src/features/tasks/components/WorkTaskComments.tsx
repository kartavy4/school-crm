import { useEffect, useState } from 'react';
import { Alert, Button, Card, Form, Input, Pagination, Space, Typography } from 'antd';
import { taskCommentErrorMessage, taskErrorMessage, WorkTasksApiError } from '../api/errors';
import { useAddTaskComment, useTaskComments } from '../hooks/useWorkTasks';

export function WorkTaskComments({ id }: { id: string }) {
  const [params, setParams] = useState({ page: 1, pageSize: 20 });
  const query = useTaskComments(id, params);
  const [form] = Form.useForm<{ text: string }>();
  const [saved, setSaved] = useState(false);
  const [checkingFirstPage, setCheckingFirstPage] = useState(false);
  const operation = useAddTaskComment(id, () => { form.resetFields(); setParams(p => ({ ...p, page: 1 })); setSaved(true); });
  // An unknown outcome must not be repeated automatically: the list is checked explicitly first.
  const uncertain = !!operation.error && (!(operation.error instanceof WorkTasksApiError) || operation.error.status === undefined || operation.error.status >= 500);
  const { refetch } = query;
  const { reset } = operation;
  useEffect(() => {
    if (!checkingFirstPage || params.page !== 1) return;
    let active = true;
    void refetch().then(result => {
      if (!active) return;
      // Only a successful check of the first page releases the block; a failed check keeps it.
      if (result.isSuccess && !result.isFetching && result.data?.page === 1) reset();
      setCheckingFirstPage(false);
    });
    return () => { active = false; };
  }, [checkingFirstPage, params.page, params.pageSize, refetch, reset]);
  const refresh = async () => {
    if (uncertain) { setParams(p => ({ ...p, page: 1 })); setCheckingFirstPage(true); return; }
    const result = await refetch();
    if (result.isSuccess) reset();
  };
  // The forbidden outcome is checked in the submit path as well: a disabled button alone does not
  // stop a forced form submission.
  const blocked = uncertain || checkingFirstPage;
  return <Card title="Комментарии"><Space orientation="vertical" className="page-stack" size={16}>
    <Typography.Paragraph type="secondary">Комментарии хранятся без возможности редактирования. Имена участников показаны в текущем виде.</Typography.Paragraph>
    <Button loading={query.isFetching || checkingFirstPage} onClick={() => void refresh()}>{uncertain ? 'Проверить список комментариев' : 'Обновить комментарии'}</Button>
    {/* The list keeps its own stack: a flat fragment would change the number of the outer children and remount the form. */}
    <Space orientation="vertical" size={16}>
      {query.isError ? <Alert type="error" showIcon title={taskErrorMessage(query.error)} action={<Button onClick={() => void refresh()}>Повторить загрузку комментариев</Button>} />
        : query.isPending ? <Typography.Text>Загружаем комментарии…</Typography.Text>
        : <>
          {!query.data.items.length && <Typography.Text type="secondary">Комментариев пока нет.</Typography.Text>}
          {query.data.items.map(comment => <article key={comment.id} className="ticket-activity-entry">
            <Typography.Text strong>{comment.author.displayName}</Typography.Text>{' · '}
            <Typography.Text type="secondary">{new Date(comment.createdAt).toLocaleString('ru-RU')}</Typography.Text>
            <p className="task-description">{comment.text}</p>
          </article>)}
          <Pagination aria-label="Страницы комментариев" current={params.page} pageSize={params.pageSize} total={query.data.totalCount} disabled={checkingFirstPage} responsive
            onChange={(page, pageSize) => setParams({ page: pageSize !== params.pageSize ? 1 : page, pageSize })} />
        </>}
    </Space>
    {saved && <Alert type="success" showIcon title="Комментарий добавлен" />}
    {operation.isError && <Alert type={uncertain ? 'warning' : 'error'} showIcon title={taskCommentErrorMessage(operation.error)} />}
    <Form form={form} layout="vertical" onFinish={({ text }) => {
      if (blocked) return;
      setSaved(false); operation.submit(text);
    }}>
      <Form.Item name="text" label="Текст комментария" rules={[{ validator: (_, value: string | undefined) =>
        !value?.trim() || value.trim().length > 4000 || /[\u0000-\u0008\u000b\u000c\u000e-\u001f\u007f-\u009f]/.test(value)
          ? Promise.reject(new Error('Введите от 1 до 4000 символов без недопустимых управляющих символов.')) : Promise.resolve() }]}>
        <Input.TextArea rows={4} maxLength={4000} showCount disabled={operation.isPending} />
      </Form.Item>
      <Button type="primary" htmlType="submit" loading={operation.isPending} disabled={operation.isPending || blocked}>Отправить</Button>
    </Form>
  </Space></Card>;
}
