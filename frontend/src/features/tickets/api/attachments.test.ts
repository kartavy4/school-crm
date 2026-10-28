import { beforeEach, expect, it } from 'vitest';
import { AxiosError } from 'axios';
import { mockTicketsServer, testTicket } from '../../../test/ticketsServer';
import { attachmentMaxSize, attachmentValidation, downloadTicketAttachment, listTicketAttachments, uploadTicketAttachment } from './attachments';
import { TicketsApiError } from './errors';

let mock: ReturnType<typeof mockTicketsServer>;
beforeEach(() => { mock = mockTicketsServer(); mock.tickets.items = [{ ...testTicket }]; });
it.each([['Фото.jpg','image/jpeg'],['Фото.JPEG','image/jpeg'],['Фото.PnG','image/png']])('allows %s with matching MIME', (name,type) => {
  expect(attachmentValidation(new File(['data'],name,{type}))).toBeNull();
});
it.each([['a.svg','image/svg+xml'],['a.jpg','image/png'],['a.exe.jpg','image/jpeg'],['../a.png','image/png'],['<img>.png','image/png']])('rejects %s', (name,type) => {
  expect(attachmentValidation(new File(['data'],name,{type}))).toBeTruthy();
});
it('validates empty, exact maximum and oversized files before upload', () => {
  expect(attachmentValidation(new File([],'a.jpg',{type:'image/jpeg'}))).toMatch(/пустой/);
  const exact = new File([new Uint8Array(attachmentMaxSize)],'a.png',{type:'image/png'}); expect(attachmentValidation(exact)).toBeNull();
  expect(attachmentValidation(new File([new Uint8Array(attachmentMaxSize+1)],'a.png',{type:'image/png'}))).toMatch(/10 МиБ/);
});
it('uploads only one multipart file with fresh identity CSRF and GET AbortSignal', async () => {
  const signal = new AbortController().signal; const file = new File(['data'],'Фото.png',{type:'image/png'});
  await uploadTicketAttachment(testTicket.id,file,signal); await uploadTicketAttachment(testTicket.id,file,signal); await listTicketAttachments(testTicket.id,signal);
  const posts = mock.transport.mock.calls.map(([c])=>c).filter(c=>c.method==='post'); expect(posts).toHaveLength(2);
  expect(mock.server.csrfCalls).toBe(2);
  for (const request of posts) { expect(request.data).toBeInstanceOf(FormData); expect(Array.from((request.data as FormData).keys())).toEqual(['file']); expect(request.signal).toBe(signal); expect(request.headers?.['X-CSRF-TOKEN']).toBe('user-csrf'); }
  expect(mock.transport.mock.calls.at(-1)?.[0].signal).toBe(signal);
});
it('downloads through the API as Blob and never retries uploads', async () => {
  const signal = new AbortController().signal;
  await uploadTicketAttachment(testTicket.id,new File(['data'],'a.png',{type:'image/png'}),signal);
  expect(await downloadTicketAttachment(testTicket.id,'attachment-0',signal)).toBeInstanceOf(Blob);
  expect(mock.transport.mock.calls.at(-1)?.[0]).toMatchObject({url:'/tickets/ticket-42/attachments/attachment-0/download',responseType:'blob',signal});
  mock.tickets.attachmentError=new AxiosError('private');
  await expect(uploadTicketAttachment(testTicket.id,new File(['data'],'a.png',{type:'image/png'}),signal)).rejects.toBeInstanceOf(TicketsApiError);
  expect(mock.transport.mock.calls.filter(([c])=>c.method==='post')).toHaveLength(2);
});
