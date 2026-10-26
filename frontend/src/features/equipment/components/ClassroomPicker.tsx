import { useEffect, useState } from 'react';
import { Alert, Button, Select, Space } from 'antd';
import { useClassrooms } from '../../classrooms/hooks/useClassrooms';
import { classroomsErrorMessage } from '../../classrooms/api/errors';

// Reuse the existing paginated/searchable API; never fetch the whole classroom registry.
export function ClassroomPicker({ id, value, onChange, initialLabel, filterMode = false, placeholder }: {
  id?: string; value?: string | null; onChange?: (value: string | null) => void; initialLabel?: string; filterMode?: boolean; placeholder?: string;
}) {
  const [search, setSearch] = useState('');
  const [selected, setSelected] = useState({ value, label: initialLabel ?? 'Выбранный кабинет' });
  const [params, setParams] = useState({ page: 1, pageSize: 20, search: '' });
  useEffect(() => {
    if (search.trim() === params.search) return;
    const timeout = window.setTimeout(() => setParams({ page: 1, pageSize: 20, search: search.trim() }), 350);
    return () => window.clearTimeout(timeout);
  }, [search, params.search]);
  const query = useClassrooms(params);
  const options = (query.data?.items ?? []).map(room => ({ value: room.id, label: `${room.number}${room.name ? ' — ' + room.name : ''}` }));
  if (filterMode) options.unshift({ value: 'without-classroom', label: 'Без кабинета' });
  if (value && !options.some(option => option.value === value)) options.unshift({ value, label: selected.value === value ? selected.label : 'Выбранный кабинет' });
  return <div>
    <Select id={id} value={value ?? undefined} onChange={next => {
      setSelected({ value: next, label: options.find(option => option.value === next)?.label ?? 'Выбранный кабинет' });
      onChange?.(next ?? null);
    }} allowClear
      showSearch={{ filterOption: false, onSearch: setSearch }} placeholder={placeholder ?? (filterMode ? 'Все кабинеты' : 'Без привязки к кабинету')}
      loading={query.isFetching} options={options} notFoundContent={query.isPending ? 'Загрузка…' : 'Кабинеты не найдены'}
      popupRender={menu => <>{menu}<Space className="classroom-picker-pages" wrap>
        <Button size="small" disabled={params.page === 1 || query.isFetching} onClick={() => setParams(p => ({ ...p, page: p.page - 1 }))}>Назад</Button>
        <span>Страница {params.page}</span>
        <Button size="small" disabled={query.isFetching || !query.data || params.page * params.pageSize >= query.data.totalCount}
          onClick={() => setParams(p => ({ ...p, page: p.page + 1 }))}>Далее</Button>
      </Space></>} />
    {query.isError && <Alert type="error" title={classroomsErrorMessage(query.error)}
      action={<Button onClick={() => void query.refetch()}>Повторить</Button>} />}
  </div>;
}
