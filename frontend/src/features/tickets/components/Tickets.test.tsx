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
import { clearPrivateQueries } from '../../auth/hooks/useAuthMutations';
import { httpError, testUser } from '../../../test/authServer';
import { mockTicketsServer } from '../../../test/ticketsServer';
import { testEquipment } from '../../../test/equipmentServer';
import { testClassroom } from '../../../test/classroomsServer';
import { ticketCategories } from '../types';

let mock: ReturnType<typeof mockTicketsServer>;
beforeEach(() => { mock = mockTicketsServer(); });
function openApp() {
  const client = new QueryClient({ defaultOptions: { queries: { retry: false }, mutations: { retry: 3 } } });
  const view = render(<ConfigProvider locale={ruRU} theme={{ token: { motion: false } }}><QueryClientProvider client={client}>
    <MemoryRouter initialEntries={['/tickets']}><AppRoutes /></MemoryRouter>
  </QueryClientProvider></ConfigProvider>);
  return { client, ...view };
}
function posts() { return mock.transport.mock.calls.map(([config]) => config).filter(config => config.url === '/tickets' && config.method === 'post'); }
function deferred() { let resolve!: () => void; const promise = new Promise<void>(done => { resolve = done; }); return { promise, resolve }; }
async function select(label: string, text: string | RegExp) {
  await userEvent.click(screen.getByRole('combobox', { name: label }));
  await userEvent.click(await screen.findByText(text, { selector: '.ant-select-item-option-content' }));
}
async function fill(title = ' Не работает принтер ', description = ' Описание\nПроверка <b>text</b> ') {
  fireEvent.change(await screen.findByLabelText('Название'), { target: { value: title } });
  fireEvent.change(screen.getByLabelText('Описание проблемы'), { target: { value: description } });
  await select('Категория', 'Принтеры и сканеры');
}
async function submit() { await userEvent.click(screen.getByRole('button', { name: 'Отправить заявку' })); }

