import { act, fireEvent, render, screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { ConfigProvider } from 'antd';
import ruRU from 'antd/locale/ru_RU';
import { MemoryRouter, useNavigate } from 'react-router-dom';
import { AxiosError } from 'axios';
import { beforeEach, expect, it } from 'vitest';
import { AppRoutes } from '../../../app/router/AppRouter';
import { currentUserKey } from '../../auth/hooks/useCurrentUser';
import { equipmentKeys } from '../hooks/useEquipment';
import { httpError, testUser } from '../../../test/authServer';
import { mockEquipmentServer, testEquipment } from '../../../test/equipmentServer';
import { testClassroom } from '../../../test/classroomsServer';
import { equipmentDeleteWarning } from '../types';
let mock: ReturnType<typeof mockEquipmentServer>;
beforeEach(() => { mock = mockEquipmentServer(); });
function Navigation() { const navigate = useNavigate(); return <button onClick={() => navigate('/tickets')}>Тестовый переход</button>; }
function openApp() {
  const client = new QueryClient({ defaultOptions: { queries: { retry: false }, mutations: { retry: 3 } } });
  const view = render(<ConfigProvider locale={ruRU} theme={{ token: { motion: false } }}><QueryClientProvider client={client}>
    <MemoryRouter initialEntries={['/equipment']}><AppRoutes /><Navigation /></MemoryRouter>
  </QueryClientProvider></ConfigProvider>);
  return { client, ...view };
}
const row = () => screen.findByRole('row', { name: /Принтер 207/ });
async function createForm() { await userEvent.click(await screen.findByRole('button', { name: 'Добавить оборудование' })); return screen.findByRole('dialog'); }
async function editForm() {
  await userEvent.click(within(await row()).getByRole('button', { name: 'Редактировать' }));
  const dialog = await screen.findByRole('dialog'); await within(dialog).findByLabelText('Название'); return dialog;
}
function writes() { return mock.transport.mock.calls.map(([config]) => config).filter(config => config.method !== 'get' && config.url?.startsWith('/equipment')); }
function deferred() { let resolve!: () => void; const promise = new Promise<void>(done => { resolve = done; }); return { promise, resolve }; }
async function choose(dialog: HTMLElement, label: string, text: string) {
  await userEvent.click(within(dialog).getByLabelText(label));
  await userEvent.click(await screen.findByText(text, { selector: '.ant-select-item-option-content' }));
}
it.each([['Admin'], ['Admin', 'Teacher']])('allows management for %j', async (...roles) => {
  mock.server.user = { ...testUser, roles }; openApp(); await row();
  for (const name of ['Добавить оборудование', 'Редактировать', 'Удалить']) expect(screen.getByRole('button', { name })).toBeTruthy();
});
it.each([['Teacher'], ['Manager'], ['Teacher', 'Manager']])('provides read-only details for %j', async (...roles) => {
  mock.server.user = { ...testUser, roles }; openApp(); await row();
  for (const name of ['Добавить оборудование', 'Редактировать', 'Удалить']) expect(screen.queryByRole('button', { name })).toBeNull();
  await userEvent.click(screen.getByRole('button', { name: 'Сведения' }));
  const detail = await screen.findByRole('dialog');
  expect(await within(detail).findByText(/<b>Обычный текст<\/b>/)).toBeTruthy(); expect(detail.querySelector('b')).toBeNull();
  expect(within(detail).getByText('192.168.10.103')).toBeTruthy();
  await userEvent.click(within(detail).getByRole('button', { name: '101А — Информатика' }));
  await screen.findByText('Сведения о кабинете');
});
it('preserves anonymous and required-password route guards', async () => {
  mock.server.user = null; const first = openApp(); await screen.findByRole('heading', { name: 'Вход в систему' }); first.unmount();
  mock.server.user = { ...testUser, mustChangePassword: true }; openApp(); await screen.findByRole('heading', { name: 'Смените временный пароль' });
  expect(mock.transport.mock.calls.some(([config]) => config.url === '/equipment')).toBe(false);
});
it('shows loading and empty states', async () => {
  const pending = deferred(); mock.equipment.items = []; mock.equipment.beforeRequest = () => pending.promise; openApp();
  await screen.findByText('Загружаем оборудование…'); await act(async () => pending.resolve()); await screen.findByText('В реестре нет оборудования.');
});
it('retries failed reads without losing the session', async () => {
  mock.equipment.error = new AxiosError('Network Error'); const { client } = openApp(); await screen.findByText(/Не удалось загрузить оборудование/);
  expect(client.getQueryData(currentUserKey)).toEqual(testUser); mock.equipment.error = null;
  await userEvent.click(screen.getByRole('button', { name: 'Повторить' })); await row();
});
it('uses server pagination and resets the page when size changes', async () => {
  mock.equipment.items = Array.from({ length: 45 }, (_, i) => ({ ...testEquipment, id: `device-${i}`, name: `Device ${i}` }));
  openApp(); await screen.findByText('Device 0'); await userEvent.click(screen.getByTitle('2')); await screen.findByText('Device 20');
  expect(mock.transport.mock.lastCall![0].params).toEqual({ page: 2, pageSize: 20 });
  await userEvent.click(screen.getByLabelText('размер страницы')); await userEvent.click(screen.getByText('100 / стр.', { selector: '.ant-select-item-option-content' }));
  await waitFor(() => expect(mock.transport.mock.lastCall![0].params).toEqual({ page: 1, pageSize: 100 }));
});
it('validates fields and sends an explicit trimmed payload with CSRF and selected classroom', async () => {
  openApp(); const dialog = await createForm(); await userEvent.click(within(dialog).getByRole('button', { name: 'Сохранить' }));
  await within(dialog).findByText('Введите название оборудования'); expect(writes()).toHaveLength(0);
  fireEvent.change(within(dialog).getByLabelText('Название'), { target: { value: ' Новый принтер ' } });
  fireEvent.change(within(dialog).getByLabelText('IP-адрес'), { target: { value: 'bad-ip' } });
  fireEvent.change(within(dialog).getByLabelText('MAC-адрес'), { target: { value: 'bad-mac' } });
  await userEvent.click(within(dialog).getByRole('button', { name: 'Сохранить' })); await within(dialog).findByText(/Укажите корректный IPv4/); expect(writes()).toHaveLength(0);
  fireEvent.change(within(dialog).getByLabelText('IP-адрес'), { target: { value: ' 2001:db8::1 ' } });
  fireEvent.change(within(dialog).getByLabelText('MAC-адрес'), { target: { value: '00-11-22-aa-bb-cc' } });
  fireEvent.change(within(dialog).getByLabelText('Модель'), { target: { value: ' P3150dn ' } });
  fireEvent.change(within(dialog).getByLabelText('Серийный номер'), { target: { value: '00123' } });
  await choose(dialog, 'Тип', 'Коммутатор'); await choose(dialog, 'Статус', 'В резерве'); await choose(dialog, 'Кабинет', '101А — Информатика');
  await userEvent.click(within(dialog).getByRole('button', { name: 'Сохранить' })); await screen.findByText('Оборудование сохранено'); await screen.findByText('Новый принтер');
  expect(JSON.parse(writes()[0].data)).toEqual({ name: 'Новый принтер', type: 'Switch', status: 'Reserve', manufacturer: null, model: 'P3150dn',
    serialNumber: '00123', inventoryNumber: null, ipAddress: '2001:db8::1', macAddress: '00-11-22-aa-bb-cc', classroomId: testClassroom.id, locationDescription: null, notes: null });
  expect(writes()[0].headers?.['X-CSRF-TOKEN']).toBe('user-csrf'); expect(mock.server.csrfCalls).toBe(1);
});
it('validates string limits before sending', async () => {
  openApp(); const dialog = await createForm();
  for (const [label, length] of [['Название', 201], ['Производитель', 121], ['Комментарий', 2001]] as const)
    fireEvent.change(within(dialog).getByLabelText(label), { target: { value: 'x'.repeat(length) } });
  await userEvent.click(within(dialog).getByRole('button', { name: 'Сохранить' }));
  await within(dialog).findByText('Не более 200 символов'); await within(dialog).findByText('Не более 120 символов'); await within(dialog).findByText('Не более 2000 символов'); expect(writes()).toHaveLength(0);
});
it('searches classrooms on the server and pages through bounded results', async () => {
  mock.classrooms.items = Array.from({ length: 45 }, (_, i) => ({ ...testClassroom, id: `room-${i}`, number: `К-${i}`, name: null }));
  openApp(); const dialog = await createForm(); await userEvent.click(within(dialog).getByLabelText('Кабинет'));
  await screen.findByText('К-0', { selector: '.ant-select-item-option-content' }); await userEvent.click(screen.getByRole('button', { name: 'Далее' }));
  await screen.findByText('К-20', { selector: '.ant-select-item-option-content' });
  await userEvent.type(within(dialog).getByLabelText('Кабинет'), 'К-44');
  await screen.findByText('К-44', { selector: '.ant-select-item-option-content' });
  const calls = mock.transport.mock.calls.map(([config]) => config).filter(config => config.url === '/classrooms');
  expect(calls.at(-1)?.params).toEqual({ page: 1, pageSize: 20, search: 'К-44' });
  expect(calls.some(config => config.params.page === 2 && config.params.pageSize === 20)).toBe(true);
});
it.each([400, 403, 404, 409, undefined])('preserves input and reports create failure %s without retry', async status => {
  openApp(); const dialog = await createForm(); fireEvent.change(within(dialog).getByLabelText('Название'), { target: { value: 'Новый' } });
  mock.equipment.error = status ? httpError(status) : new AxiosError('Network Error');
  if (status === 400) (mock.equipment.error as ReturnType<typeof httpError>).response!.data.errors = { IpAddress: ['Проверьте IP'] };
  await userEvent.click(within(dialog).getByRole('button', { name: 'Сохранить' }));
  await within(dialog).findByRole('alert');
  if (status === 400) await within(dialog).findByText('Проверьте IP');
  expect((within(dialog).getByLabelText('Название') as HTMLInputElement).value).toBe('Новый');
  expect(screen.queryByText('Оборудование сохранено')).toBeNull(); expect(writes()).toHaveLength(1);
});
it('blocks double submission and cancellation while saving', async () => {
  openApp(); const dialog = await createForm(); fireEvent.change(within(dialog).getByLabelText('Название'), { target: { value: 'Новый' } });
  const pending = deferred(); mock.equipment.beforeRequest = async config => { if (config.method === 'post') await pending.promise; };
  const save = within(dialog).getByRole('button', { name: 'Сохранить' }); fireEvent.click(save); fireEvent.click(save);
  await waitFor(() => expect(writes()).toHaveLength(1)); expect((within(dialog).getByRole('button', { name: 'Отмена' }) as HTMLButtonElement).disabled).toBe(true);
  await act(async () => pending.resolve()); await screen.findByText('Оборудование сохранено');
});
it('loads current detail, edits IP/classroom/status and invalidates list and detail', async () => {
  const { client } = openApp(); const dialog = await editForm();
  expect((within(dialog).getByLabelText('Название') as HTMLInputElement).value).toBe('Принтер 207');
  fireEvent.change(within(dialog).getByLabelText('IP-адрес'), { target: { value: '10.0.0.15' } });
  await choose(dialog, 'Статус', 'Выведено из эксплуатации');
  const clear = within(dialog).getByLabelText('Кабинет').closest('.ant-select')!.querySelector('.ant-select-clear')!; fireEvent.mouseDown(clear); fireEvent.click(clear);
  await userEvent.click(within(dialog).getByRole('button', { name: 'Сохранить' })); await screen.findByText('Оборудование сохранено');
  expect(JSON.parse(writes()[0].data)).toMatchObject({ ipAddress: '10.0.0.15', classroomId: null, status: 'Retired' });
  expect(Object.keys(JSON.parse(writes()[0].data))).not.toContain('createdAt');
  expect(mock.equipment.items[0].status).toBe('Retired');
  expect(client.getQueryState(equipmentKeys.detail(testEquipment.id))?.isInvalidated ?? true).toBe(true);
});
it('cancels editing without a write', async () => {
  openApp(); const dialog = await editForm(); fireEvent.change(within(dialog).getByLabelText('Название'), { target: { value: 'Отмена' } });
  await userEvent.click(within(dialog).getByRole('button', { name: 'Отмена' })); expect(writes()).toHaveLength(0); expect(mock.equipment.items[0].name).toBe('Принтер 207');
});
it.each([404, 409])('preserves edit draft after %i', async status => {
  openApp(); const dialog = await editForm(); mock.equipment.error = httpError(status);
  fireEvent.change(within(dialog).getByLabelText('Название'), { target: { value: 'Draft' } }); await userEvent.click(within(dialog).getByRole('button', { name: 'Сохранить' }));
  await within(dialog).findByRole('alert'); expect((within(dialog).getByLabelText('Название') as HTMLInputElement).value).toBe('Draft'); expect(writes()).toHaveLength(1);
});
it('requires delete confirmation, cancel performs no request, success removes detail and refreshes list', async () => {
  const { client } = openApp(); await row(); client.setQueryData(equipmentKeys.detail(testEquipment.id), testEquipment);
  await userEvent.click(screen.getByRole('button', { name: 'Удалить' })); let dialog = await screen.findByRole('dialog'); expect(within(dialog).getByText(equipmentDeleteWarning)).toBeTruthy();
  await userEvent.click(within(dialog).getByRole('button', { name: 'Отмена' })); expect(writes()).toHaveLength(0);
  await userEvent.click(screen.getByRole('button', { name: 'Удалить' })); dialog = await screen.findByRole('dialog');
  await userEvent.click(within(dialog).getByRole('button', { name: 'Удалить' })); await screen.findByText('Оборудование удалено'); await screen.findByText('В реестре нет оборудования.');
  expect(writes()).toHaveLength(1); expect(writes()[0].method).toBe('delete'); expect(client.getQueryData(equipmentKeys.detail(testEquipment.id))).toBeUndefined();
});
it.each([409, 500, undefined])('does not retry or show success after delete failure %s', async status => {
  openApp(); await row(); await userEvent.click(screen.getByRole('button', { name: 'Удалить' })); const dialog = await screen.findByRole('dialog');
  mock.equipment.error = status ? httpError(status) : new AxiosError('Network Error');
  await userEvent.click(within(dialog).getByRole('button', { name: 'Удалить' })); await within(dialog).findByRole('alert');
  expect(screen.queryByText('Оборудование удалено')).toBeNull(); expect(writes()).toHaveLength(1); expect(mock.equipment.items).toHaveLength(1);
});
it('clears private cache on logout and aborts pending GET', async () => {
  const pending = deferred(); let signal: AbortSignal | undefined;
  mock.equipment.beforeRequest = async config => { signal = config.signal as AbortSignal; await pending.promise; };
  const { client } = openApp(); await screen.findByText('Загружаем оборудование…');
  await userEvent.click(screen.getByRole('button', { name: 'Меню пользователя' })); await userEvent.click(await screen.findByRole('menuitem', { name: 'Выйти' }));
  await screen.findByRole('heading', { name: 'Вход в систему' }); expect(signal?.aborted).toBe(true);
  await act(async () => pending.resolve()); expect(client.getQueryCache().findAll({ queryKey: equipmentKeys.all })).toHaveLength(0);
});
it('aborts a pending mutation on navigation and ignores late results', async () => {
  openApp(); const dialog = await createForm(); fireEvent.change(within(dialog).getByLabelText('Название'), { target: { value: 'Late' } });
  const pending = deferred(); let signal: AbortSignal | undefined;
  mock.equipment.beforeRequest = async config => { if (config.method === 'post') { signal = config.signal as AbortSignal; await pending.promise; } };
  await userEvent.click(within(dialog).getByRole('button', { name: 'Сохранить' })); await waitFor(() => expect(writes()).toHaveLength(1));
  await userEvent.click(screen.getByRole('button', { name: 'Тестовый переход' })); expect(signal?.aborted).toBe(true);
  await act(async () => pending.resolve()); expect(screen.queryByText('Оборудование сохранено')).toBeNull();
});
it.each([401, 403])('handles read access error %i appropriately', async status => {
  mock.equipment.error = httpError(status); const { client } = openApp();
  if (status === 401) { await screen.findByRole('heading', { name: 'Вход в систему' }); expect(client.getQueryData(currentUserKey)).toBeNull(); }
  else { await screen.findByText(/Недостаточно прав/); expect(client.getQueryData(currentUserKey)).toEqual(testUser); }
});
