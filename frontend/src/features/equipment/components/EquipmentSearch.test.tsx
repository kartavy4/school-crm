import { act, fireEvent, render, screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { ConfigProvider } from 'antd';
import ruRU from 'antd/locale/ru_RU';
import { MemoryRouter } from 'react-router-dom';
import { beforeEach, expect, it, vi } from 'vitest';
import { AppRoutes } from '../../../app/router/AppRouter';
import { currentUserKey } from '../../auth/hooks/useCurrentUser';
import { equipmentKeys } from '../hooks/useEquipment';
import { httpError, testUser } from '../../../test/authServer';
import { mockEquipmentServer, testEquipment } from '../../../test/equipmentServer';
import { testClassroom } from '../../../test/classroomsServer';
import type { EquipmentListQuery } from '../types';

let mock: ReturnType<typeof mockEquipmentServer>;
beforeEach(() => { mock = mockEquipmentServer(); });
function openApp() {
  const client = new QueryClient({ defaultOptions: { queries: { retry: false } } });
  render(<ConfigProvider locale={ruRU} theme={{ token: { motion: false } }}><QueryClientProvider client={client}>
    <MemoryRouter initialEntries={['/equipment']}><AppRoutes /></MemoryRouter>
  </QueryClientProvider></ConfigProvider>);
  return client;
}
const calls = () => mock.transport.mock.calls.map(([c]) => c).filter(c => c.url === '/equipment' && c.method === 'get');
const search = (value: string) => fireEvent.change(screen.getByLabelText('Поиск оборудования'), { target: { value } });
async function choose(label: string, text: string) {
  await userEvent.click(screen.getByLabelText(label));
  await userEvent.click(await screen.findByText(text, { selector: '.ant-select-item-option-content' }));
}
function many() { mock.equipment.items = Array.from({ length: 45 }, (_, i) => ({ ...testEquipment, id: `device-${i}`, name: `Device ${i}` })); }

it('debounces rapid input for 350ms, trims it, searches Cyrillic and displays matching identifiers', async () => {
  openApp(); await screen.findByText('Принтер 207');
  const count = calls().length;
  vi.useFakeTimers();
  try {
    search('Пр'); await act(async () => { vi.advanceTimersByTime(200); });
    search('  пРиНтЕр  '); await act(async () => { vi.advanceTimersByTime(349); });
    expect(calls()).toHaveLength(count);
    await act(async () => { await vi.advanceTimersByTimeAsync(1); });
    await act(async () => { await vi.runOnlyPendingTimersAsync(); });
  } finally { vi.useRealTimers(); }
  await waitFor(() => expect(calls().at(-1)?.params).toMatchObject({ page: 1, search: 'пРиНтЕр' }));
  await screen.findByText('192.168.10.103'); await screen.findByText('00123');
  expect(calls()).toHaveLength(count + 1);
});

it('aborts an outdated search and never replaces the newer results with its late response', async () => {
  mock.equipment.items.push({ ...testEquipment, id: 'second', name: 'Новый результат', model: 'NewModel' });
  openApp(); await screen.findByText('Принтер 207');
  let release!: () => void; const pending = new Promise<void>(done => { release = done; }); let signal: AbortSignal | undefined;
  mock.equipment.beforeRequest = async config => { if (config.params?.search === '192') { signal = config.signal as AbortSignal; await pending; } };
  search('192'); await waitFor(() => expect(signal).toBeDefined());
  search('NewModel'); await screen.findByText('Новый результат'); expect(signal?.aborted).toBe(true);
  await act(async () => release());
  expect(screen.queryByText('Принтер 207')).toBeNull(); expect(screen.getByText('Новый результат')).toBeTruthy();
});

it('combines all filters, preserves them on search and supports the bounded classroom lookup', async () => {
  openApp(); await screen.findByText('Принтер 207');
  await choose('Тип оборудования', 'Принтер'); await choose('Статус оборудования', 'Используется');
  await choose('Фильтр кабинета', '101А — Информатика'); search('Kyocera');
  await waitFor(() => expect(calls().at(-1)?.params).toMatchObject({ search: 'Kyocera', type: 'Printer', status: 'Active', classroomId: testClassroom.id }));
  expect(mock.transport.mock.calls.some(([c]) => c.url === '/classrooms' && c.params.pageSize === 20)).toBe(true);
  await screen.findByText('Принтер 207');
  search(''); await waitFor(() => expect(calls().at(-1)?.params).toMatchObject({ search: undefined, type: 'Printer', status: 'Active', classroomId: testClassroom.id }));
});

it('switches between no classroom, a concrete classroom and all classrooms without conflicting parameters', async () => {
  mock.equipment.items.push({ ...testEquipment, id: 'unlinked', name: 'Без привязки', classroomId: null, classroomNumber: null });
  openApp(); await screen.findByText('Принтер 207'); await choose('Фильтр кабинета', 'Без кабинета');
  await screen.findByText('Без привязки'); expect(screen.queryByText('Принтер 207')).toBeNull();
  expect(calls().at(-1)?.params).toMatchObject({ withoutClassroom: true, classroomId: undefined });
  await choose('Фильтр кабинета', '101А — Информатика'); await screen.findByText('Принтер 207');
  expect(calls().at(-1)?.params).toMatchObject({ classroomId: testClassroom.id, withoutClassroom: undefined });
  const clear = screen.getByLabelText('Фильтр кабинета').closest('.ant-select')!.querySelector('.ant-select-clear')!;
  fireEvent.mouseDown(clear); fireEvent.click(clear); await screen.findByText('Без привязки');
  expect(calls().at(-1)?.params).toMatchObject({ classroomId: undefined, withoutClassroom: undefined });
});

it('keeps a selected classroom label while paging and searching lookup results', async () => {
  mock.classrooms.items = Array.from({ length: 45 }, (_, i) => ({ ...testClassroom, id: `room-${i}`, number: `К-${i}`, name: null }));
  openApp(); await screen.findByText('Принтер 207'); await choose('Фильтр кабинета', 'К-0');
  await userEvent.click(screen.getByLabelText('Фильтр кабинета')); await userEvent.click(screen.getByRole('button', { name: 'Далее' }));
  await screen.findByText('К-20', { selector: '.ant-select-item-option-content' });
  expect(screen.getByLabelText('Фильтр кабинета').closest('.ant-select')!.textContent).toContain('К-0');
  await userEvent.type(screen.getByLabelText('Фильтр кабинета'), 'К-44');
  await screen.findByText('К-44', { selector: '.ant-select-item-option-content' });
  const lookups = mock.transport.mock.calls.map(([c]) => c).filter(c => c.url === '/classrooms');
  expect(lookups.at(-1)?.params).toEqual({ page: 1, pageSize: 20, search: 'К-44' });
});

it('sorts on the server, preserves filters and resets page while retaining page size', async () => {
  many(); openApp(); await screen.findByText('Device 0');
  await choose('Тип оборудования', 'Принтер'); await userEvent.click(screen.getByTitle('2')); await screen.findByText('Device 20');
  await choose('Сортировать по', 'Название'); await choose('Направление сортировки', 'По убыванию');
  await waitFor(() => expect(calls().at(-1)?.params).toMatchObject({ page: 1, pageSize: 20, type: 'Printer', sortBy: 'name', sortDirection: 'desc' }));
  expect(screen.getByLabelText('Направление сортировки').closest('.ant-select')!.textContent).toContain('По убыванию');
  await userEvent.click(screen.getByTitle('2')); await waitFor(() => expect(calls().at(-1)?.params).toMatchObject({ page: 2, sortBy: 'name', type: 'Printer' }));
  await userEvent.click(screen.getByLabelText('размер страницы')); await userEvent.click(screen.getByText('100 / стр.', { selector: '.ant-select-item-option-content' }));
  await waitFor(() => expect(calls().at(-1)?.params).toMatchObject({ page: 1, pageSize: 100, sortDirection: 'desc', type: 'Printer' }));
});

it('resets page on new search and clears every condition without changing page size', async () => {
  many(); openApp(); await screen.findByText('Device 0'); await userEvent.click(screen.getByTitle('2')); await screen.findByText('Device 20');
  search('Device 4'); await screen.findByText('Всего: 6');
  expect(calls().at(-1)?.params).toMatchObject({ page: 1, pageSize: 20, search: 'Device 4' });
  await choose('Тип оборудования', 'Принтер'); await choose('Статус оборудования', 'Используется'); await choose('Фильтр кабинета', 'Без кабинета');
  await choose('Сортировать по', 'Модель'); await choose('Направление сортировки', 'По убыванию');
  await userEvent.click(screen.getByRole('button', { name: 'Сбросить фильтры' })); await screen.findByText('Device 0');
  expect(calls().at(-1)?.params).toEqual({ page: 1, pageSize: 20 }); expect((screen.getByLabelText('Поиск оборудования') as HTMLInputElement).value).toBe('');
  expect(screen.getByLabelText('Сортировать по').closest('.ant-select')!.textContent).toContain('Дата добавления');
});

it('distinguishes an empty registry from no matches and allows reset', async () => {
  openApp(); await screen.findByText('Принтер 207'); search('missing');
  await screen.findByText('По заданным условиям оборудование не найдено. Сбросьте фильтры.');
  await userEvent.click(screen.getByRole('button', { name: 'Сбросить фильтры' })); await screen.findByText('Принтер 207');
});

it.each([400, 403, 401])('handles a search error %i with the existing session behavior', async status => {
  const client = openApp(); await screen.findByText('Принтер 207'); mock.equipment.error = httpError(status); search('Kyocera');
  if (status === 401) { await screen.findByRole('heading', { name: 'Вход в систему' }); expect(client.getQueryData(currentUserKey)).toBeNull(); }
  else {
    await screen.findByText(status === 400 ? /Проверьте условия поиска/ : /Недостаточно прав/);
    expect(client.getQueryData(currentUserKey)).toEqual(testUser); mock.equipment.error = null;
    await userEvent.click(screen.getByRole('button', { name: 'Повторить' })); await screen.findByText('Принтер 207');
  }
});

it('refetches active filters after edit, removes mismatches and corrects an empty final page', async () => {
  mock.equipment.items = Array.from({ length: 11 }, (_, i) => ({ ...testEquipment, id: `device-${i}`, name: `Device ${i}` }));
  openApp(); await screen.findByText('Device 0'); await choose('Тип оборудования', 'Принтер'); await choose('Статус оборудования', 'Используется');
  await userEvent.click(screen.getByLabelText('размер страницы')); await userEvent.click(screen.getByText('10 / стр.', { selector: '.ant-select-item-option-content' }));
  await userEvent.click(screen.getByTitle('2')); const row = await screen.findByRole('row', { name: /Device 10/ });
  await userEvent.click(within(row).getByRole('button', { name: 'Редактировать' })); const dialog = await screen.findByRole('dialog');
  await within(dialog).findByLabelText('Название'); await userEvent.click(within(dialog).getByLabelText('Тип'));
  await userEvent.click(await within(document.querySelector('.ant-select-dropdown:not(.ant-select-dropdown-hidden)')! as HTMLElement).findByText('Коммутатор', { selector: '.ant-select-item-option-content' }));
  await userEvent.click(within(dialog).getByRole('button', { name: 'Сохранить' })); await screen.findByText('Оборудование сохранено'); await screen.findByText('Device 0');
  expect(screen.queryByText('Device 10')).toBeNull(); expect(calls().at(-1)?.params).toMatchObject({ page: 1, pageSize: 10, type: 'Printer', status: 'Active' });
});

it('includes every result-affecting parameter in the query key', () => {
  const base: EquipmentListQuery = { page: 1, pageSize: 20 };
  const variants: Partial<EquipmentListQuery>[] = [{ page: 2 }, { pageSize: 50 }, { search: '00123' }, { type: 'Printer' }, { status: 'Repair' },
    { classroomId: 'room' }, { withoutClassroom: true }, { sortBy: 'name' }, { sortDirection: 'desc' }];
  expect(new Set([base, ...variants.map(change => ({ ...base, ...change }))].map(params => JSON.stringify(equipmentKeys.list(params)))).size).toBe(10);
});
