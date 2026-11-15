import { useEffect, useRef, useState } from 'react';
import { useMutation, useQueryClient } from '@tanstack/react-query';
import { currentUserKey } from '../../auth/hooks/useCurrentUser';
import { clearPrivateQueries } from '../../auth/hooks/useAuthMutations';
import type { CurrentUser } from '../../auth/types';
import { createTicket } from '../api/tickets';
import { TicketsApiError } from '../api/errors';
import { uploadTicketAttachment } from '../api/attachments';
import { ticketKeys, sessionScope } from './useTickets';
import { dashboardKeys } from '../../dashboard/hooks/useDashboard';
import type { CreateTicketRequest, TicketCreatedResponse, TicketAttachmentUploadResult } from '../types';

export function useCreateTicket(onCreated: (ticket: TicketCreatedResponse, attachments: TicketAttachmentUploadResult[]) => void) {
  const client = useQueryClient();
  const identity = useRef(sessionScope(client.getQueryData<CurrentUser | null>(currentUserKey)));
  const controller = useRef<AbortController | null>(null);
  const active = useRef(false);
  const selectedFiles = useRef<File[]>([]);
  const [createdNumber, setCreatedNumber] = useState<string | null>(null);
  useEffect(() => {
    const current = new AbortController();
    controller.current = current;
    return () => { current.abort(); selectedFiles.current = []; };
  }, []);
  const sameSession = () => !controller.current?.signal.aborted &&
    sessionScope(client.getQueryData<CurrentUser | null>(currentUserKey)) === identity.current;
  const mutation = useMutation({
    retry: false, gcTime: 0, networkMode: 'always',
    mutationFn: async (request: CreateTicketRequest) => {
      const ticket = await createTicket(request, controller.current!.signal);
      const session = client.getQueryData<CurrentUser | null>(currentUserKey);
      if (sameSession() && session?.roles.includes('Teacher') && !session.mustChangePassword) {
        setCreatedNumber(ticket.number);
        void client.invalidateQueries({ queryKey: ticketKeys.all });
        void client.invalidateQueries({ queryKey: dashboardKeys.all });
        const results: TicketAttachmentUploadResult[] = selectedFiles.current.map(file => ({ name: file.name, status: 'notSent' }));
        for (let i = 0; i < selectedFiles.current.length; i++) {
          if (!sameSession()) return;
          try {
            await uploadTicketAttachment(ticket.id, selectedFiles.current[i], controller.current!.signal);
            if (!sameSession()) return;
            results[i].status = 'uploaded';
          } catch (error) {
            if (!sameSession()) return;
            results[i].status = !(error instanceof TicketsApiError) || error.status === undefined || error.status >= 500 ? 'unknown' : 'failed';
            if (error instanceof TicketsApiError && error.status === 401) {
              await clearPrivateQueries(client); if (sameSession()) client.setQueryData(currentUserKey, null); return;
            }
            if (error instanceof TicketsApiError && error.passwordChangeRequired) { await client.invalidateQueries({ queryKey: currentUserKey }); return; }
            break; // Stop the sequence after an error; never repeat an unconfirmed upload.
          }
        }
        selectedFiles.current = [];
        if (sameSession()) onCreated(ticket, results);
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
    onSettled: () => { active.current = false; selectedFiles.current = []; },
  });
  return { ...mutation, createdNumber, submit: (request: CreateTicketRequest, files: File[] = []) => {
    const session = client.getQueryData<CurrentUser | null>(currentUserKey);
    if (active.current || !sameSession() || !session?.roles.includes('Teacher') || session.mustChangePassword) return;
    active.current = true;
    selectedFiles.current = files;
    mutation.mutate(request);
  } };
}
