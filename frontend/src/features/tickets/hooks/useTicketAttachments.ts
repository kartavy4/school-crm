import { useEffect, useRef, useState } from 'react';
import { useQuery, useQueryClient } from '@tanstack/react-query';
import { currentUserKey } from '../../auth/hooks/useCurrentUser';
import type { CurrentUser } from '../../auth/types';
import { downloadTicketAttachment, listTicketAttachments, uploadTicketAttachment } from '../api/attachments';
import { sessionScope, ticketKeys, ticketQueryOptions, useAccessError, useTicketScope } from './useTickets';
import type { TicketAttachment } from '../types';

export function useTicketAttachments(id: string) {
  const scope = useTicketScope();
  const query = useQuery({ ...ticketQueryOptions, queryKey: [...ticketKeys.attachments(id), scope], queryFn: ({ signal }) => listTicketAttachments(id, signal) });
  useAccessError(query.error); return query;
}
export function useAttachmentActions(id: string, onUploaded: () => void) {
  const client = useQueryClient();
  const scope = useRef(sessionScope(client.getQueryData<CurrentUser | null>(currentUserKey)));
  const controller = useRef<AbortController | null>(null);
  const uploading = useRef(false); const downloading = useRef(false);
  const [pending, setPending] = useState(false); const [downloadId, setDownloadId] = useState<string | null>(null);
  const [error, setError] = useState<unknown>(null); const [downloadError, setDownloadError] = useState<unknown>(null);
  useAccessError(error); useAccessError(downloadError);
  useEffect(() => { const current = new AbortController(); controller.current = current; return () => current.abort(); }, []);
  const sameSession = () => !controller.current?.signal.aborted && sessionScope(client.getQueryData<CurrentUser | null>(currentUserKey)) === scope.current;
  return { pending, downloadId, error, downloadError, reset: () => setError(null),
    upload: async (file: File) => {
      if (uploading.current || !sameSession()) return;
      uploading.current = true; setPending(true); setError(null);
      try {
        await uploadTicketAttachment(id, file, controller.current!.signal);
        if (!sameSession()) return;
        onUploaded();
        await client.invalidateQueries({ queryKey: ticketKeys.attachments(id) });
      } catch (failure) { if (sameSession()) setError(failure); }
      finally { uploading.current = false; if (sameSession()) setPending(false); }
    },
    download: async (attachment: TicketAttachment) => {
      if (downloading.current || !sameSession()) return;
      downloading.current = true; setDownloadId(attachment.id); setDownloadError(null);
      try {
        const blob = await downloadTicketAttachment(id, attachment.id, controller.current!.signal);
        if (!sameSession()) return;
        const url = URL.createObjectURL(blob);
        try {
          const anchor = document.createElement('a'); anchor.href = url; anchor.download = attachment.originalFileName;
          document.body.appendChild(anchor); anchor.click(); anchor.remove();
        } finally { setTimeout(() => URL.revokeObjectURL(url), 1000); }
      } catch (failure) { if (sameSession()) setDownloadError(failure); }
      finally { downloading.current = false; if (sameSession()) setDownloadId(null); }
    },
  };
}
