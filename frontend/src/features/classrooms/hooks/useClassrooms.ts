import { useCallback, useEffect, useRef } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { currentUserKey } from '../../auth/hooks/useCurrentUser';
import { clearPrivateQueries } from '../../auth/hooks/useAuthMutations';
import type { CurrentUser } from '../../auth/types';
import { getClassroom, listClassrooms, saveClassroom } from '../api/classrooms';
import { ClassroomsApiError } from '../api/errors';
import type { ClassroomListQuery, ClassroomOperation } from '../types';

export const classroomKeys = {
  all: ['classrooms'] as const,
  list: (params: ClassroomListQuery) => ['classrooms', 'list', params] as const,
  detail: (id: string) => ['classrooms', 'detail', id] as const,
};

function useAccessError() {
  const client = useQueryClient();
  return useCallback(async (error: unknown) => {
    if (!(error instanceof ClassroomsApiError)) return;
    if (error.status === 401) {
      await clearPrivateQueries(client);
      client.setQueryData(currentUserKey, null);
    } else if (error.passwordChangeRequired) await client.invalidateQueries({ queryKey: currentUserKey });
  }, [client]);
}

export function useClassrooms(params: ClassroomListQuery) {
  const query = useQuery({ queryKey: classroomKeys.list(params), queryFn: ({ signal }) => listClassrooms(params, signal),
    retry: false, refetchInterval: false, gcTime: 0 });
  const accessError = useAccessError();
  useEffect(() => { if (query.error) void accessError(query.error); }, [query.error, accessError]);
  return query;
}

export function useClassroom(id: string) {
  const query = useQuery({ queryKey: classroomKeys.detail(id), queryFn: ({ signal }) => getClassroom(id, signal),
    retry: false, refetchInterval: false, refetchOnWindowFocus: false, refetchOnReconnect: false, gcTime: 0 });
  const accessError = useAccessError();
  useEffect(() => { if (query.error) void accessError(query.error); }, [query.error, accessError]);
  return query;
}

export function useSaveClassroom(onSuccess: () => void) {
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
    mutationFn: async (operation: ClassroomOperation) => {
      await saveClassroom(operation, controller.current!.signal);
    },
    onSuccess: () => {
      if (controller.current?.signal.aborted) return;
      const session = client.getQueryData<CurrentUser | null>(currentUserKey);
      if (!session?.roles.includes('Admin') || session.mustChangePassword) return;
      void client.invalidateQueries({ queryKey: classroomKeys.all });
      onSuccess();
    },
    onError: async error => { if (!controller.current?.signal.aborted) await accessError(error); },
    onSettled: () => { active.current = false; },
  });
  return { ...mutation, submit: (operation: ClassroomOperation) => {
    if (active.current) return;
    active.current = true;
    mutation.mutate(operation);
  } };
}
