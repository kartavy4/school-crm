import { act, render, screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { ConfigProvider } from 'antd';
import ruRU from 'antd/locale/ru_RU';
import { MemoryRouter } from 'react-router-dom';
import { beforeEach, expect, it } from 'vitest';
import { AppRoutes } from '../../../app/router/AppRouter';
import { currentUserKey } from '../../auth/hooks/useCurrentUser';
import { clearPrivateQueries } from '../../auth/hooks/useAuthMutations';
import { httpError, testUser } from '../../../test/authServer';
import { mockDashboardServer, testAuditItem, testWorkItem } from '../../../test/dashboardServer';

let mock: ReturnType<typeof mockDashboardServer>;
beforeEach(() => { mock = mockDashboardServer(); });

function openApp(path = '/') {
  const client = new QueryClient({ defaultOptions: { queries: { retry: false }, mutations: { retry: false } } });
  const view = render(<ConfigProvider locale={ruRU} theme={{ token: { motion: false } }}><QueryClientProvider client={client}>
    <MemoryRouter initialEntries={[path]}><AppRoutes /></MemoryRouter>
  </QueryClientProvider></ConfigProvider>);
  return { client, ...view };
}

it('shows the administrator panel with counters, recent tickets, critical items, the unified list and the history', async () => {
  mock.server.user = { ...testUser, roles: ['Admin'] }; openApp();
  await screen.findByRole('heading', { name: 'Панель работы' });
  expect(await screen.findByText('Новые заявки')).toBeTruthy();
  expect(screen.getByText('Активные поручения')).toBeTruthy();
  expect(screen.getByText('Просроченные поручения')).toBeTruthy();
  await screen.findByText('Последние обращения');
  await screen.findByText('Критические и срочные');
  await screen.findByText('Единый список назначенной работы');
  await screen.findByText('История значимых действий');
  expect((await screen.findAllByText('Не работает принтер')).length).toBeGreaterThan(0);
  expect(mock.data.calls.admin).toBe(1);
  expect(mock.data.calls.work).toBe(1);
  expect(mock.data.calls.history).toBe(1);
});

it('keeps the technical health check as a quiet footnote', async () => {
  mock.server.user = { ...testUser, roles: ['Admin'] }; openApp();
  await screen.findByText('Состояние сервисов');
  expect(await screen.findByText(/API: работает/)).toBeTruthy();
  expect(await screen.findByText(/База данных: подключена/)).toBeTruthy();
});

it('shows only the manager panel for a manager', async () => {
  mock.server.user = { ...testUser, roles: ['Manager'] }; openApp();
  await screen.findByText('Распределение по приоритетам');
  expect(screen.getByText('Срочные поручения')).toBeTruthy();
  expect(screen.queryByText('Единый список назначенной работы')).toBeNull();
  expect(mock.data.calls.manager).toBe(1);
  expect(mock.data.calls.admin).toBe(0);
  expect(mock.data.calls.teacher).toBe(0);
});

it('shows only the teacher panel and the quick creation for a teacher', async () => {
  mock.server.user = { ...testUser, roles: ['Teacher'] }; openApp();
  await screen.findByText('Быстро создать обращение');
  expect(screen.getByRole('link', { name: 'Создать заявку' }).getAttribute('href')).toBe('/tickets#ticket-create');
  expect(screen.getByText('Мои открытые заявки')).toBeTruthy();
  expect(screen.getByText('Последние изменения статусов')).toBeTruthy();
  expect(mock.data.calls.teacher).toBe(1);
  expect(mock.data.calls.admin).toBe(0);
});

it('labels every applicable panel of a multi-role user', async () => {
  mock.server.user = { ...testUser, roles: ['Admin', 'Teacher'] }; openApp();
  await screen.findByRole('tab', { name: 'Администратор' });
  expect(screen.getByRole('tab', { name: 'Преподаватель' })).toBeTruthy();
  expect(screen.queryByRole('tab', { name: 'Руководитель' })).toBeNull();
  await userEvent.click(screen.getByRole('tab', { name: 'Преподаватель' }));
  await screen.findByText('Быстро создать обращение');
  expect(mock.data.calls.admin).toBe(1);
  expect(mock.data.calls.teacher).toBe(1);
});

it('filters the unified work list by kind and keeps the server pagination', async () => {
  mock.server.user = { ...testUser, roles: ['Admin'] }; openApp();
  await screen.findByText('Единый список назначенной работы');
  await userEvent.click(screen.getByRole('combobox', { name: 'Тип работы' }));
  await userEvent.click(await screen.findByText('Только заявки', { selector: '.ant-select-item-option-content' }));
  await waitFor(() => expect(mock.transport.mock.calls.some(([config]) => config.url === '/dashboard/admin/work'
    && (config.params as Record<string, unknown>)?.kind === 'ticket')).toBe(true));
  expect(mock.data.calls.work).toBe(2);
});

it('explains an unavailable panel instead of showing an empty one', async () => {
  mock.data.errors.admin = httpError(403, 'Доступ запрещён');
  mock.server.user = { ...testUser, roles: ['Admin'] }; openApp();
  await screen.findByText('Эта панель недоступна для вашей роли.');
  expect(screen.queryByText('Единый список назначенной работы')).toBeNull();
});

it('offers a retry after a failed load', async () => {
  mock.data.errors.teacher = httpError(500);
  mock.server.user = { ...testUser, roles: ['Teacher'] }; openApp();
  const retry = await screen.findByRole('button', { name: 'Повторить загрузку панели' });
  await userEvent.click(retry);
  await waitFor(() => expect(mock.data.calls.teacher).toBeGreaterThan(1));
});

it('redirects anonymous users to the login page', async () => {
  mock.server.user = null; openApp();
  await screen.findByRole('heading', { name: 'Вход в систему' });
  expect(mock.data.calls.admin).toBe(0);
});

it('does not request a panel of another role', async () => {
  mock.server.user = { ...testUser, roles: ['Teacher'] }; openApp();
  await screen.findByText('Быстро создать обращение');
  const requested = mock.transport.mock.calls.map(([config]) => config.url).filter(url => url?.startsWith('/dashboard'));
  expect(requested).toEqual(['/dashboard/teacher']);
});

it('handles 401 of an authenticated panel by clearing private queries and returning to login', async () => {
  mock.server.user = { ...testUser, roles: ['Admin'] };
  mock.data.errors.admin = httpError(401);
  mock.data.errors.work = httpError(401);
  mock.data.errors.history = httpError(401);
  const { client } = openApp();
  await screen.findByRole('heading', { name: 'Вход в систему' });
  expect(client.getQueryData(currentUserKey)).toBeNull();
  expect(client.getQueriesData({ queryKey: ['dashboard'] })).toHaveLength(0);
});

it('does not show the data of the previous identity after the session changed', async () => {
  mock.server.user = { ...testUser, roles: ['Admin'] }; const { client } = openApp();
  await screen.findByText('Новые заявки');
  expect(screen.getByText('3')).toBeTruthy();
  mock.server.user = { ...testUser, id: 'other-identity', roles: ['Teacher'] };
  await act(async () => { await clearPrivateQueries(client); client.setQueryData(currentUserKey, mock.server.user); });
  await screen.findByText('Открытые заявки');
  expect(screen.queryByText('Единый список назначенной работы')).toBeNull();
  expect(client.getQueriesData({ queryKey: ['dashboard'] }).every(([key]) => !JSON.stringify(key).includes('fictional-user'))).toBe(true);
});

it('requests the next page of the unified work list from the server', async () => {
  mock.data.work = Array.from({ length: 45 }, (_, index) => ({ ...testWorkItem, id: `task-${index}`, title: `Проверить ${index}` }));
  mock.server.user = { ...testUser, roles: ['Admin'] }; openApp();
  await screen.findByText('Единый список назначенной работы');
  await userEvent.click(await screen.findByLabelText('Страницы назначенной работы'));
  await userEvent.click(await screen.findByTitle('2'));
  await waitFor(() => expect(mock.transport.mock.calls.some(([config]) => config.url === '/dashboard/admin/work'
    && (config.params as Record<string, unknown>)?.page === 2)).toBe(true));
});

it('shows an honest empty state without records of another role', async () => {
  mock.data.work = []; mock.data.history = []; mock.data.admin = { ...mock.data.admin, recentTickets: [], urgentItems: [] };
  mock.server.user = { ...testUser, roles: ['Admin'] }; openApp();
  expect(await screen.findByText('Назначенной активной работы пока нет.')).toBeTruthy();
  expect(await screen.findByText('Записанных событий пока нет.')).toBeTruthy();
  expect(await screen.findByText('Критических и срочных записей нет.')).toBeTruthy();
  expect(await screen.findByText('Заявок пока нет.')).toBeTruthy();
});

it('opens the existing creation form from the quick creation', async () => {
  mock.server.user = { ...testUser, roles: ['Teacher'] }; openApp();
  const link = await screen.findByRole('link', { name: 'Создать заявку' });
  await userEvent.click(link);
  await screen.findByRole('heading', { name: 'Новое обращение' });
  expect(await screen.findByLabelText('Название')).toBeTruthy();
});

it('renders history rows of one record with the same time as separate entries', async () => {
  mock.data.history = [
    { ...testAuditItem, eventId: 'event-1' },
    { ...testAuditItem, eventId: 'event-2' },
  ];
  mock.server.user = { ...testUser, roles: ['Admin'] }; openApp();
  const historyCard = (await screen.findByText('История значимых действий')).closest('.ant-card') as HTMLElement;
  const links = await within(historyCard).findAllByRole('link', { name: 'Не работает принтер' });
  expect(links.length).toBe(2);
});

it('keeps the ticket links inside the existing details route', async () => {
  mock.server.user = { ...testUser, roles: ['Admin'] }; openApp();
  const link = await screen.findByRole('link', { name: 'Не работает принтер' });
  expect(link.getAttribute('href')).toBe('/tickets/ticket-1');
  const taskLink = await screen.findByRole('link', { name: 'Проверить сеть' });
  expect(taskLink.getAttribute('href')).toBe('/tasks/task-1');
  expect((await screen.findAllByText('Проверить сеть')).length).toBeGreaterThan(0);
});
