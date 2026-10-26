import { useEffect, useState } from 'react';
import { Alert, Button, Select, Space } from 'antd';
import { useTicketAssignees } from '../hooks/useTickets';
import { ticketReadErrorMessage } from '../api/errors';
import type { TicketPerson } from '../types';

export function TicketAssigneePicker({ value, onChange, initial, disabled }: {
  disabled?: boolean; value: string | null; onChange: (value: string | null) => void; initial: TicketPerson | null;
}) {
  const [search, setSearch] = useState('');
  const [params, setParams] = useState({ page: 1, pageSize: 20, search: '' });
  const [selected, setSelected] = useState(initial);
  useEffect(() => {
    if (search.trim() === params.search) return;
    const timeout = window.setTimeout(() => setParams({ page: 1, pageSize: 20, search: search.trim() }), 350);
    return () => window.clearTimeout(timeout);
  }, [search, params.search]);
  const query = useTicketAssignees(params);
  const candidates = query.data?.items ?? [];
  const options = candidates.map(person => ({ value: person.id, label: person.displayName }));
  if (value && !options.some(option => option.value === value)) options.unshift({ value, label: selected?.id === value ? selected.displayName : 'Текущий исполнитель' });
  return <div><Select disabled={disabled} aria-label="Новый исполнитель" value={value ?? undefined} allowClear style={{ width: '100%' }}
    placeholder="Не назначен" showSearch={{ filterOption: false, onSearch: setSearch }} options={options} loading={query.isFetching}
    onChange={id => { setSelected(candidates.find(person => person.id === id) ?? null); onChange(id ?? null); }}
    notFoundContent={query.isPending ? 'Загрузка…' : 'Активные IT-администраторы не найдены'}
    popupRender={menu => <>{menu}<Space wrap className="classroom-picker-pages">
      <Button size="small" disabled={params.page === 1 || query.isFetching} onClick={() => setParams(p => ({ ...p, page: p.page - 1 }))}>Назад</Button>
      <span>Страница {params.page}</span><Button size="small" disabled={query.isFetching || !query.data || params.page * params.pageSize >= query.data.totalCount}
        onClick={() => setParams(p => ({ ...p, page: p.page + 1 }))}>Далее</Button></Space></>} />
    {query.isError && <Alert type="error" title={ticketReadErrorMessage(query.error)} action={<Button onClick={() => void query.refetch()}>Повторить</Button>} />}</div>;
}
