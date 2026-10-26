import { useEffect, useRef } from 'react';
import { useMutation, useQueryClient } from '@tanstack/react-query';
import { currentUserKey } from '../../auth/hooks/useCurrentUser';
import { clearPrivateQueries } from '../../auth/hooks/useAuthMutations';
import type { CurrentUser } from '../../auth/types';
import { createTicket } from '../api/tickets';
import { TicketsApiError } from '../api/errors';
import { ticketKeys } from './useTickets';
import type { CreateTicketRequest, TicketCreatedResponse } from '../types';

export function useCreateTicket(onCreated: (ticket: TicketCreatedResponse) => void) {
  const client = useQueryClient();
  const identity = useRef(client.getQueryData<CurrentUser | null>(currentUserKey)?.id);
  const controller = useRef<AbortController | null>(null);
  const active = useRef(false);
  useEffect(() => {
    const current = new AbortController();
    controller.current = current;
    return () => { current.abort(); };
  }, []);
  const sameSession = () => !controller.current?.signal.aborted &&
    client.getQueryData<CurrentUser | null>(currentUserKey)?.id === identity.current;
  const mutation = useMutation({
    retry: false, gcTime: 0, networkMode: 'always',
    mutationFn: async (request: CreateTicketRequest) => {
      const ticket = await createTicket(request, controller.current!.signal);
      const session = client.getQueryData<CurrentUser | null>(currentUserKey);
      if (sameSession() && session?.roles.includes('Teacher') && !session.mustChangePassword) {
        void client.invalidateQueries({ queryKey: ticketKeys.all });
        onCreated(ticket);
      }
      // The confirmation belongs to this mounted session, not a list or mutation-result cache.
    },
    onError: async error => {
      if (!sameSession() || !(error instanceof TicketsApiError)) return;
      if (error.status === 401) {
        await clearPrivateQueries(client);
        if (sameSession()) client.setQueryData(currentUserKey, null);
      } else if (error.passwordChangeRequired) await client.invalidateQueries({ queryKey: currentUserKey });
    },
    onSettled: () => { active.current = false; },
  });
  return { ...mutation, submit: (request: CreateTicketRequest) => {
    const session = client.getQueryData<CurrentUser | null>(currentUserKey);
    if (active.current || !sameSession() || !session?.roles.includes('Teacher') || session.mustChangePassword) return;
    active.current = true;
    mutation.mutate(request);
  } };
}
