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
import type { TicketHistoryEntry } from '../types';

let mock: ReturnType<typeof mockTicketsServer>;
beforeEach(() => { mock = mockTicketsServer(); mock.tickets.items = [{ ...testTicket }]; });
function openApp() {
  const client = new QueryClient({ defaultOptions: { queries: { retry: false }, mutations: { retry: 3 } } });
  return { client, ...render(<ConfigProvider locale={ruRU} theme={{ token: { motion: false } }}><QueryClientProvider client={client}>
    <MemoryRouter initialEntries={['/tickets/ticket-42']}><AppRoutes /></MemoryRouter></QueryClientProvider></ConfigProvider>) };
}
function requests(method: string) { return mock.transport.mock.calls.map(([config]) => config).filter(c => c.method === method && c.url?.endsWith('/comments')); }
function deferred() { let resolve!: () => void; const promise = new Promise<void>(done => { resolve = done; }); return { promise, resolve }; }
async function ready() { await screen.findByText('Комментариев пока нет.'); await screen.findByText('Записанных событий пока нет.'); }
function fill(text: string) { fireEvent.change(screen.getByRole('textbox', { name: 'Текст комментария' }), { target: { value: text } }); }
function history(eventType: TicketHistoryEntry['eventType']): TicketHistoryEntry & { ticketId: string } {
  return { id: eventType, ticketId: testTicket.id, eventType, actor: testTicket.author, createdAt: '2026-10-26T09:00:00Z', oldStatus: null, newStatus: null, oldPriority: null, newPriority: null, oldAssignee: null, newAssignee: null };
}
it.each([['Teacher'], ['Teacher','Manager'], ['Admin'], ['Admin','Teacher']])('roles %j can read and add comments with fresh CSRF', async (...roles) => {
  mock.server.user = { ...testUser, roles }; openApp(); await ready(); fill('Ответ сотрудника');
  await userEvent.click(screen.getByRole('button', { name: 'Отправить' })); await screen.findByText('Комментарий добавлен'); await screen.findByText('Ответ сотрудника');
  expect(requests('post')).toHaveLength(1); expect(JSON.parse(requests('post')[0].data)).toEqual({ text: 'Ответ сотрудника' }); expect(mock.server.csrfCalls).toBe(1);
  expect(requests('post')[0].headers?.['X-CSRF-TOKEN']).toBe('user-csrf'); expect((screen.getByRole('textbox', { name: 'Текст комментария' }) as HTMLTextAreaElement).value).toBe('');
});
it('Manager-only and foreign Teacher cannot load activity', async () => {
  mock.server.user = { ...testUser, roles: ['Manager'] }; const view = openApp(); await screen.findByText(/Доступ к заявкам не предоставлен/); expect(requests('get')).toHaveLength(0);
  view.unmount(); mock.server.user = { ...testUser,id:'foreign',roles:['Teacher'] }; openApp(); await screen.findByText('Заявка не найдена или недоступна.'); expect(requests('get')).toHaveLength(0);
});
it('blocks empty/blank text and double submit; success shows plain HTML and local time', async () => {
  const pending = deferred(); mock.tickets.beforeComment = () => pending.promise; const view = openApp(); await ready(); fill('  ');
  await userEvent.click(screen.getByRole('button', { name: 'Отправить' })); await screen.findByText('Введите от 1 до 4000 символов без недопустимых управляющих символов.'); expect(requests('post')).toHaveLength(0);
  fill('<img src=x onerror=alert(1)>\nВторая строка'); const button = screen.getByRole('button', { name: 'Отправить' }); fireEvent.click(button); fireEvent.click(button);
  await waitFor(() => expect(requests('post')).toHaveLength(1)); expect(button.hasAttribute('disabled')).toBe(true);
  await act(async () => pending.resolve()); await screen.findByText('<img src=x onerror=alert(1)> Вторая строка');
  expect(view.container.querySelector('article img')).toBeNull(); expect(screen.getByText(new Date('2026-10-26T09:00:00Z').toLocaleString('ru-RU'))).toBeTruthy(); expect(requests('post')).toHaveLength(1);
});
it.each([400,403,404,409,429,500])('comment error %s preserves draft without automatic retries', async status => {
  mock.tickets.commentError = httpError(status); const view = openApp(); await ready(); fill('Сохранённый ввод'); await userEvent.click(screen.getByRole('button', { name: 'Отправить' }));
  await waitFor(() => expect(screen.getByRole('alert')).toBeTruthy()); expect((screen.getByRole('textbox', { name: 'Текст комментария' }) as HTMLTextAreaElement).value).toBe('Сохранённый ввод');
  expect(requests('post')).toHaveLength(1); expect(view.client.getQueryData(currentUserKey)).toEqual(mock.server.user);
  expect(screen.getByRole('button', { name: 'Отправить' }).hasAttribute('disabled')).toBe(status === 409 || status === 500);
});
it('unknown outcome requires successful refresh before conscious retry and preserves text', async () => {
  mock.tickets.commentError = new AxiosError('network'); openApp(); await ready(); fill('Проверить перед повтором');
  await userEvent.click(screen.getByRole('button', { name: 'Отправить' })); await screen.findByText(/Комментарий мог сохраниться/); expect(requests('post')).toHaveLength(1);
  mock.tickets.activityError = new AxiosError('refresh network error'); await userEvent.click(screen.getByRole('button', { name: 'Обновить комментарии' })); await screen.findByRole('button', { name: 'Повторить загрузку комментариев' }); expect(screen.getByRole('button', { name: 'Отправить' }).hasAttribute('disabled')).toBe(true);
  mock.tickets.activityError = null; mock.tickets.commentError = null;
  await userEvent.click(screen.getByRole('button', { name: 'Повторить загрузку комментариев' })); await waitFor(() => expect(screen.getByRole('button', { name: 'Отправить' }).hasAttribute('disabled')).toBe(false));
  expect((screen.getByRole('textbox', { name: 'Текст комментария' }) as HTMLTextAreaElement).value).toBe('Проверить перед повтором');
  await userEvent.click(screen.getByRole('button', { name: 'Отправить' })); await screen.findByText('Комментарий добавлен'); expect(requests('post')).toHaveLength(2); expect(mock.server.csrfCalls).toBe(2);
});
it.each([false, true])('unknown POST on page 2 checks page 1 before unlocking submission (refresh fails: %s)', async refreshFails => {
  const draft = 'Сохранённый комментарий с потерянным ответом';
  mock.tickets.comments = Array.from({ length: 21 }, (_, index) => ({
    id: `old-${index}`, ticketId: testTicket.id, text: `Прежний комментарий ${index}`,
    author: testTicket.author, createdAt: '2026-10-26T09:00:00Z',
  }));
  // The server commits the POST, but the transport loses its response.
  mock.tickets.beforeComment = async config => {
    mock.tickets.comments.unshift({ id: 'persisted', ticketId: testTicket.id,
      text: JSON.parse(config.data).text, author: testTicket.author, createdAt: '2026-10-27T09:00:00Z' });
    throw new AxiosError('response lost after commit');
  };
  openApp(); await screen.findByText('Прежний комментарий 0');
  await userEvent.click(screen.getByTitle('2')); await screen.findByText('Прежний комментарий 20');
  fill(draft); await userEvent.click(screen.getByRole('button', { name: 'Отправить' }));
  await screen.findByText(/Комментарий мог сохраниться/);
  expect(requests('post')).toHaveLength(1);

  const pending = deferred();
  mock.tickets.beforeRead = async config => {
    if (config.url?.endsWith('/comments') && config.params.page === 1) {
      await pending.promise;
      if (refreshFails) throw new AxiosError('page 1 refresh network error');
    }
  };
  await userEvent.click(screen.getByRole('button', { name: 'Обновить комментарии' }));
  await waitFor(() => expect(requests('get').at(-1)?.params).toEqual({ page: 1, pageSize: 20 }));
  expect(screen.getByRole('button', { name: 'Отправить' }).hasAttribute('disabled')).toBe(true);
  expect(screen.getByText(/Комментарий мог сохраниться/)).toBeTruthy();
  expect((screen.getByRole('textbox', { name: 'Текст комментария' }) as HTMLTextAreaElement).value).toBe(draft);
  fireEvent.click(screen.getByRole('button', { name: 'Отправить' }));
  expect(requests('post')).toHaveLength(1);

  await act(async () => pending.resolve());
  if (refreshFails) {
    await screen.findByRole('button', { name: 'Повторить загрузку комментариев' });
    expect(screen.getByRole('button', { name: 'Отправить' }).hasAttribute('disabled')).toBe(true);
    expect(screen.getByText(/Комментарий мог сохраниться/)).toBeTruthy();
    expect(requests('post')).toHaveLength(1);
    mock.tickets.beforeRead = null;
    await userEvent.click(screen.getByRole('button', { name: 'Повторить загрузку комментариев' }));
  }
  await screen.findByText(draft, { selector: '.ticket-description' });
  await waitFor(() => expect(screen.getByRole('button', { name: 'Отправить' }).hasAttribute('disabled')).toBe(false));
  expect(screen.queryByText(/Комментарий мог сохраниться/)).toBeNull();
  expect(screen.queryByText('Прежний комментарий 20')).toBeNull();
  expect((screen.getByRole('textbox', { name: 'Текст комментария' }) as HTMLTextAreaElement).value).toBe(draft);
  expect(requests('post')).toHaveLength(1);
  expect(mock.tickets.comments).toHaveLength(22);
});
it('401 clears private activity and redirects to login', async () => {
  mock.tickets.commentError = httpError(401); const view = openApp(); await ready(); fill('private'); await userEvent.click(screen.getByRole('button', { name: 'Отправить' }));
  await screen.findByRole('heading', { name: 'Вход в систему' }); expect(view.client.getQueriesData({ queryKey: ['tickets'] })).toHaveLength(0); expect(screen.queryByText('private')).toBeNull();
});
it('password_change_required uses the existing required-change flow', async () => {
  const error = httpError(403); error.response!.data.code = 'password_change_required'; mock.tickets.commentError = error; openApp(); await ready(); fill('draft'); mock.server.user = { ...testUser,mustChangePassword:true };
  await userEvent.click(screen.getByRole('button', { name: 'Отправить' })); await screen.findByRole('heading', { name: 'Смените временный пароль' });
});
it('renders Russian typed history, current names, closed/reopen and historical limitation', async () => {
  mock.tickets.history = [history('Created'), { ...history('StatusChanged'),oldStatus:'Closed',newStatus:'Waiting' }, { ...history('PriorityChanged'),oldPriority:'Normal',newPriority:'High' }, { ...history('AssigneeChanged'),newAssignee:{ id:'admin',displayName:'Отключённый сотрудник' } }, { ...history('Closed'),oldStatus:'Resolved',newStatus:'Closed' }];
  openApp(); await screen.findByText('Заявка создана'); expect(screen.getByText('Статус: Закрыта → Ожидание')).toBeTruthy(); expect(screen.getByText('Приоритет: Обычный → Высокий')).toBeTruthy(); expect(screen.getByText('Исполнитель: Не назначен → Отключённый сотрудник')).toBeTruthy(); expect(screen.getByText('Заявка закрыта: Выполнена → Закрыта')).toBeTruthy(); expect(screen.getByText(/Более ранние изменения могли не сохраняться/)).toBeTruthy();
});
it('processing explicitly invalidates history queries after success', async () => {
  const view = openApp(); await ready(); const count = () => mock.transport.mock.calls.filter(([c]) => c.url?.endsWith('/history')).length; const before = count();
  await userEvent.click(screen.getByRole('combobox', { name:'Новый статус' })); await userEvent.click(await screen.findByText('В работе', { selector:'.ant-select-item-option-content' }));
  await userEvent.click(screen.getByRole('button', { name:'Сохранить статус' })); await screen.findByText('Статус: Новая → В работе'); expect(count()).toBeGreaterThan(before);
  expect(view.client.getQueryCache().findAll({ queryKey:['tickets','history','ticket-42'] })).toHaveLength(1);
});
it('comments and history have separate server pages, loading, error and retry', async () => {
  const pending=deferred(); mock.tickets.beforeRead=async c => { if(c.url?.endsWith('/comments') || c.url?.endsWith('/history')) await pending.promise; };
  mock.tickets.comments=Array.from({length:21},(_,i)=>({id:`c${i}`,ticketId:testTicket.id,text:`Комментарий ${i}`,author:testTicket.author,createdAt:'2026-10-26T09:00:00Z'}));
  mock.tickets.history=Array.from({length:21},(_,i)=>({...history('Created'),id:`h${i}`}));
  openApp(); await screen.findByText('Загружаем комментарии…'); await screen.findByText('Загружаем историю…'); await act(async()=>pending.resolve());
  await screen.findByText('Комментарий 0'); const pages=screen.getAllByTitle('2'); await userEvent.click(pages[0]); await screen.findByText('Комментарий 20');
  expect(requests('get').at(-1)?.params).toEqual({page:2,pageSize:20});
  mock.tickets.activityError=httpError(503); await userEvent.click(screen.getByRole('button',{name:'Обновить историю'})); await screen.findByRole('button',{name:'Повторить загрузку истории'});
  mock.tickets.activityError=null; await userEvent.click(screen.getByRole('button',{name:'Повторить загрузку истории'})); await waitFor(()=>expect(screen.queryByRole('button',{name:'Повторить загрузку истории'})).toBeNull());
});
it('identity change and late responses cannot expose previous comments or drafts', async () => {
  const pending=deferred(); let signal:AbortSignal|undefined;
  mock.tickets.beforeComment=async c=>{signal=c.signal as AbortSignal; await pending.promise;};
  const view=openApp(); await ready(); fill('Старый приватный текст'); await userEvent.click(screen.getByRole('button',{name:'Отправить'})); await waitFor(()=>expect(signal).toBeTruthy());
  mock.server.user={...testUser,id:'next-user',roles:['Teacher']}; await act(async()=>{view.client.setQueryData(currentUserKey,mock.server.user);});
  await screen.findByText('Заявка не найдена или недоступна.'); expect(signal?.aborted).toBe(true); await act(async()=>pending.resolve()); expect(screen.queryByText('Комментарий добавлен')).toBeNull(); expect(screen.queryByText('Старый приватный текст')).toBeNull();
});
it('logout cleanup aborts late GET and removes private cached activity', async () => {
  mock.tickets.comments=[{id:'private',ticketId:testTicket.id,text:'Private comment',author:testTicket.author,createdAt:'2026-10-26T09:00:00Z'}];
  const view=openApp(); await screen.findByText('Private comment'); const pending=deferred(); let signal:AbortSignal|undefined;
  mock.tickets.beforeRead=async c=>{if(c.url?.endsWith('/comments')){signal=c.signal as AbortSignal; await pending.promise;}};
  await userEvent.click(screen.getByRole('button',{name:'Обновить комментарии'})); await waitFor(()=>expect(signal).toBeTruthy());
  await act(async()=>{await clearPrivateQueries(view.client); view.client.setQueryData(currentUserKey,null);}); await screen.findByRole('heading',{name:'Вход в систему'}); expect(signal?.aborted).toBe(true);
  await act(async()=>pending.resolve()); expect(screen.queryByText('Private comment')).toBeNull(); expect(view.client.getQueriesData({queryKey:['tickets']})).toHaveLength(0);
});
