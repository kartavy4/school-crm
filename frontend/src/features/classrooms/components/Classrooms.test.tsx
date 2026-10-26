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
import { classroomKeys } from '../hooks/useClassrooms';
import { httpError, testUser } from '../../../test/authServer';
import { mockClassroomsServer, testClassroom } from '../../../test/classroomsServer';

let mock: ReturnType<typeof mockClassroomsServer>;
beforeEach(() => { mock = mockClassroomsServer(); });
function Navigation() {
  const navigate = useNavigate();
  return <button onClick={() => navigate('/tickets')}>Тестовый переход</button>;
}
function openApp() {
  const client = new QueryClient({ defaultOptions: { queries: { retry: false }, mutations: { retry: 3 } } });
  const view = render(<ConfigProvider locale={ruRU} theme={{ token: { motion: false } }}><QueryClientProvider client={client}>
    <MemoryRouter initialEntries={['/classrooms']}><AppRoutes /><Navigation /></MemoryRouter>
  </QueryClientProvider></ConfigProvider>);
  return { client, ...view };
}
function row() { return screen.findByRole('row', { name: /101А/ }); }
async function createForm() {
  await userEvent.click(await screen.findByRole('button', { name: 'Добавить кабинет' }));
  return screen.findByRole('dialog');
}
async function editForm() {
  await userEvent.click(within(await row()).getByRole('button', { name: 'Редактировать' }));
  const dialog = await screen.findByRole('dialog');
  await within(dialog).findByLabelText('Номер кабинета');
  return dialog;
}
function writes() { return mock.transport.mock.calls.map(([config]) => config).filter(config => config.method !== 'get' && config.url?.startsWith('/classrooms')); }
function deferred() {
  let resolve!: () => void;
  const promise = new Promise<void>(done => { resolve = done; });
  return { promise, resolve };
}

it.each([['Admin'], ['Admin', 'Teacher']])('allows Admin %j to manage classrooms', async (...roles) => {
  mock.server.user = { ...testUser, roles };
  openApp();
  await row();
  expect(screen.getByRole('button', { name: 'Добавить кабинет' })).toBeTruthy();
  expect(screen.getByRole('button', { name: 'Редактировать' })).toBeTruthy();
});

it.each([['Teacher'], ['Manager'], ['Teacher', 'Manager']])('provides read-only access for %j', async (...roles) => {
  mock.server.user = { ...testUser, roles };
  openApp();
  await row();
  expect(screen.queryByRole('button', { name: 'Добавить кабинет' })).toBeNull();
  expect(screen.queryByRole('button', { name: 'Редактировать' })).toBeNull();
  await userEvent.click(screen.getByRole('button', { name: 'Сведения' }));
  const detail = await screen.findByRole('dialog');
  expect(await within(detail).findByText(/<b>Обычный текст<\/b>/)).toBeTruthy();
  expect(detail.querySelector('b')).toBeNull();
});

it('preserves anonymous and required-password route guards', async () => {
  mock.server.user = null;
  const first = openApp();
  await screen.findByRole('heading', { name: 'Вход в систему' });
  first.unmount();
  mock.server.user = { ...testUser, mustChangePassword: true };
  openApp();
  await screen.findByRole('heading', { name: 'Смените временный пароль' });
  expect(mock.transport.mock.calls.some(([config]) => config.url === '/classrooms')).toBe(false);
});

it('shows loading, empty and no-results states', async () => {
  const pending = deferred();
  mock.classrooms.items = [];
  mock.classrooms.beforeRequest = () => pending.promise;
  openApp();
  await screen.findByText('Загружаем кабинеты…');
  await act(async () => pending.resolve());
  await screen.findByText('Кабинетов пока нет');
  await userEvent.type(screen.getByLabelText('Поиск кабинетов'), 'missing');
  await screen.findByText('Кабинеты не найдены');
});

