import { useCallback, useEffect, useRef } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { currentUserKey, useCurrentUser } from '../../auth/hooks/useCurrentUser';
import { clearPrivateQueries } from '../../auth/hooks/useAuthMutations';
import type { CurrentUser } from '../../auth/types';
import { changeTicket, getTicket, listTicketAssignees, listTickets } from '../api/tickets';
import { TicketsApiError } from '../api/errors';
import { dashboardKeys } from '../../dashboard/hooks/useDashboard';
import type { TicketAssigneeQuery, TicketListQuery, TicketOperation } from '../types';

export const ticketKeys = {
  all: ['tickets'] as const,
  comments: (id: string) => ['tickets', 'comments', id] as const,
  attachments: (id: string) => ['tickets', 'attachments', id] as const,
  history: (id: string) => ['tickets', 'history', id] as const,
  list: (params: TicketListQuery, scope: string) => ['tickets', 'list', params, scope] as const,
  detail: (id: string, scope: string) => ['tickets', 'detail', id, scope] as const,
  assignees: (params: TicketAssigneeQuery, scope: string) => ['tickets', 'assignees', params, scope] as const,
};
export function sessionScope(user: CurrentUser | null | undefined) {
  return user ? `${user.id}:${[...user.roles].sort().join(',')}:${user.mustChangePassword}` : 'anonymous';
}
export function useTicketScope() { return sessionScope(useCurrentUser().data); }
export function useAccessError(error: unknown) {
  const client = useQueryClient();
  useEffect(() => {
    if (!(error instanceof TicketsApiError)) return;
    let active = true;
    const scope = sessionScope(client.getQueryData<CurrentUser | null>(currentUserKey));
    if (error.status === 401) void clearPrivateQueries(client).then(() => {
      if (active && sessionScope(client.getQueryData<CurrentUser | null>(currentUserKey)) === scope) client.setQueryData(currentUserKey, null);
    });
    else if (error.passwordChangeRequired) void client.invalidateQueries({ queryKey: currentUserKey });
    return () => { active = false; };
  }, [client, error]);
}
export const ticketQueryOptions = { retry: false, gcTime: 0, refetchInterval: false, refetchOnWindowFocus: false, refetchOnReconnect: false } as const;
export function useTickets(params: TicketListQuery) {
  const scope = useTicketScope();
  const query = useQuery({ ...ticketQueryOptions, queryKey: ticketKeys.list(params, scope), queryFn: ({ signal }) => listTickets(params, signal) });
  useAccessError(query.error); return query;
}
export function useTicket(id: string) {
  const scope = useTicketScope();
  const query = useQuery({ ...ticketQueryOptions, staleTime: 0, refetchOnMount: 'always', queryKey: ticketKeys.detail(id, scope), queryFn: ({ signal }) => getTicket(id, signal) });
  useAccessError(query.error); return query;
}
export function useTicketAssignees(params: TicketAssigneeQuery) {
  const scope = useTicketScope();
  const query = useQuery({ ...ticketQueryOptions, queryKey: ticketKeys.assignees(params, scope), queryFn: ({ signal }) => listTicketAssignees(params, signal) });
  useAccessError(query.error); return query;
}
export function useTicketOperation(onSuccess: () => void) {
  const client = useQueryClient();
  const identity = useRef(client.getQueryData<CurrentUser | null>(currentUserKey)?.id);
  const controller = useRef<AbortController | null>(null);
  const active = useRef(false);
  useEffect(() => { const current = new AbortController(); controller.current = current; return () => current.abort(); }, []);
  const sameSession = useCallback(() => !controller.current?.signal.aborted && client.getQueryData<CurrentUser | null>(currentUserKey)?.id === identity.current, [client]);
  const mutation = useMutation({
    retry: false, gcTime: 0, networkMode: 'always',
    mutationFn: async (operation: TicketOperation) => { await changeTicket(operation, controller.current!.signal); },
    onSuccess: async () => {
      if (!sameSession()) return;
      onSuccess();
      // The Tickets root includes the related history queries as well as list/detail.
      await client.invalidateQueries({ queryKey: ticketKeys.all });
      // The dashboard shows the same tickets: counters and lists must not stay stale.
      await client.invalidateQueries({ queryKey: dashboardKeys.all });
    },
    onError: async error => {
      if (!sameSession() || !(error instanceof TicketsApiError)) return;
      if (error.status === 401) { await clearPrivateQueries(client); if (sameSession()) client.setQueryData(currentUserKey, null); }
      else if (error.passwordChangeRequired) await client.invalidateQueries({ queryKey: currentUserKey });
      // Conflicts deliberately do not refetch or retry: the user chooses when to discard stale input.
    },
    onSettled: () => { active.current = false; },
  });
  return { ...mutation, submit: (operation: TicketOperation) => {
    const session = client.getQueryData<CurrentUser | null>(currentUserKey);
    if (active.current || !sameSession() || !session?.roles.includes('Admin') || session.mustChangePassword) return;
    active.current = true; mutation.mutate(operation);
  } };
}
