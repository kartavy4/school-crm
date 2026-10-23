import { act, fireEvent, render, screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { ConfigProvider } from 'antd';
import ruRU from 'antd/locale/ru_RU';
import { MemoryRouter } from 'react-router-dom';
import { AxiosError } from 'axios';
import { beforeEach, expect, it } from 'vitest';
import { AppRoutes } from '../../../app/router/AppRouter';
import { currentUserKey } from '../../auth/hooks/useCurrentUser';
import { httpError, testUser } from '../../../test/authServer';
import { mockEquipmentServer, testEquipment } from '../../../test/equipmentServer';
import { maintenanceKeys } from '../hooks/useMaintenance';
import { equipmentKeys } from '../hooks/useEquipment';
import type { MaintenanceRecord } from '../maintenanceTypes';
import { EquipmentDetailsDrawer } from './EquipmentDetailsDrawer';

let mock: ReturnType<typeof mockEquipmentServer>;
const entry: MaintenanceRecord = { id: 'record-1', equipmentId: testEquipment.id, performedOn: '2026-10-22',
  description: '<script>alert(1)</script>\nЗамена картриджа', createdByDisplayName: 'Тестовый автор', createdAt: '2026-10-23T09:00:00Z' };
beforeEach(() => { mock = mockEquipmentServer(); });
function openApp() {
  const client = new QueryClient({ defaultOptions: { queries: { retry: false }, mutations: { retry: 3 } } });
  const view = render(<ConfigProvider locale={ruRU} theme={{ token: { motion: false } }}><QueryClientProvider client={client}>
    <MemoryRouter initialEntries={['/equipment']}><AppRoutes /></MemoryRouter>
  </QueryClientProvider></ConfigProvider>);
  return { client, ...view };
}
async function openHistory() {
  await userEvent.click(await screen.findByRole('button', { name: 'Сведения' }));
  return screen.findByRole('region', { name: 'История обслуживания' });
}
async function openForm() {
  const history = await openHistory();
  await userEvent.click(await within(history).findByRole('button', { name: 'Добавить запись об обслуживании' }));
  return maintenanceDialog();
}
async function maintenanceDialog() {
  // Ant Design uses the same synthetic title id for nested dialogs in Vitest.
  const title = await screen.findByText('Добавить запись об обслуживании', { selector: '.ant-modal-title' });
  return title.closest('[role="dialog"]') as HTMLElement;
}
async function fillForm(dialog: HTMLElement, description = ' Выполнены работы\nПроверка ') {
  const date = within(dialog).getByLabelText('Дата обслуживания');
  await userEvent.type(date, '22.10.2026');
  fireEvent.keyDown(date, { key: 'Enter', code: 'Enter' });
  fireEvent.blur(date);
  fireEvent.change(within(dialog).getByLabelText('Выполненные работы'), { target: { value: description } });
}
function calls(method: string) { return mock.transport.mock.calls.map(([config]) => config).filter(config => config.method === method && config.url?.endsWith('/maintenance')); }
function deferred() { let resolve!: () => void; const promise = new Promise<void>(done => { resolve = done; }); return { promise, resolve }; }

it('shows empty history and loads it only after opening details', async () => {
  openApp(); await screen.findByText('Принтер 207'); expect(calls('get')).toHaveLength(0);
  const history = await openHistory(); await within(history).findByText('История обслуживания пока пуста');
  expect(calls('get')[0]).toMatchObject({ url: `/equipment/${testEquipment.id}/maintenance`, params: { page: 1, pageSize: 20 } });
});
it('shows date-only, plain multiline text, author and registration time', async () => {
  mock.maintenance.items = [entry]; openApp(); const history = await openHistory();
  await within(history).findByText('Дата обслуживания: 22.10.2026');
  expect(within(history).getByText(/<script>alert\(1\)<\/script>/).textContent).toBe(entry.description);
  expect(history.querySelector('script')).toBeNull(); expect(within(history).getByText('Добавил: Тестовый автор')).toBeTruthy();
  expect(within(history).getByText(`Создано: ${new Date(entry.createdAt).toLocaleString('ru-RU')}`)).toBeTruthy();
});
it('shows loading, read error and manual retry', async () => {
  const pending = deferred(); mock.maintenance.beforeRequest = () => pending.promise; openApp(); const history = await openHistory();
  await within(history).findByLabelText('Загрузка истории обслуживания');
  mock.maintenance.error = new AxiosError('Network Error'); await act(async () => pending.resolve());
  await within(history).findByText(/Не удалось загрузить историю обслуживания/);
  mock.maintenance.error = null; mock.maintenance.items = [entry];
  await userEvent.click(within(history).getByRole('button', { name: 'Повторить' }));
  await within(history).findByText('Добавил: Тестовый автор'); expect(calls('get')).toHaveLength(2);
});
it.each([['Teacher'], ['Manager'], ['Teacher', 'Manager']])('makes history read-only for %j', async (...roles) => {
  mock.server.user = { ...testUser, roles }; mock.maintenance.items = [entry]; openApp(); const history = await openHistory();
  await within(history).findByText('Добавил: Тестовый автор');
  expect(within(history).queryByRole('button', { name: 'Добавить запись об обслуживании' })).toBeNull();
  expect(screen.queryByText('Добавить запись об обслуживании', { selector: '.ant-modal-title' })).toBeNull(); expect(calls('post')).toHaveLength(0);
});
it.each([['Admin'], ['Admin', 'Teacher']])('allows Admin %j to create with date-only ISO, fresh CSRF and targeted invalidation', async (...roles) => {
  mock.server.user = { ...testUser, roles }; const { client } = openApp(); const dialog = await openForm();
  const registryReads = mock.transport.mock.calls.filter(([config]) => config.url === '/equipment').length;
  await fillForm(dialog); await userEvent.click(within(dialog).getByRole('button', { name: 'Сохранить' }));
  await screen.findByText('Запись об обслуживании добавлена'); await screen.findByText('Дата обслуживания: 22.10.2026');
  expect(calls('post')).toHaveLength(1); expect(JSON.parse(calls('post')[0].data)).toEqual({ performedOn: '2026-10-22', description: 'Выполнены работы\nПроверка' });
  expect(calls('post')[0].url).toBe(`/equipment/${testEquipment.id}/maintenance`);
  expect(calls('post')[0].headers?.['X-CSRF-TOKEN']).toBe('user-csrf'); expect(mock.server.csrfCalls).toBe(1);
  expect(mock.transport.mock.calls.filter(([config]) => config.url === '/equipment')).toHaveLength(registryReads);
  expect(client.getQueryState(equipmentKeys.detail(testEquipment.id))?.isInvalidated).toBe(false);
});
it('validates required date, whitespace, length and forbidden controls before POST', async () => {
  openApp(); const dialog = await openForm();
  await userEvent.click(within(dialog).getByRole('button', { name: 'Сохранить' }));
  await within(dialog).findByText('Укажите дату обслуживания'); await within(dialog).findByText('Опишите выполненные работы');
  await fillForm(dialog, ' \n '); await userEvent.click(within(dialog).getByRole('button', { name: 'Сохранить' }));
  await within(dialog).findByText('Опишите выполненные работы');
  fireEvent.change(within(dialog).getByLabelText('Выполненные работы'), { target: { value: 'я'.repeat(2001) } });
  await userEvent.click(within(dialog).getByRole('button', { name: 'Сохранить' })); await within(dialog).findByText('Не более 2000 символов');
  fireEvent.change(within(dialog).getByLabelText('Выполненные работы'), { target: { value: 'bad\u0001' } });
  await userEvent.click(within(dialog).getByRole('button', { name: 'Сохранить' })); await within(dialog).findByText('Недопустимые управляющие символы');
  expect(calls('post')).toHaveLength(0);
});
it.each([400, 403, 404, 409, undefined])('preserves form after %s and never retries POST', async status => {
  openApp(); const dialog = await openForm(); await fillForm(dialog);
  mock.maintenance.error = status ? httpError(status) : new AxiosError('Network Error');
  if (status === 400) (mock.maintenance.error as ReturnType<typeof httpError>).response!.data.errors = { Description: ['Уточните описание'] };
  await userEvent.click(within(dialog).getByRole('button', { name: 'Сохранить' })); await within(dialog).findByRole('alert');
  if (status === 400) await within(dialog).findByText('Уточните описание');
  if (status === 404) await within(dialog).findByText(/Оборудование больше не существует/);
  if (status === undefined) await within(dialog).findByText(/Результат создания неизвестен: обновите историю/);
  expect((within(dialog).getByLabelText('Выполненные работы') as HTMLTextAreaElement).value).toBe(' Выполнены работы\nПроверка ');
  expect(calls('post')).toHaveLength(1); expect(screen.queryByText('Запись об обслуживании добавлена')).toBeNull();
});
it('blocks double submit while POST is pending', async () => {
  openApp(); const dialog = await openForm(); await fillForm(dialog); const pending = deferred();
  mock.maintenance.beforeRequest = async config => { if (config.method === 'post') await pending.promise; };
  const save = within(dialog).getByRole('button', { name: 'Сохранить' }); fireEvent.click(save); fireEvent.click(save);
  await waitFor(() => expect(calls('post')).toHaveLength(1));
  expect((within(dialog).getByRole('button', { name: 'Отмена' }) as HTMLButtonElement).disabled).toBe(true);
  await act(async () => pending.resolve()); await screen.findByText('Запись об обслуживании добавлена');
});
it('uses server pages, returns to first page after create and corrects empty last page', async () => {
  mock.maintenance.items = Array.from({ length: 21 }, (_, i) => ({ ...entry, id: `entry-${i}`, description: `Работа ${i}` }));
  openApp(); const history = await openHistory(); await within(history).findByText('Работа 0');
  await userEvent.click(within(history).getByTitle('2')); await within(history).findByText('Работа 20');
  expect(calls('get').at(-1)?.params).toEqual({ page: 2, pageSize: 20 });
  mock.maintenance.items = mock.maintenance.items.slice(0, 20);
  await userEvent.click(within(history).getByRole('button', { name: 'Обновить историю' })); await within(history).findByText('Работа 0');
  expect(calls('get').at(-1)?.params).toEqual({ page: 1, pageSize: 20 });
  mock.maintenance.items.push({ ...entry, id: 'last', description: 'Последняя' });
  await userEvent.click(within(history).getByRole('button', { name: 'Обновить историю' }));
  await waitFor(() => expect(within(history).getByTitle('2')).toBeTruthy()); await userEvent.click(within(history).getByTitle('2'));
  await within(history).findByText('Последняя'); await userEvent.click(within(history).getByRole('button', { name: 'Добавить запись об обслуживании' }));
  const dialog = await maintenanceDialog(); await fillForm(dialog, 'Новая работа');
  await userEvent.click(within(dialog).getByRole('button', { name: 'Сохранить' })); await within(history).findByText('Новая работа');
  expect(calls('get').at(-1)?.params.page).toBe(1);
});
it('keeps histories separate and aborts a late response when changing devices', async () => {
  mock.equipment.items.push({ ...testEquipment, id: 'second-device', name: 'Второй принтер' });
  mock.maintenance.items = [entry, { ...entry, id: 'second-record', equipmentId: 'second-device', description: 'Работы второго' }];
  const client = new QueryClient(); client.setQueryData(currentUserKey, testUser);
  const pending = deferred(); let oldSignal: AbortSignal | undefined;
  mock.maintenance.beforeRequest = async config => { if (config.url?.includes(testEquipment.id)) { oldSignal = config.signal as AbortSignal; await pending.promise; } };
  const wrapper = (id: string) => <ConfigProvider theme={{ token: { motion: false } }}><QueryClientProvider client={client}><EquipmentDetailsDrawer key={id} id={id} onClose={() => {}} /></QueryClientProvider></ConfigProvider>;
  const view = render(wrapper(testEquipment.id)); await screen.findByLabelText('Загрузка истории обслуживания');
  view.rerender(wrapper('second-device')); await screen.findByText('Работы второго'); expect(oldSignal?.aborted).toBe(true);
  await act(async () => pending.resolve()); expect(screen.queryByText(/<script>alert/)).toBeNull();
  expect(client.getQueryData(maintenanceKeys.list('second-device', { page: 1, pageSize: 20 }))).toMatchObject({ items: [{ equipmentId: 'second-device' }] });
});
it('clears maintenance cache and aborts a pending mutation on logout', async () => {
  mock.maintenance.items = [entry]; const { client } = openApp(); const dialog = await openForm(); await fillForm(dialog);
  const pending = deferred(); let signal: AbortSignal | undefined;
  mock.maintenance.beforeRequest = async config => { if (config.method === 'post') { signal = config.signal as AbortSignal; await pending.promise; } };
  await userEvent.click(within(dialog).getByRole('button', { name: 'Сохранить' })); await waitFor(() => expect(calls('post')).toHaveLength(1));
  // Logout can be initiated in another tab; use the existing cache cleanup path here while the modal is open.
  const { clearPrivateQueries } = await import('../../auth/hooks/useAuthMutations');
  await act(async () => { await clearPrivateQueries(client); mock.server.user = null; client.setQueryData(currentUserKey, null); });
  await screen.findByRole('heading', { name: 'Вход в систему' }); expect(signal?.aborted).toBe(true);
  await act(async () => pending.resolve());
  expect(client.getQueriesData({ queryKey: ['equipment'] })).toHaveLength(0); expect(screen.queryByText('Запись об обслуживании добавлена')).toBeNull();
});
it('unmounts old history on identity change', async () => {
  mock.maintenance.items = [entry]; const { client } = openApp(); await openHistory(); await screen.findByText('Добавил: Тестовый автор');
  await act(async () => { mock.server.user = { ...testUser, id: 'new-identity', roles: ['Teacher'] }; client.setQueryData(currentUserKey, mock.server.user); });
  await waitFor(() => expect(screen.queryByRole('region', { name: 'История обслуживания' })).toBeNull());
  const history = await openHistory(); await within(history).findByText('Добавил: Тестовый автор');
  expect(within(history).queryByRole('button', { name: 'Добавить запись об обслуживании' })).toBeNull();
});
it.each([401, 403])('handles history HTTP %i without a false logout on 403', async status => {
  mock.maintenance.error = httpError(status); const { client } = openApp(); await openHistory();
  if (status === 401) await screen.findByRole('heading', { name: 'Вход в систему' });
  else { await screen.findByText('Доступ запрещён. Недостаточно прав.'); expect(client.getQueryData(currentUserKey)).toEqual(testUser); }
});
it('rechecks must-change-password after the special 403', async () => {
  openApp(); await screen.findByText('Принтер 207');
  mock.server.user = { ...testUser, mustChangePassword: true }; mock.maintenance.error = httpError(403);
  (mock.maintenance.error as ReturnType<typeof httpError>).response!.data.code = 'password_change_required';
  await openHistory(); await screen.findByRole('heading', { name: 'Смените временный пароль' });
  expect(screen.queryByText('История обслуживания')).toBeNull();
});
it('explains maintenance delete conflict and keeps equipment', async () => {
  openApp(); await screen.findByText('Принтер 207'); await userEvent.click(screen.getByRole('button', { name: 'Удалить' }));
  const dialog = await screen.findByRole('dialog'); mock.equipment.error = httpError(409);
  (mock.equipment.error as ReturnType<typeof httpError>).response!.data.code = 'equipment_maintenance_exists';
  await userEvent.click(within(dialog).getByRole('button', { name: 'Удалить' }));
  await within(dialog).findByText('Нельзя удалить оборудование с историей обслуживания. Для списания установите статус “Выведено из эксплуатации”.');
  expect(mock.equipment.items).toHaveLength(1);
});