it('retries a network failure without losing the session', async () => {
  mock.classrooms.error = new AxiosError('Network Error');
  const { client } = openApp();
  await screen.findByText(/Не удалось загрузить кабинеты/);
  expect(client.getQueryData(currentUserKey)).toEqual(testUser);
  mock.classrooms.error = null;
  await userEvent.click(screen.getByRole('button', { name: 'Повторить' }));
  await row();
});

it('uses server pagination, page sizes and debounced search with page reset', async () => {
  mock.classrooms.items = Array.from({ length: 45 }, (_, i) => ({ ...testClassroom, id: `room-${i}`, number: `К-${i}`, name: `Кабинет ${i}` }));
  openApp();
  await screen.findByText('Кабинет 0');
  await userEvent.click(screen.getByTitle('2'));
  await screen.findByText('Кабинет 20');
  expect(mock.transport.mock.lastCall![0].params).toMatchObject({ page: 2, pageSize: 20 });
  await userEvent.type(screen.getByLabelText('Поиск кабинетов'), 'К-1');
  await waitFor(() => expect(mock.transport.mock.lastCall![0].params).toMatchObject({ page: 1, search: 'К-1' }));
  await userEvent.clear(screen.getByLabelText('Поиск кабинетов'));
  await screen.findByText('Кабинет 0');
  await userEvent.click(screen.getByLabelText('размер страницы'));
  await userEvent.click(screen.getByText('100 / стр.', { selector: '.ant-select-item-option-content' }));
  await waitFor(() => expect(mock.transport.mock.lastCall![0].params).toMatchObject({ page: 1, pageSize: 100 }));
});

it('cancels obsolete GET and ignores a late search response', async () => {
  const pending = deferred();
  let signal: AbortSignal | undefined;
  mock.classrooms.beforeRequest = async config => {
    if (config.params?.search === 'old') { signal = config.signal as AbortSignal; await pending.promise; }
  };
  openApp();
  await row();
  const input = screen.getByLabelText('Поиск кабинетов');
  await userEvent.type(input, 'old');
  await waitFor(() => expect(signal).toBeTruthy());
  await userEvent.clear(input);
  await userEvent.type(input, '101');
  await row();
  expect(signal?.aborted).toBe(true);
  await act(async () => pending.resolve());
  expect(await row()).toBeTruthy();
});

it('validates required number and fractional floor, trims payload and refreshes after create', async () => {
  openApp();
  const dialog = await createForm();
  await userEvent.click(within(dialog).getByRole('button', { name: 'Сохранить' }));
  await within(dialog).findByText('Введите номер кабинета');
  expect(writes()).toHaveLength(0);
  await userEvent.type(within(dialog).getByLabelText('Номер кабинета'), ' 0101 ');
  await userEvent.type(within(dialog).getByLabelText('Название'), ' Лаборатория ');
  await userEvent.type(within(dialog).getByLabelText('Этаж'), '-1.5');
  await userEvent.click(within(dialog).getByRole('button', { name: 'Сохранить' }));
  await within(dialog).findByText(/Укажите целый этаж/);
  expect(writes()).toHaveLength(0);
  await userEvent.clear(within(dialog).getByLabelText('Этаж'));
  await userEvent.type(within(dialog).getByLabelText('Этаж'), '-1');
  await userEvent.click(within(dialog).getByRole('button', { name: 'Сохранить' }));
  await screen.findByText('Кабинет сохранён');
  await screen.findByText('0101', { selector: 'td' });
  expect(JSON.parse(writes()[0].data)).toEqual({ number: '0101', name: 'Лаборатория', floor: -1, description: null });
  expect(writes()[0].headers?.['X-CSRF-TOKEN']).toBe('user-csrf');
  expect(mock.server.csrfCalls).toBe(1);
});

