import { beforeEach, expect, it } from 'vitest';
import { AxiosError } from 'axios';
import { mockTicketsServer, testTicket } from '../../../test/ticketsServer';
import { addTicketComment, listTicketComments, listTicketHistory } from './tickets';
import { TicketsApiError } from './errors';

let mock: ReturnType<typeof mockTicketsServer>;
beforeEach(() => { mock = mockTicketsServer(); mock.tickets.items = [{ ...testTicket }]; });
it('sends only text with fresh CSRF, without accepting author/time and uses GET abort signals', async () => {
  const controller = new AbortController();
  await addTicketComment(testTicket.id,'One',controller.signal); await addTicketComment(testTicket.id,'Two',controller.signal);
  expect(mock.server.csrfCalls).toBe(2);
  expect(mock.transport.mock.calls.filter(([c])=>c.method==='post').map(([c])=>JSON.parse(c.data))).toEqual([{text:'One'},{text:'Two'}]);
  const params = {page:2,pageSize:10}; await listTicketComments(testTicket.id,params,controller.signal); await listTicketHistory(testTicket.id,params,controller.signal);
  const reads = mock.transport.mock.calls.filter(([c])=>c.method==='get'&&c.url?.startsWith('/tickets'));
  expect(reads).toHaveLength(2); expect(reads.every(([c])=>c.signal===controller.signal)).toBe(true); expect(reads.every(([c])=>c.params.page===2&&c.params.pageSize===10)).toBe(true);
});
it('network errors do not retain Axios response/config or retry POST', async () => {
  mock.tickets.commentError = new AxiosError('Private network details');
  await expect(addTicketComment(testTicket.id,'Private text',new AbortController().signal)).rejects.toBeInstanceOf(TicketsApiError);
  expect(mock.transport.mock.calls.filter(([c])=>c.method==='post')).toHaveLength(1);
});
