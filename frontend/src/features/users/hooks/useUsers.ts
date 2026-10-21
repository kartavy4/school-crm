import { useCallback, useEffect, useRef } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { currentUserKey } from '../../auth/hooks/useCurrentUser';
import { clearPrivateQueries } from '../../auth/hooks/useAuthMutations';
import type { CurrentUser } from '../../auth/types';
import { getUser, listUsers, performUserOperation } from '../api/users';
import { UsersApiError } from '../api/errors';
import type { TemporaryPasswordResponse, UserListQuery, UserOperation } from '../types';

export const userKeys = {
  all: ['users'] as const,
  list: (params: UserListQuery) => ['users', 'list', params] as const,
  detail: (id: string) => ['users', 'detail', id] as const,
};

function useAccessError() {
  const client = useQueryClient();
  return useCallback(async (error: unknown) => {
    if (!(error instanceof UsersApiError)) return;
    if (error.status === 401) {
      await clearPrivateQueries(client);
      client.setQueryData(currentUserKey, null);
    } else if (error.passwordChangeRequired) {
      // /me remains the only source of identity and the required-password flag.
      await client.invalidateQueries({ queryKey: currentUserKey });
    }
  }, [client]);
}

export function useUsers(params: UserListQuery) {
  const query = useQuery({ queryKey: userKeys.list(params), queryFn: ({ signal }) => listUsers(params, signal),
    retry: false, refetchInterval: false, gcTime: 0 });
  const accessError = useAccessError();
  useEffect(() => { if (query.error) void accessError(query.error); }, [query.error, accessError]);
  return query;
}

export function useUser(id: string) {
  const query = useQuery({ queryKey: userKeys.detail(id), queryFn: ({ signal }) => getUser(id, signal),
    retry: false, refetchInterval: false, refetchOnWindowFocus: false, refetchOnReconnect: false, gcTime: 0 });
  const accessError = useAccessError();
  useEffect(() => { if (query.error) void accessError(query.error); }, [query.error, accessError]);
  return query;
}

export function useUserOperation(receivePassword: (value: TemporaryPasswordResponse) => void, onDone: () => void) {
  const client = useQueryClient();
  const accessError = useAccessError();
  const controller = useRef<AbortController | null>(null);
  const active = useRef(false);
  useEffect(() => {
    const current = new AbortController();
    controller.current = current;
    return () => { current.abort(); };
  }, []);
  const mutation = useMutation({
    retry: false, gcTime: 0, networkMode: 'always',
    mutationFn: async (operation: UserOperation): Promise<void> => {
      const signal = controller.current!.signal;
      const identity = client.getQueryData<CurrentUser | null>(currentUserKey)?.id;
      await performUserOperation(operation, signal, response => {
        const session = client.getQueryData<CurrentUser | null>(currentUserKey);
        if (!signal.aborted && session && session.id === identity && session.roles.includes('Admin') && !session.mustChangePassword) {
          receivePassword(response);
        }
      });
    },
    onSuccess: () => {
      if (controller.current?.signal.aborted) return;
      // Invalidating only public DTO queries never stores the create/reset response.
      void client.invalidateQueries({ queryKey: userKeys.all });
      onDone();
    },
    onError: async error => {
      if (!controller.current?.signal.aborted) await accessError(error);
    },
    onSettled: () => { active.current = false; },
  });
  return { ...mutation, submit: (operation: UserOperation) => {
    // A synchronous guard also covers two submissions in the same render frame.
    if (active.current) return;
    active.current = true;
    mutation.mutate(operation);
  } };
}