it('validates the shared string limits before sending', async () => {
  openApp();
  const dialog = await createForm();
  await userEvent.type(within(dialog).getByLabelText('Номер кабинета'), 'x'.repeat(33));
  await userEvent.type(within(dialog).getByLabelText('Название'), 'x'.repeat(201));
  // A single input event represents pasting a long description.
  const description = within(dialog).getByLabelText('Описание');
  fireEvent.change(description, { target: { value: 'x'.repeat(2001) } });
  await userEvent.click(within(dialog).getByRole('button', { name: 'Сохранить' }));
  await within(dialog).findByText(/не более 32 символов/);
  await within(dialog).findByText(/не более 200 символов/);
  await within(dialog).findByText(/не более 2000 символов/);
  expect(writes()).toHaveLength(0);
});

it.each([400, 409, undefined])('preserves create input after failure %s without retry', async status => {
  openApp();
  const dialog = await createForm();
  await userEvent.type(within(dialog).getByLabelText('Номер кабинета'), '102');
  mock.classrooms.error = status ? httpError(status) : new AxiosError('Network Error');
  if (status === 400) (mock.classrooms.error as ReturnType<typeof httpError>).response!.data.errors = { Number: ['Проверьте номер кабинета'] };
  await userEvent.click(within(dialog).getByRole('button', { name: 'Сохранить' }));
  await within(dialog).findByText(status === 409 ? /с таким номером уже существует/ : status === 400 ? /Сервер отклонил данные/ : /Результат операции неизвестен/);
  if (status === 400) await within(dialog).findByText('Проверьте номер кабинета');
  expect((within(dialog).getByLabelText('Номер кабинета') as HTMLInputElement).value).toBe('102');
  expect(screen.queryByText('Кабинет сохранён')).toBeNull();
  expect(writes()).toHaveLength(1);
});

it('blocks double submission while create is pending', async () => {
  const pending = deferred();
  openApp();
  const dialog = await createForm();
  await userEvent.type(within(dialog).getByLabelText('Номер кабинета'), '102');
  mock.classrooms.beforeRequest = async config => { if (config.method === 'post') await pending.promise; };
  await userEvent.dblClick(within(dialog).getByRole('button', { name: 'Сохранить' }));
  expect(writes()).toHaveLength(1);
  await act(async () => pending.resolve());
  await screen.findByText('Кабинет сохранён');
});

it('loads fresh details for edit, permits cancellation and invalidates list and detail after update', async () => {
  const { client } = openApp();
  await row();
  mock.classrooms.items[0].name = 'Актуальное имя';
  let dialog = await editForm();
  expect((within(dialog).getByLabelText('Название') as HTMLInputElement).value).toBe('Актуальное имя');
  await userEvent.clear(within(dialog).getByLabelText('Название'));
  await userEvent.type(within(dialog).getByLabelText('Название'), 'Не сохранять');
  await userEvent.click(within(dialog).getByRole('button', { name: 'Отмена' }));
  expect(writes()).toHaveLength(0);
  client.setQueryData(classroomKeys.detail('cached-classroom'), testClassroom);
  dialog = await editForm();
  await userEvent.clear(within(dialog).getByLabelText('Название'));
  await userEvent.type(within(dialog).getByLabelText('Название'), 'Сохранённое имя');
  await userEvent.click(within(dialog).getByRole('button', { name: 'Сохранить' }));
  await screen.findByText('Сохранённое имя', { selector: 'td' });
  expect(client.getQueryState(classroomKeys.detail('cached-classroom'))?.isInvalidated).toBe(true);
  await userEvent.click(within(await row()).getByRole('button', { name: 'Сведения' }));
  const detail = await screen.findByRole('dialog');
  await within(detail).findByText('Сохранённое имя');
  expect(client.getQueryData(classroomKeys.detail(testClassroom.id))).toMatchObject({ name: 'Сохранённое имя' });
  expect(writes()[0].method).toBe('put');
});

