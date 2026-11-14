import { useEffect, useState } from 'react';
import { Alert, Button, Select, Space } from 'antd';
import { useTaskLookup } from '../hooks/useWorkTasks';
import { taskErrorMessage } from '../api/errors';

export function TaskLookupPicker({ id, kind, value, onChange, disabled, currentLabel }: {
  id?: string; kind: 'assignees' | 'equipment'; value?: string | null; onChange?: (value: string | null) => void; disabled?: boolean;
  currentLabel?: string;
}) {
  const [search, setSearch] = useState('');
  const [params, setParams] = useState({ page: 1, pageSize: 20, search: '' });
  const [selected, setSelected] = useState<{ value: string; label: string } | null>(null);
  useEffect(() => {
    if (search.trim() === params.search) return;
    const timer = window.setTimeout(() => setParams({ page: 1, pageSize: 20, search: search.trim() }), 350);
    return () => window.clearTimeout(timer);
  }, [search, params.search]);
  const query = useTaskLookup(kind, params);
  const options = (query.data?.items ?? []).map(item => ({ value: item.id,
    label: 'displayName' in item ? item.displayName : [item.name, item.classroomNumber ? `каб. ${item.classroomNumber}` : null].filter(Boolean).join(' · ') }));
  // The current value can be missing from the list, for example an assignee who is no longer active.
  // It keeps a readable label instead of a bare identifier and does not block the other fields.
  if (value && !options.some(option => option.value === value)) {
    const fallback = selected?.value === value ? selected : currentLabel ? { value, label: currentLabel } : null;
    if (fallback) options.unshift(fallback);
  }
  return <div><Select id={id} disabled={disabled} value={value ?? undefined} allowClear style={{ width: '100%' }}
    placeholder={kind === 'assignees' ? 'Выберите IT-администратора' : 'Без привязки к оборудованию'}
    showSearch={{ filterOption: false, onSearch: setSearch }} options={options} loading={query.isFetching}
    onChange={next => { setSelected(options.find(option => option.value === next) ?? null); onChange?.(next ?? null); }}
    notFoundContent={query.isPending ? 'Загрузка…' : kind === 'assignees' ? 'Активные IT-администраторы не найдены' : 'Оборудование не найдено'}
    popupRender={menu => <>{menu}<Space wrap className="classroom-picker-pages">
      <Button size="small" disabled={params.page === 1 || query.isFetching} onClick={() => setParams(p => ({ ...p, page: p.page - 1 }))}>Назад</Button>
      <span>Страница {params.page}</span><Button size="small" disabled={query.isFetching || !query.data || params.page * params.pageSize >= query.data.totalCount}
        onClick={() => setParams(p => ({ ...p, page: p.page + 1 }))}>Далее</Button></Space></>} />
    {query.isError && <Alert type="error" title={taskErrorMessage(query.error)} action={<Button onClick={() => void query.refetch()}>Повторить</Button>} />}</div>;
}
