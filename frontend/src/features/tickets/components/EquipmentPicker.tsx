import { useEffect, useState } from 'react';
import { Alert, Button, Select, Space } from 'antd';
import { useEquipmentList } from '../../equipment/hooks/useEquipment';
import { equipmentErrorMessage } from '../../equipment/api/errors';

export function EquipmentPicker({ id, value, onChange }: {
  id?: string; value?: string | null; onChange?: (value: string | null) => void;
}) {
  const [search, setSearch] = useState('');
  const [selected, setSelected] = useState({ value, label: 'Выбранное оборудование' });
  const [params, setParams] = useState({ page: 1, pageSize: 20, search: '' });
  useEffect(() => {
    if (search.trim() === params.search) return;
    const timeout = window.setTimeout(() => setParams({ page: 1, pageSize: 20, search: search.trim() }), 350);
    return () => window.clearTimeout(timeout);
  }, [search, params.search]);
  const query = useEquipmentList(params);
  const options = (query.data?.items ?? []).map(device => ({ value: device.id,
    label: [device.name, device.model, device.ipAddress, device.inventoryNumber,
      device.classroomNumber ? `каб. ${device.classroomNumber}` : null].filter(Boolean).join(' · ') }));
  if (value && !options.some(option => option.value === value)) options.unshift({ value, label: selected.label });
  return <div>
    <Select id={id} value={value ?? undefined} onChange={next => {
      setSelected({ value: next, label: options.find(option => option.value === next)?.label ?? 'Выбранное оборудование' });
      onChange?.(next ?? null);
    }} allowClear showSearch={{ filterOption: false, onSearch: setSearch }} placeholder="Без привязки к оборудованию"
      loading={query.isFetching} options={options} notFoundContent={query.isPending ? 'Загрузка…' : 'Оборудование не найдено'}
      popupRender={menu => <>{menu}<Space className="classroom-picker-pages" wrap>
        <Button size="small" disabled={params.page === 1 || query.isFetching} onClick={() => setParams(p => ({ ...p, page: p.page - 1 }))}>Назад</Button>
        <span>Страница {params.page}</span>
        <Button size="small" disabled={query.isFetching || !query.data || params.page * params.pageSize >= query.data.totalCount}
          onClick={() => setParams(p => ({ ...p, page: p.page + 1 }))}>Далее</Button>
      </Space></>} />
    {query.isError && <Alert type="error" title={equipmentErrorMessage(query.error)}
      action={<Button onClick={() => void query.refetch()}>Повторить</Button>} />}
  </div>;
}