it.each([['Teacher'], ['Teacher', 'Manager'], ['Admin', 'Teacher']])('shows creation for roles %j', async (...roles) => {
  mock.server.user = { ...testUser, roles }; openApp();
  await screen.findByRole('heading', { name: 'Создать заявку' });
  expect(screen.getByLabelText('Название')).toBeTruthy(); expect(screen.getByLabelText('Описание проблемы')).toBeTruthy();
  expect(screen.getByRole('combobox', { name: 'Кабинет' })).toBeTruthy(); expect(screen.getByRole('combobox', { name: 'Оборудование' })).toBeTruthy();
  for (const label of ['Автор', 'Номер', 'Статус', 'Приоритет', 'Исполнитель', 'Вложения']) expect(screen.queryByLabelText(label)).toBeNull();
  expect(screen.queryByText('У вас пока нет заявок')).toBeNull();
});
it.each([['Manager']])('shows an honest information state for roles %j', async (...roles) => {
  mock.server.user = { ...testUser, roles }; openApp(); await screen.findByText(/Доступ к заявкам не предоставлен/);
  expect(screen.queryByRole('button', { name: 'Отправить заявку' })).toBeNull();
  expect(mock.transport.mock.calls.filter(([config]) => ['/equipment', '/classrooms', '/tickets'].includes(config.url ?? ''))).toHaveLength(0);
});
it('redirects anonymous users and prioritizes the existing required-password-change screen', async () => {
  mock.server.user = null; const view = openApp(); await screen.findByRole('heading', { name: 'Вход в систему' }); view.unmount();
  mock.server.user = { ...testUser, mustChangePassword: true }; openApp(); await screen.findByRole('heading', { name: 'Смените временный пароль' });
  expect(screen.queryByRole('button', { name: 'Отправить заявку' })).toBeNull();
});
it('validates required fields, whitespace, maximum length and controls and provides exactly seven categories', async () => {
  openApp(); await screen.findByLabelText('Название'); await submit();
  await screen.findByText('Укажите название проблемы'); await screen.findByText('Опишите проблему'); await screen.findByText('Выберите категорию', { selector: '.ant-form-item-explain-error' });
  await fill('   ', ' \n '); await submit(); await screen.findByText('Укажите название проблемы'); await screen.findByText('Опишите проблему');
  fireEvent.change(screen.getByLabelText('Название'), { target: { value: 'я'.repeat(201) } });
  fireEvent.change(screen.getByLabelText('Описание проблемы'), { target: { value: 'я'.repeat(4001) } });
  await submit(); await screen.findByText('Не более 200 символов'); await screen.findByText('Не более 4000 символов');
  fireEvent.change(screen.getByLabelText('Название'), { target: { value: 'bad\u0001' } });
  fireEvent.change(screen.getByLabelText('Описание проблемы'), { target: { value: 'bad\u0001' } });
  await submit(); await waitFor(() => expect(screen.getAllByText('Недопустимые управляющие символы')).toHaveLength(2));
  await userEvent.click(screen.getByRole('combobox', { name: 'Категория' }));
  for (const label of Object.values(ticketCategories)) expect(screen.getByText(label, { selector: '.ant-select-item-option-content' })).toBeTruthy();
  expect(posts()).toHaveLength(0);
});
it('creates without optional links, displays the actual server response as plain text and starts a fresh form', async () => {
  const { client } = openApp(); await fill(); await submit();
  const confirmation = await screen.findByRole('region', { name: 'Подтверждение создания заявки' });
  await within(confirmation).findByText('Заявка IT-000847 успешно создана. Статус: Новая');
  expect(within(confirmation).getByText('Обычный')).toBeTruthy();
  expect(within(confirmation).getByText('Описание Проверка <b>text</b>').textContent).toBe('Описание\nПроверка <b>text</b>');
  expect(confirmation.querySelector('b')).toBeNull(); expect(within(confirmation).getByRole('link', { name: 'Открыть заявку' })).toBeTruthy();
  expect(JSON.parse(posts()[0].data)).toEqual({ title: 'Не работает принтер', description: 'Описание\nПроверка <b>text</b>', category: 'PrintersScanners', classroomId: null, equipmentId: null });
  expect(mock.server.csrfCalls).toBe(1); expect(posts()[0].headers?.['X-CSRF-TOKEN']).toBe('user-csrf');
  expect(client.getQueriesData({ queryKey: ['tickets', 'list'] })).toHaveLength(1);
  expect(client.getMutationCache().getAll().every(mutation => mutation.state.data === undefined)).toBe(true);
  await userEvent.click(within(confirmation).getByRole('button', { name: 'Создать ещё заявку' }));
  expect((await screen.findByLabelText('Название') as HTMLInputElement).value).toBe('');
  expect((screen.getByLabelText('Описание проблемы') as HTMLTextAreaElement).value).toBe('');
});
it('selects existing IDs independently, shows server labels and never mutates either registry', async () => {
  mock.classrooms.items.push({ ...testClassroom, id: 'different-room', number: '207', name: null });
  openApp(); await fill(); await select('Кабинет', '207'); await select('Оборудование', /Принтер 207 · P3150dn · 192.168.10.103/);
  const registryCalls = mock.transport.mock.calls.filter(([config]) => ['/classrooms', '/equipment'].includes(config.url ?? '')).length;
  await submit(); const confirmation = await screen.findByRole('region', { name: 'Подтверждение создания заявки' });
  expect(within(confirmation).getByText('207')).toBeTruthy(); expect(within(confirmation).getByText('Принтер 207')).toBeTruthy();
  expect(JSON.parse(posts()[0].data)).toMatchObject({ classroomId: 'different-room', equipmentId: testEquipment.id });
  expect(mock.transport.mock.calls.filter(([config]) => ['/classrooms', '/equipment'].includes(config.url ?? ''))).toHaveLength(registryCalls);
  expect(mock.equipment.items[0].classroomId).toBe(testClassroom.id);
  expect(mock.equipment.items[0].updatedAt).toBeNull();
});
it('clears optional selectors and sends null instead of free text', async () => {
  openApp(); await fill(); await select('Кабинет', /101А — Информатика/); await select('Оборудование', /Принтер 207 · P3150dn/);
  for (const name of ['Кабинет', 'Оборудование']) {
    const selector = screen.getByRole('combobox', { name }).closest('.ant-select')!;
    await userEvent.click(selector.querySelector('.ant-select-clear')!);
  }
  await submit(); await screen.findByRole('region', { name: 'Подтверждение создания заявки' });
  expect(JSON.parse(posts()[0].data)).toMatchObject({ classroomId: null, equipmentId: null });
});
it.each([400, 403, 409, 429, 500, undefined])('preserves draft and never retries after %s', async status => {
  openApp(); await fill(); mock.tickets.error = status ? httpError(status) : new AxiosError('Network Error');
  if (status === 400) (mock.tickets.error as ReturnType<typeof httpError>).response!.data.errors = { Title: ['Уточните название'] };
  await submit(); await screen.findByRole('alert');
  if (status === 400) await screen.findByText('Уточните название');
  if (status === undefined || status === 500) await screen.findByText(/Возможно, обращение сохранилось/);
  expect((screen.getByLabelText('Название') as HTMLInputElement).value).toBe(' Не работает принтер ');
  expect((screen.getByLabelText('Описание проблемы') as HTMLTextAreaElement).value).toContain('Описание');
  expect(posts()).toHaveLength(1); expect(screen.queryByRole('region', { name: 'Подтверждение создания заявки' })).toBeNull();
});
it('fetches fresh CSRF again only for an explicit manual retry', async () => {
  openApp(); await fill(); mock.tickets.error = httpError(400, 'Недействительный CSRF-токен. Обновите токен и повторите запрос.');
  await submit(); await screen.findByText(/При следующей отправке будет получен новый токен/);
  mock.tickets.error = null; await submit(); await screen.findByRole('region', { name: 'Подтверждение создания заявки' });
  expect(mock.server.csrfCalls).toBe(2); expect(posts()).toHaveLength(2);
});
it('does not display success for a 200 response', async () => {
  mock.tickets.status = 200; openApp(); await fill(); await submit(); await screen.findByText(/Не удалось подтвердить создание заявки/);
  expect(screen.queryByRole('region', { name: 'Подтверждение создания заявки' })).toBeNull();
});
it('blocks synchronous double submit while pending', async () => {
  const pending = deferred(); mock.tickets.beforeRequest = () => pending.promise;
  openApp(); await fill(); const button = screen.getByRole('button', { name: 'Отправить заявку' });
  fireEvent.click(button); fireEvent.click(button); await waitFor(() => expect(posts()).toHaveLength(1));
  expect((screen.getByLabelText('Название') as HTMLInputElement).disabled).toBe(true);
  await act(async () => pending.resolve()); await screen.findByRole('region', { name: 'Подтверждение создания заявки' });
});
it('handles 401 by clearing private queries and returning to login', async () => {
  mock.tickets.error = httpError(401); const { client } = openApp(); await fill(); await submit();
  await screen.findByRole('heading', { name: 'Вход в систему' }); expect(client.getQueryData(currentUserKey)).toBeNull();
  expect(client.getQueriesData({ queryKey: ['equipment'] })).toHaveLength(0); expect(client.getQueriesData({ queryKey: ['classrooms'] })).toHaveLength(0);
});
it('rechecks the existing must-change-password flow after special 403', async () => {
  openApp(); await fill(); mock.server.user = { ...testUser, mustChangePassword: true }; mock.tickets.error = httpError(403);
  (mock.tickets.error as ReturnType<typeof httpError>).response!.data.code = 'password_change_required';
  await submit(); await screen.findByRole('heading', { name: 'Смените временный пароль' });
});
it('clears confirmation after real logout and does not restore it after another login', async () => {
  const { client } = openApp(); await fill(); await submit(); await screen.findByRole('region', { name: 'Подтверждение создания заявки' });
  await userEvent.click(screen.getByRole('button', { name: 'Меню пользователя' })); await userEvent.click(await screen.findByRole('menuitem', { name: 'Выйти' }));
  await screen.findByRole('heading', { name: 'Вход в систему' });
  await act(async () => { mock.server.user = { ...testUser, id: 'new-user' }; client.setQueryData(currentUserKey, mock.server.user); });
  await screen.findByRole('heading', { name: 'Создать заявку' }); expect(screen.queryByText(/IT-000847/)).toBeNull();
});
it.each(['logout', 'identity', 'unmount'])('aborts and suppresses a late POST after %s', async kind => {
  const pending = deferred(); let signal: AbortSignal | undefined;
  mock.tickets.beforeRequest = config => { signal = config.signal as AbortSignal; return pending.promise; };
  const view = openApp(); await fill(); await submit(); await waitFor(() => expect(posts()).toHaveLength(1));
  if (kind === 'unmount') view.unmount();
  else await act(async () => {
    await clearPrivateQueries(view.client);
    mock.server.user = kind === 'logout' ? null : { ...testUser, id: 'other-teacher' };
    view.client.setQueryData(currentUserKey, mock.server.user);
  });
  await waitFor(() => expect(signal?.aborted).toBe(true)); await act(async () => pending.resolve());
  expect(screen.queryByRole('region', { name: 'Подтверждение создания заявки' })).toBeNull();
  expect(screen.queryByText(/IT-000847/)).toBeNull();
});
it('uses bounded equipment and classroom lookup pages, retaining selections across page changes', async () => {
  mock.equipment.items = Array.from({ length: 21 }, (_, i) => ({ ...testEquipment, id: `device-${i}`, name: `Устройство ${i}` }));
  mock.classrooms.items = Array.from({ length: 21 }, (_, i) => ({ ...testClassroom, id: `room-${i}`, number: `Кабинет ${i}` }));
  openApp(); await fill();
  for (const [name, last] of [['Кабинет', /Кабинет 20 —/], ['Оборудование', /Устройство 20 ·/]] as const) {
    await userEvent.click(screen.getByRole('combobox', { name })); await userEvent.click(await screen.findByRole('button', { name: 'Далее' }));
    await userEvent.click(await screen.findByText(last, { selector: '.ant-select-item-option-content' }));
  }
  const lookupCalls = mock.transport.mock.calls.map(([config]) => config).filter(config => ['/equipment', '/classrooms'].includes(config.url ?? ''));
  expect(lookupCalls.every(config => config.params.pageSize === 20)).toBe(true);
  expect(lookupCalls.filter(config => config.params.page === 2)).toHaveLength(2);
  await submit(); await screen.findByRole('region', { name: 'Подтверждение создания заявки' });
  expect(JSON.parse(posts()[0].data)).toMatchObject({ classroomId: 'room-20', equipmentId: 'device-20' });
});
it('debounces both lookup searches, aborts stale GETs and never replaces results with an old response', async () => {
  const pending = deferred(); const signals: AbortSignal[] = [];
  mock.equipment.beforeRequest = async config => { if (config.params?.search === 'старый') { signals.push(config.signal as AbortSignal); await pending.promise; } };
  mock.classrooms.beforeRequest = async config => { if (config.params?.search === 'старый') { signals.push(config.signal as AbortSignal); await pending.promise; } };
  openApp(); await screen.findByLabelText('Название');
  for (const [name, term] of [['Кабинет', '101А'], ['Оборудование', '192.168.10.103']]) {
    const input = screen.getByRole('combobox', { name }); await userEvent.click(input);
    fireEvent.change(input, { target: { value: 'старый' } });
    await waitFor(() => expect(signals.length).toBe(name === 'Кабинет' ? 1 : 2));
    fireEvent.change(input, { target: { value: term } });
    await waitFor(() => expect(signals.at(-1)?.aborted).toBe(true));
    await screen.findByText(name === 'Кабинет' ? /101А — Информатика/ : /Принтер 207 · P3150dn/, { selector: '.ant-select-item-option-content' });
    await userEvent.click(screen.getByLabelText('Название'));
  }
  await act(async () => pending.resolve());
  expect(signals.every(signal => signal.aborted)).toBe(true);
  for (const path of ['/equipment', '/classrooms']) {
    const calls = mock.transport.mock.calls.map(([config]) => config).filter(config => config.url === path);
    expect(calls.some(config => config.params.search === (path === '/equipment' ? '192.168.10.103' : '101А'))).toBe(true);
    expect(calls.at(-1)?.params.page).toBe(1);
  }
});