it.each([404, 409])('keeps an unsuccessful edit visible on HTTP %i', async status => {
  openApp();
  const dialog = await editForm();
  mock.classrooms.error = httpError(status);
  await userEvent.click(within(dialog).getByRole('button', { name: 'Сохранить' }));
  await within(dialog).findByText(status === 404 ? /Кабинет не найден/ : /с таким номером уже существует/);
  expect(writes()).toHaveLength(1);
  expect(screen.queryByText('Кабинет сохранён')).toBeNull();
});

it('handles missing detail before opening an edit form', async () => {
  openApp();
  await row();
  mock.classrooms.items = [];
  await userEvent.click(screen.getByRole('button', { name: 'Редактировать' }));
  const dialog = await screen.findByRole('dialog');
  await within(dialog).findByText(/Кабинет не найден/);
  expect(within(dialog).queryByRole('button', { name: 'Сохранить' })).toBeNull();
});

it.each([401, 403])('handles HTTP %i with existing session semantics', async status => {
  mock.classrooms.error = httpError(status);
  const { client } = openApp();
  if (status === 401) {
    await screen.findByRole('heading', { name: 'Вход в систему' });
    expect(client.getQueryData(currentUserKey)).toBeNull();
    expect(client.getQueriesData({ queryKey: classroomKeys.all })).toHaveLength(0);
  } else {
    await screen.findByText(/Доступ запрещён. Недостаточно прав/);
    expect(client.getQueryData(currentUserKey)).toEqual(testUser);
  }
});

it('rechecks /me for password_change_required', async () => {
  const error = httpError(403);
  error.response!.data.code = 'password_change_required';
  mock.classrooms.error = error;
  mock.classrooms.beforeRequest = async () => { mock.server.user = { ...testUser, mustChangePassword: true }; };
  openApp();
  await screen.findByRole('heading', { name: 'Смените временный пароль' });
  expect(screen.queryByRole('button', { name: 'Добавить кабинет' })).toBeNull();
});

it('clears private cache and aborts a pending mutation on actual logout', async () => {
  const pending = deferred();
  const { client } = openApp();
  const dialog = await createForm();
  await userEvent.type(within(dialog).getByLabelText('Номер кабинета'), '102');
  let signal: AbortSignal | undefined;
  mock.classrooms.beforeRequest = async config => {
    if (config.method === 'post') { signal = config.signal as AbortSignal; await pending.promise; }
  };
  await userEvent.click(within(dialog).getByRole('button', { name: 'Сохранить' }));
  await waitFor(() => expect(signal).toBeTruthy());
  await userEvent.click(screen.getByRole('button', { name: 'Меню пользователя' }));
  await userEvent.click(await screen.findByText('Выйти'));
  await screen.findByRole('heading', { name: 'Вход в систему' });
  expect(signal?.aborted).toBe(true);
  await act(async () => pending.resolve());
  expect(client.getQueryCache().getAll().map(query => query.queryKey)).toEqual([currentUserKey]);
  expect(screen.queryByText('Кабинет сохранён')).toBeNull();
});

it('aborts mutation on navigation and ignores late success', async () => {
  const pending = deferred();
  openApp();
  const dialog = await createForm();
  await userEvent.type(within(dialog).getByLabelText('Номер кабинета'), '102');
  let signal: AbortSignal | undefined;
  mock.classrooms.beforeRequest = async config => { if (config.method === 'post') { signal = config.signal as AbortSignal; await pending.promise; } };
  await userEvent.click(within(dialog).getByRole('button', { name: 'Сохранить' }));
  await waitFor(() => expect(signal).toBeTruthy());
  await userEvent.click(screen.getByRole('button', { name: 'Тестовый переход' }));
  expect(signal?.aborted).toBe(true);
  await act(async () => pending.resolve());
  await screen.findByRole('heading', { name: 'Все заявки' });
  expect(screen.queryByText('Кабинет сохранён')).toBeNull();
});
