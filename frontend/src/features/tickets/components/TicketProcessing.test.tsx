import { act, fireEvent, render, screen, waitFor } from '@testing-library/react';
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
import { mockTicketsServer, testTicket } from '../../../test/ticketsServer';

let mock: ReturnType<typeof mockTicketsServer>;
beforeEach(() => { mock = mockTicketsServer(); mock.tickets.items = [{ ...testTicket }]; });
function openApp(path = '/tickets') {
  const client = new QueryClient({ defaultOptions: { queries: { retry: false }, mutations: { retry: 3 } } });
  const view = render(<ConfigProvider locale={ruRU} theme={{ token: { motion: false } }}><QueryClientProvider client={client}>
    <MemoryRouter initialEntries={[path]}><AppRoutes /></MemoryRouter></QueryClientProvider></ConfigProvider>);
  return { client, ...view };
}
function requests(method: string) { return mock.transport.mock.calls.map(([config]) => config).filter(config => config.url?.startsWith('/tickets') && config.method === method); }
function deferred() { let resolve!: () => void; const promise = new Promise<void>(done => { resolve = done; }); return { promise, resolve }; }
async function select(label: string, text: string) { await userEvent.click(screen.getByRole('combobox', { name: label })); await userEvent.click(await screen.findByText(text, { selector: '.ant-select-item-option-content' })); }
async function details() { await screen.findByText('Проверка <script>text</script> Вторая строка'); }

