import { useEffect, useRef } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { currentUserKey } from '../../auth/hooks/useCurrentUser';
import { clearPrivateQueries } from '../../auth/hooks/useAuthMutations';
import type { CurrentUser } from '../../auth/types';
import { addTicketComment, listTicketComments, listTicketHistory } from '../api/tickets';
import { TicketsApiError } from '../api/errors';
import type { TicketActivityQuery } from '../types';
import { sessionScope, ticketKeys, ticketQueryOptions, useAccessError, useTicketScope } from './useTickets';

export function useTicketComments(id: string, params: TicketActivityQuery) {
  const scope = useTicketScope();
  const query = useQuery({ ...ticketQueryOptions, queryKey: [...ticketKeys.comments(id), params.page, params.pageSize, scope],
    queryFn: ({ signal }) => listTicketComments(id, params, signal) });
  useAccessError(query.error); return query;
}
export function useTicketHistory(id: string, params: TicketActivityQuery) {
  const scope = useTicketScope();
  const query = useQuery({ ...ticketQueryOptions, queryKey: [...ticketKeys.history(id), params.page, params.pageSize, scope],
    queryFn: ({ signal }) => listTicketHistory(id, params, signal) });
  useAccessError(query.error); return query;
}
export function useAddTicketComment(id: string, onSuccess: () => void) {
  const client = useQueryClient();
  const scope = useRef(sessionScope(client.getQueryData<CurrentUser | null>(currentUserKey)));
  const controller = useRef<AbortController | null>(null);
  const active = useRef(false);
  useEffect(() => { const current = new AbortController(); controller.current = current; return () => current.abort(); }, []);
  const sameSession = () => !controller.current?.signal.aborted && sessionScope(client.getQueryData<CurrentUser | null>(currentUserKey)) === scope.current;
  const mutation = useMutation({
    retry: false, gcTime: 0, networkMode: 'always',
    mutationFn: async (text: string) => { await addTicketComment(id, text, controller.current!.signal); },
    onSuccess: async () => {
      if (!sameSession()) return;
      onSuccess();
      await client.invalidateQueries({ queryKey: ticketKeys.comments(id) });
    },
    onError: async error => {
      if (!sameSession() || !(error instanceof TicketsApiError)) return;
      if (error.status === 401) { await clearPrivateQueries(client); if (sameSession()) client.setQueryData(currentUserKey, null); }
      else if (error.passwordChangeRequired) await client.invalidateQueries({ queryKey: currentUserKey });
    },
    onSettled: () => { active.current = false; },
  });
  return { ...mutation, submit: (text: string) => {
    const user = client.getQueryData<CurrentUser | null>(currentUserKey);
    if (active.current || !sameSession() || user?.mustChangePassword || !user?.roles.some(role => role === 'Admin' || role === 'Teacher')) return;
    active.current = true; mutation.mutate(text);
  } };
}
