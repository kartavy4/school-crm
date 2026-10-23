import { Button, Input, Select } from 'antd';
import { equipmentTypes, equipmentStatuses, equipmentSortFields, type EquipmentListQuery } from '../types';
import { ClassroomPicker } from './ClassroomPicker';

export function EquipmentFilters({ params, search, onSearch, onChange, onReset }: {
  params: EquipmentListQuery;
  search: string;
  onSearch: (value: string) => void;
  onChange: (change: Partial<EquipmentListQuery>) => void;
  onReset: () => void;
}) {
  return <div className="equipment-filters">
    <div className="equipment-search"><label htmlFor="equipment-search">Поиск оборудования</label>
      <Input id="equipment-search" value={search} onChange={event => onSearch(event.target.value)} allowClear maxLength={200}
        placeholder="Поиск по названию, модели, IP, серийному или инвентарному номеру" />
      <span className="equipment-search-hint">Также ищет по производителю</span>
    </div>
    <div><label htmlFor="equipment-type">Тип оборудования</label>
      <Select id="equipment-type" value={params.type} allowClear placeholder="Все типы"
        options={Object.entries(equipmentTypes).map(([value, label]) => ({ value, label }))}
        onChange={type => onChange({ type })} /></div>
    <div><label htmlFor="equipment-status">Статус оборудования</label>
      <Select id="equipment-status" value={params.status} allowClear placeholder="Все статусы"
        options={Object.entries(equipmentStatuses).map(([value, label]) => ({ value, label }))}
        onChange={status => onChange({ status })} /></div>
    <div><label htmlFor="equipment-classroom">Фильтр кабинета</label>
      <ClassroomPicker id="equipment-classroom" filterMode value={params.withoutClassroom ? 'without-classroom' : params.classroomId}
        onChange={value => onChange({ classroomId: value && value !== 'without-classroom' ? value : undefined,
          withoutClassroom: value === 'without-classroom' ? true : undefined })} /></div>
    <div><label htmlFor="equipment-sort">Сортировать по</label>
      <Select id="equipment-sort" value={params.sortBy ?? 'createdAt'}
        options={Object.entries(equipmentSortFields).map(([value, label]) => ({ value, label }))}
        onChange={sortBy => onChange({ sortBy })} /></div>
    <div><label htmlFor="equipment-direction">Направление сортировки</label>
      <Select id="equipment-direction" value={params.sortDirection ?? 'asc'}
        options={[{ value: 'asc', label: 'По возрастанию' }, { value: 'desc', label: 'По убыванию' }]}
        onChange={sortDirection => onChange({ sortDirection })} /></div>
    <Button className="equipment-filter-reset" onClick={onReset}>Сбросить фильтры</Button>
  </div>;
}