it.each([['Teacher'], ['Teacher', 'Manager']])('Teacher roles %j see own list, detail and creation without processing', async (...roles) => {
  mock.server.user = { ...testUser, roles }; mock.tickets.items.push({ ...testTicket, id: 'foreign', number: 'IT-999999', author: { id: 'other', displayName: 'Другой автор' } });
  openApp(); await screen.findByRole('heading', { name: 'Мои заявки' }); await screen.findByRole('link', { name: testTicket.number });
  expect(screen.queryByText('IT-999999')).toBeNull(); expect(screen.getByRole('heading', { name: 'Создать заявку' })).toBeTruthy();
  await userEvent.click(screen.getByRole('link', { name: testTicket.number })); await details();
  expect(screen.queryByText('Обработка заявки')).toBeNull(); expect(screen.queryByRole('combobox', { name: 'Новый исполнитель' })).toBeNull();
  expect(requests('get').some(c => c.url === '/tickets/assignees')).toBe(false);
});
it.each([['Admin'], ['Admin', 'Teacher']])('Admin roles %j have all tickets and allowed actions', async (...roles) => {
  mock.server.user = { ...testUser, roles }; mock.tickets.items.push({ ...testTicket, id: 'foreign', number: 'IT-999999', author: { id: 'other', displayName: 'Другой автор' } });
  openApp(); await screen.findByRole('heading', { name: 'Все заявки' }); await screen.findByText('IT-999999');
  expect(!!screen.queryByRole('heading', { name: 'Создать заявку' })).toBe(roles.includes('Teacher'));
  await userEvent.click(screen.getByRole('link', { name: testTicket.number })); await details(); await screen.findByText('Обработка заявки');
  expect(screen.getByRole('button', { name: 'Сохранить статус' })).toBeTruthy();
});
it('Manager-only has a restricted state without requesting tickets or claiming an empty list', async () => {
  mock.server.user = { ...testUser, roles: ['Manager'] }; openApp(); await screen.findByText(/Доступ к заявкам не предоставлен/);
  expect(requests('get')).toHaveLength(0); expect(screen.queryByText('Заявок пока нет.')).toBeNull();
});
it('supports direct detail navigation, plain descriptions, local dates, equipment and back to list', async () => {
  mock.tickets.items[0].equipmentName = 'Принтер кабинета'; mock.tickets.items[0].classroomNumber = '101';
  const view = openApp('/tickets/ticket-42'); await details(); expect(view.container.querySelector('script')).toBeNull();
  expect(screen.getByText('Принтер кабинета')).toBeTruthy(); expect(screen.getByText('101')).toBeTruthy();
  expect(screen.getByText(new Date(testTicket.createdAt).toLocaleString('ru-RU'))).toBeTruthy();
  await userEvent.click(screen.getByRole('link', { name: 'К списку заявок' })); await screen.findByRole('link', { name: testTicket.number });
});
it('server filters combine, reset preserves size, pagination and totals use the query key', async () => {
  mock.tickets.items = Array.from({ length: 21 }, (_, index) => ({ ...testTicket, id: `ticket-${index}`, number: `IT-${index}`, title: `Заявка ${index}` }));
  openApp(); await screen.findByRole('link', { name: 'IT-0' }); await userEvent.click(screen.getByTitle('2')); await screen.findByRole('link', { name: 'IT-20' });
  expect(requests('get').filter(c => c.url === '/tickets').at(-1)?.params).toMatchObject({ page: 2, pageSize: 20 });
  await select('Фильтр статуса', 'Новая'); await select('Фильтр категории', 'Принтеры и сканеры');
  await waitFor(() => expect(requests('get').filter(c => c.url === '/tickets').at(-1)?.params).toMatchObject({ status: 'New', category: 'PrintersScanners', page: 1 }));
  fireEvent.change(screen.getByRole('textbox', { name: 'Поиск заявок' }), { target: { value: 'нет совпадений' } });
  await screen.findByText(/По заданным условиям заявки не найдены/); await userEvent.click(screen.getByRole('button', { name: 'Сбросить фильтры' }));
  await screen.findByRole('link', { name: 'IT-0' }); expect(requests('get').filter(c => c.url === '/tickets').at(-1)?.params).toEqual({ page: 1, pageSize: 20 });
});
it('debounces search, aborts old GET and never shows its late response', async () => {
  const pending = deferred(); let signal: AbortSignal | undefined;
  mock.tickets.beforeRead = async config => { if (config.params?.search === 'старый') { signal = config.signal as AbortSignal; await pending.promise; } };
  openApp(); await screen.findByRole('link', { name: testTicket.number }); const input = screen.getByRole('textbox', { name: 'Поиск заявок' });
  fireEvent.change(input, { target: { value: 'ста' } }); fireEvent.change(input, { target: { value: 'старый' } });
  await waitFor(() => expect(signal).toBeTruthy()); expect(requests('get').some(c => c.params?.search === 'ста')).toBe(false);
  fireEvent.change(input, { target: { value: 'ошибкой' } }); await waitFor(() => expect(signal?.aborted).toBe(true)); await screen.findByRole('link', { name: testTicket.number });
  await act(async () => pending.resolve()); expect(screen.getByRole('link', { name: testTicket.number })).toBeTruthy();
});
it('loading, empty and retry states are distinct and ordinary 403 preserves identity', async () => {
  const pending = deferred(); mock.tickets.beforeRead = () => pending.promise; const view = openApp(); await screen.findByText('Загружаем заявки…');
  mock.tickets.items = []; await act(async () => pending.resolve()); await screen.findByText('Заявок пока нет.');
  mock.tickets.readError = httpError(403); await userEvent.click(screen.getByRole('button', { name: 'Обновить список' })); await screen.findByText('Доступ к заявкам не предоставлен.');
  expect(view.client.getQueryData(currentUserKey)).toEqual(mock.server.user); mock.tickets.readError = null;
  await userEvent.click(screen.getByRole('button', { name: 'Повторить' })); await screen.findByText('Заявок пока нет.');
});
it.each([401,403,404,500])('detail handles %s safely', async status => {
  mock.tickets.readError = httpError(status); const view = openApp('/tickets/ticket-42');
  if (status === 401) { await screen.findByRole('heading', { name: 'Вход в систему' }); expect(view.client.getQueriesData({ queryKey: ['tickets'] })).toHaveLength(0); }
  else { await screen.findByText(status === 403 ? 'Доступ к заявкам не предоставлен.' : status === 404 ? 'Заявка не найдена или недоступна.' : 'Не удалось загрузить данные. Повторите запрос.'); expect(screen.queryByText(testTicket.description)).toBeNull(); }
});
it('Admin saves all three operations with current versions and fresh CSRF, then clears the assignee', async () => {
  openApp('/tickets/ticket-42'); await details(); await select('Новый статус', 'В работе');
  await userEvent.click(screen.getByRole('button', { name: 'Сохранить статус' })); await screen.findByText('Изменение сохранено');
  await waitFor(() => expect(mock.tickets.items[0].version).toBe(43)); await screen.findByRole('combobox', { name: 'Новый приоритет' });
  await select('Новый приоритет', 'Критический'); await userEvent.click(screen.getByRole('button', { name: 'Сохранить приоритет' }));
  await waitFor(() => expect(mock.tickets.items[0].version).toBe(44));
  await select('Новый исполнитель', 'Второй администратор'); await userEvent.click(screen.getByRole('button', { name: 'Сохранить исполнителя' }));
  await waitFor(() => expect(mock.tickets.items[0].version).toBe(45)); await screen.findByText('Второй администратор', { selector: '.ant-descriptions-item-content' });
  const picker = screen.getByRole('combobox', { name: 'Новый исполнитель' }).closest('.ant-select')!; await userEvent.click(picker.querySelector('.ant-select-clear')!);
  await userEvent.click(screen.getByRole('button', { name: 'Сохранить исполнителя' })); await waitFor(() => expect(mock.tickets.items[0].assignee).toBeNull());
  expect(requests('put').map(c => JSON.parse(c.data).version)).toEqual([42,43,44,45]); expect(mock.server.csrfCalls).toBe(4);
  expect(requests('put').every(c => c.headers?.['X-CSRF-TOKEN'] === 'user-csrf')).toBe(true);
});
it('409 preserves the stale selection, disables saving and refreshes only after explicit choice', async () => {
  openApp('/tickets/ticket-42'); await details(); await select('Новый статус', 'В работе'); const getCount = requests('get').length;
  mock.tickets.items[0].version++; mock.tickets.items[0].status = 'Waiting'; await userEvent.click(screen.getByRole('button', { name: 'Сохранить статус' }));
  await screen.findByText(/Заявка уже была изменена или исполнитель/); expect(requests('put')).toHaveLength(1); expect(requests('get')).toHaveLength(getCount);
  expect((screen.getByRole('button', { name: 'Сохранить статус' }) as HTMLButtonElement).disabled).toBe(true);
  await userEvent.click(screen.getAllByRole('button', { name: 'Обновить данные' })[0]);
  await waitFor(() => expect(screen.queryByText(/Заявка уже была изменена или исполнитель/)).toBeNull()); expect(mock.tickets.items[0].status).toBe('Waiting');
});
it.each([400,403,404,500,undefined])('update %s never retries or reports success and handles uncertainty', async status => {
  openApp('/tickets/ticket-42'); await details(); mock.tickets.updateError = status ? httpError(status) : new AxiosError('Network Error');
  await userEvent.click(screen.getByRole('button', { name: 'Сохранить приоритет' }));
  await screen.findByRole('alert'); if (status === undefined || status === 500) await screen.findByText(/Результат неизвестен/);
  expect(requests('put')).toHaveLength(1); expect(screen.queryByText('Изменение сохранено')).toBeNull();
});
it('blocks double submit and does not PUT when CSRF fails', async () => {
  const pending = deferred(); mock.tickets.beforeUpdate = () => pending.promise; openApp('/tickets/ticket-42'); await details();
  const button = screen.getByRole('button', { name: 'Сохранить статус' }); fireEvent.click(button); fireEvent.click(button);
  await waitFor(() => expect(requests('put')).toHaveLength(1)); expect((button as HTMLButtonElement).disabled).toBe(true);
  await act(async () => pending.resolve()); await waitFor(() => expect((screen.getByRole('button', { name: 'Сохранить статус' }) as HTMLButtonElement).disabled).toBe(false));
  mock.server.csrfError = httpError(400); await userEvent.click(screen.getByRole('button', { name: 'Сохранить приоритет' })); await screen.findByText(/Сервер отклонил данные/); expect(requests('put')).toHaveLength(1);
});
it.each(['identity','unmount','logout'])('suppresses late mutation data after %s', async kind => {
  const pending = deferred(); let signal: AbortSignal | undefined;
  mock.tickets.beforeUpdate = config => { signal = config.signal as AbortSignal; return pending.promise; };
  const view = openApp('/tickets/ticket-42'); await details(); await userEvent.click(screen.getByRole('button', { name: 'Сохранить статус' })); await waitFor(() => expect(requests('put')).toHaveLength(1));
  if (kind === 'unmount') view.unmount(); else await act(async () => { await clearPrivateQueries(view.client); mock.server.user = kind === 'logout' ? null : { ...testUser, id: 'new-teacher', roles: ['Teacher'] }; view.client.setQueryData(currentUserKey, mock.server.user); });
  await waitFor(() => expect(signal?.aborted).toBe(true)); await act(async () => pending.resolve()); expect(screen.queryByText('Изменение сохранено')).toBeNull();
  expect(view.client.getMutationCache().getAll().every(mutation => mutation.state.data === undefined)).toBe(true);
});
it('aborts detail GET and hides old private data on identity change', async () => {
  const pending = deferred(); let signal: AbortSignal | undefined;
  mock.tickets.beforeRead = config => { if (config.url === '/tickets/ticket-42') { signal = config.signal as AbortSignal; return pending.promise; } return Promise.resolve(); };
  const view = openApp('/tickets/ticket-42'); await waitFor(() => expect(signal).toBeTruthy());
  await act(async () => { await clearPrivateQueries(view.client); mock.server.user = { ...testUser, id: 'another', roles: ['Manager'] }; view.client.setQueryData(currentUserKey, mock.server.user); });
  await waitFor(() => expect(signal?.aborted).toBe(true)); await act(async () => pending.resolve()); await screen.findByText(/Доступ к заявкам не предоставлен/); expect(screen.queryByText(testTicket.title)).toBeNull();
});
it('special password-change 403 reuses current-user flow', async () => {
  openApp('/tickets/ticket-42'); await details(); mock.server.user = { ...testUser, mustChangePassword: true }; const error = httpError(403); error.response!.data.code = 'password_change_required'; mock.tickets.updateError = error;
  await userEvent.click(screen.getByRole('button', { name: 'Сохранить статус' })); await screen.findByRole('heading', { name: 'Смените временный пароль' });
});

it.each(['/tickets', '/tickets/ticket-42'])('isolates cached data across identity change without relying on logout at %s', async path => {
  const view = openApp(path);
  await screen.findByText(testTicket.title, { exact: true });
  const pending = deferred(); mock.tickets.beforeRead = () => pending.promise;
  await act(async () => {
    mock.server.user = { ...testUser, id: 'new-identity', displayName: 'Новый преподаватель', roles: ['Teacher'] };
    view.client.setQueryData(currentUserKey, mock.server.user);
  });
  await waitFor(() => expect(screen.getByRole('button', { name: 'Меню пользователя' }).textContent).toContain('Новый преподаватель'));
  expect(screen.queryByText(testTicket.title, { exact: true })).toBeNull();
  expect(screen.queryByText(testTicket.description)).toBeNull();
  await act(async () => pending.resolve());
  await screen.findByText(path === '/tickets' ? 'Заявок пока нет.' : 'Заявка не найдена или недоступна.');
});
