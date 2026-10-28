import { act, fireEvent, render, screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { ConfigProvider } from 'antd';
import ruRU from 'antd/locale/ru_RU';
import { MemoryRouter } from 'react-router-dom';
import { AxiosError } from 'axios';
import { afterEach, beforeEach, expect, it, vi } from 'vitest';
import { AppRoutes } from '../../../app/router/AppRouter';
import { currentUserKey } from '../../auth/hooks/useCurrentUser';
import { clearPrivateQueries } from '../../auth/hooks/useAuthMutations';
import { httpError, testUser } from '../../../test/authServer';
import { mockTicketsServer, testTicket } from '../../../test/ticketsServer';
import { ticketKeys } from '../hooks/useTickets';

let mock: ReturnType<typeof mockTicketsServer>;
beforeEach(() => { mock=mockTicketsServer(); mock.tickets.items=[{...testTicket}];
  Object.defineProperty(URL,'createObjectURL',{configurable:true,value:vi.fn(()=> 'blob:synthetic')});
  Object.defineProperty(URL,'revokeObjectURL',{configurable:true,value:vi.fn()});
  vi.spyOn(HTMLAnchorElement.prototype,'click').mockImplementation(()=>{});
});
afterEach(()=>vi.restoreAllMocks());
function openApp(path='/tickets/ticket-42') {
  const client=new QueryClient({defaultOptions:{queries:{retry:false},mutations:{retry:3}}});
  return {client,...render(<ConfigProvider locale={ruRU} theme={{token:{motion:false}}}><QueryClientProvider client={client}><MemoryRouter initialEntries={[path]}><AppRoutes /></MemoryRouter></QueryClientProvider></ConfigProvider>)};
}
const photo=(name='Фото.jpg',type='image/jpeg')=>new File(['synthetic'],name,{type});
function choose(file=photo()) { fireEvent.change(screen.getByLabelText('Фотография'),{target:{files:[file]}}); }
const posts=()=>mock.transport.mock.calls.map(([c])=>c).filter(c=>c.method==='post'&&c.url?.endsWith('/attachments'));
const submit=()=>screen.getByRole('button',{name:'Загрузить фотографию'});
async function ready() { await screen.findByText('Вложений пока нет.'); await screen.findByText('Комментариев пока нет.'); await screen.findByText('Записанных событий пока нет.'); }
function deferred() { let resolve!:()=>void; const promise=new Promise<void>(done=>{resolve=done;}); return {promise,resolve}; }
it.each([['Teacher'],['Teacher','Manager'],['Admin'],['Admin','Teacher']])('uploads JPG and PNG for roles %j and shows only metadata',async (...roles)=>{
  mock.server.user={...testUser,roles}; const view=openApp(); await ready(); choose(); await userEvent.click(submit()); await screen.findByText('Вложение загружено'); await screen.findByText('Фото.jpg');
  choose(photo('Сеть.png','image/png')); await userEvent.click(submit()); await screen.findByText('Сеть.png'); expect(posts()).toHaveLength(2); expect(mock.server.csrfCalls).toBe(2);
  expect(screen.getAllByText(/0.0 КБ/).length).toBe(2); expect(screen.getAllByText(new RegExp(testUser.displayName)).length).toBeGreaterThan(0);
  expect(JSON.stringify(view.client.getQueryData([...ticketKeys.attachments(testTicket.id),`${testUser.id}:${[...roles].sort().join(',')}:false`]))).not.toContain('synthetic');
});
it('validates bad formats, double extensions, empty and oversized files without POST',async()=>{
  openApp(); await ready();
  for(const file of [photo('a.svg','image/svg+xml'),photo('a.exe.jpg'),new File([],'a.png',{type:'image/png'}),new File([new Uint8Array(10*1024*1024+1)],'a.png',{type:'image/png'})]) {
    choose(file); expect(submit().hasAttribute('disabled')).toBe(true); expect(posts()).toHaveLength(0);
  }
});
it('blocks double submit and disables uploading when five attachments exist',async()=>{
  const gate=deferred(); mock.tickets.beforeAttachment=()=>gate.promise; openApp(); await ready(); choose(); fireEvent.click(submit()); fireEvent.click(submit());
  await waitFor(()=>expect(posts()).toHaveLength(1)); expect(submit().hasAttribute('disabled')).toBe(true);
  await act(async()=>gate.resolve()); await screen.findByText('Вложение загружено');
  for(let i=1;i<5;i++) { choose(photo(`Фото${i}.png`,'image/png')); await userEvent.click(submit()); await screen.findByText(`Фото${i}.png`); }
  await screen.findByText('У заявки уже пять вложений.'); expect(submit().hasAttribute('disabled')).toBe(true); expect(posts()).toHaveLength(5);
});
it.each([400,403,404,409,413,415,500])('upload %s preserves selection and does not retry or logout ordinary 403',async status=>{
  mock.tickets.attachmentError=httpError(status); const view=openApp(); await ready(); choose(); await userEvent.click(submit());
  await screen.findByRole('alert'); expect(posts()).toHaveLength(1); expect(view.client.getQueryData(currentUserKey)).toEqual(mock.server.user);
  expect(submit().hasAttribute('disabled')).toBe(status===409||status===500);
});
it('unknown outcome requires this attachment list to refresh successfully; failed refresh keeps warning',async()=>{
  mock.tickets.beforeAttachment=async()=>{
    mock.tickets.attachments=[{id:'persisted',ticketId:testTicket.id,originalFileName:'Фото.jpg',contentType:'image/jpeg',sizeBytes:9,uploadedBy:testTicket.author,createdAt:'2026-10-27T09:00:00Z'}];
    throw new AxiosError('lost response after commit');
  };
  const view=openApp(); await ready(); choose(); await userEvent.click(submit()); await screen.findByText(/Результат загрузки неизвестен/); expect(submit().hasAttribute('disabled')).toBe(true);
  await act(async()=>{await view.client.invalidateQueries({queryKey:ticketKeys.comments(testTicket.id)});}); expect(submit().hasAttribute('disabled')).toBe(true);
  mock.tickets.attachmentReadError=new AxiosError('refresh failed'); await userEvent.click(screen.getByRole('button',{name:'Обновить вложения'})); await screen.findByRole('button',{name:'Повторить загрузку списка вложений'});
  expect(screen.getByText(/Результат загрузки неизвестен/)).toBeTruthy(); expect(submit().hasAttribute('disabled')).toBe(true);
  mock.tickets.attachmentReadError=null; const gate=deferred(); mock.tickets.beforeAttachmentRead=()=>gate.promise;
  await userEvent.click(screen.getByRole('button',{name:'Повторить загрузку списка вложений'})); expect(submit().hasAttribute('disabled')).toBe(true); expect(screen.getByText(/Результат загрузки неизвестен/)).toBeTruthy();
  await act(async()=>gate.resolve()); await screen.findByText('Фото.jpg'); await waitFor(()=>expect(submit().hasAttribute('disabled')).toBe(false)); expect(posts()).toHaveLength(1);
});
it('downloads a Blob through authenticated API, revokes object URL and handles failure',async()=>{
  openApp(); await ready(); choose(); await userEvent.click(submit()); await screen.findByText('Фото.jpg'); await userEvent.click(screen.getByRole('button',{name:'Скачать Фото.jpg'}));
  await waitFor(()=>expect(URL.createObjectURL).toHaveBeenCalledTimes(1)); expect(HTMLAnchorElement.prototype.click).toHaveBeenCalledTimes(1);
  await waitFor(()=>expect(URL.revokeObjectURL).toHaveBeenCalledWith('blob:synthetic'),{timeout:2000});
  mock.tickets.downloadError=httpError(404); await userEvent.click(screen.getByRole('button',{name:'Скачать Фото.jpg'})); await screen.findByText('Заявка или вложение не найдены либо недоступны.'); expect(URL.createObjectURL).toHaveBeenCalledTimes(1);
});
it.each([401,403])('download %s follows the existing auth rules',async status=>{
  const view=openApp(); await ready(); choose(); await userEvent.click(submit()); await screen.findByText('Фото.jpg'); mock.tickets.downloadError=httpError(status);
  if(status===401) mock.server.user=null;
  await userEvent.click(screen.getByRole('button',{name:'Скачать Фото.jpg'}));
  if(status===401) { await screen.findByRole('heading',{name:'Вход в систему'}); expect(screen.queryByText('Фото.jpg')).toBeNull(); }
  else { await screen.findByText('Доступ к вложениям не предоставлен.'); expect(view.client.getQueryData(currentUserKey)).toEqual(mock.server.user); }
});
it('identity change, logout and late upload response cannot repopulate private state',async()=>{
  const gate=deferred(); mock.tickets.beforeAttachment=()=>gate.promise; const view=openApp(); await ready(); choose(); await userEvent.click(submit()); await waitFor(()=>expect(posts()).toHaveLength(1));
  mock.server.user={...testUser,id:'another',roles:['Manager']}; await act(async()=>{await clearPrivateQueries(view.client); view.client.setQueryData(currentUserKey,mock.server.user);});
  await screen.findByText(/Доступ к заявкам не предоставлен/); await act(async()=>gate.resolve()); expect(screen.queryByText('Вложение загружено')).toBeNull(); expect(URL.createObjectURL).not.toHaveBeenCalled();
  expect(view.client.getQueryCache().getAll().some(q=>q.queryKey[1]==='attachments')).toBe(false);
});
it('late response after unmount is discarded and the request is aborted',async()=>{
  const gate=deferred(); mock.tickets.beforeAttachment=()=>gate.promise; const view=openApp(); await ready(); choose(); await userEvent.click(submit()); await waitFor(()=>expect(posts()).toHaveLength(1)); view.unmount();
  expect(posts()[0].signal?.aborted).toBe(true); await act(async()=>gate.resolve()); expect(screen.queryByText('Вложение загружено')).toBeNull();
});
it('renders filenames as plain text',async()=>{
  mock.tickets.attachments=[{id:'html',ticketId:testTicket.id,originalFileName:'<img src=x onerror=alert(1)>.png',contentType:'image/png',sizeBytes:42,uploadedBy:testTicket.author,createdAt:'2026-10-27T09:00:00Z'}];
  const view=openApp(); await screen.findByText('<img src=x onerror=alert(1)>.png'); expect(view.container.querySelector('article img')).toBeNull();
});
async function fillCreation() {
  fireEvent.change(await screen.findByLabelText('Название'),{target:{value:'Сеть не работает'}}); fireEvent.change(screen.getByLabelText('Описание проблемы'),{target:{value:'Описание'}});
  await userEvent.click(screen.getByRole('combobox',{name:'Категория'})); await userEvent.click(await screen.findByText('Сеть и интернет',{selector:'.ant-select-item-option-content'}));
}
it.each([false,true])('creation uploads sequentially only after ticket 201 and reports partial failure: %s',async fail=>{
  openApp('/tickets'); await fillCreation(); fireEvent.change(screen.getByLabelText('Фотографии при создании'),{target:{files:[photo('Первый.jpg'),photo('Второй.png','image/png'),photo('Третий.jpg')]}});
  if(fail) mock.tickets.beforeAttachment=async()=>{if(posts().length===2) throw new AxiosError('lost response');};
  await userEvent.click(screen.getByRole('button',{name:'Отправить заявку'})); await screen.findByRole('region',{name:'Подтверждение создания заявки'});
  expect(mock.tickets.created).toHaveLength(1); expect(posts()).toHaveLength(fail?2:3);
  expect(posts().every(c=>c.url==='/tickets/ticket-0/attachments')).toBe(true); expect(screen.getByText('Первый.jpg: загрузка подтверждена')).toBeTruthy();
  if(fail) { expect(screen.getByText(/Второй.png: результат загрузки неизвестен/)).toBeTruthy(); expect(screen.getByText('Третий.jpg: не отправлен')).toBeTruthy(); }
  expect(screen.getByRole('link',{name:'Открыть заявку'}).getAttribute('href')).toBe('/tickets/ticket-0');
});
it('failed or unknown ticket creation sends no attachments; selecting more than five blocks submission',async()=>{
  const view=openApp('/tickets'); await fillCreation(); fireEvent.change(screen.getByLabelText('Фотографии при создании'),{target:{files:Array.from({length:6},()=>photo())}});
  expect(screen.getByRole('button',{name:'Отправить заявку'}).hasAttribute('disabled')).toBe(true); await screen.findByText('Выберите не более пяти файлов.');
  fireEvent.change(screen.getByLabelText('Фотографии при создании'),{target:{files:[photo()]}}); mock.tickets.error=new AxiosError('creation unknown');
  await userEvent.click(screen.getByRole('button',{name:'Отправить заявку'})); await screen.findByText(/Не удалось подтвердить создание заявки/); expect(posts()).toHaveLength(0); expect(mock.tickets.created).toHaveLength(0); view.unmount();
});
