import { useCallback, useEffect, useRef } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { currentUserKey } from '../../auth/hooks/useCurrentUser';
import { clearPrivateQueries } from '../../auth/hooks/useAuthMutations';
import type { CurrentUser } from '../../auth/types';
import { getEquipment, listEquipment, changeEquipment } from '../api/equipment';
import { EquipmentApiError } from '../api/errors';
import type { EquipmentListQuery, EquipmentOperation } from '../types';

export const equipmentKeys = {
  all: ['equipment'] as const,
  list: (params: EquipmentListQuery) => ['equipment', 'list', params] as const,
  detail: (id: string) => ['equipment', 'detail', id] as const,
};

export function useEquipmentAccessError() {
  const client = useQueryClient();
  return useCallback(async (error: unknown) => {
    if (!(error instanceof EquipmentApiError)) return;
    if (error.status === 401) {
      await clearPrivateQueries(client);
      client.setQueryData(currentUserKey, null);
    } else if (error.passwordChangeRequired) await client.invalidateQueries({ queryKey: currentUserKey });
  }, [client]);
}

export function useEquipmentList(params: EquipmentListQuery) {
  const query = useQuery({ queryKey: equipmentKeys.list(params), queryFn: ({ signal }) => listEquipment(params, signal),
    retry: false, refetchInterval: false, gcTime: 0 });
  const accessError = useEquipmentAccessError();
  useEffect(() => { if (query.error) void accessError(query.error); }, [query.error, accessError]);
  return query;
}

export function useEquipment(id: string) {
  const query = useQuery({ queryKey: equipmentKeys.detail(id), queryFn: ({ signal }) => getEquipment(id, signal),
    retry: false, staleTime: 0, refetchOnMount: 'always', refetchInterval: false, refetchOnWindowFocus: false, refetchOnReconnect: false, gcTime: 0 });
  const accessError = useEquipmentAccessError();
  useEffect(() => { if (query.error) void accessError(query.error); }, [query.error, accessError]);
  return query;
}

export function useEquipmentOperation(onSuccess: () => void) {
  const client = useQueryClient();
  const accessError = useEquipmentAccessError();
  const identity = useRef(client.getQueryData<CurrentUser | null>(currentUserKey)?.id);
  const controller = useRef<AbortController | null>(null);
  const active = useRef(false);
  useEffect(() => {
    const current = new AbortController();
    controller.current = current;
    return () => { current.abort(); };
  }, []);
  const mutation = useMutation({
    retry: false, gcTime: 0, networkMode: 'always',
    mutationFn: async (operation: EquipmentOperation) => {
      await changeEquipment(operation, controller.current!.signal);
    },
    onSuccess: (_, operation) => {
      if (controller.current?.signal.aborted) return;
      const session = client.getQueryData<CurrentUser | null>(currentUserKey);
      if (!session?.roles.includes('Admin') || session.mustChangePassword || session.id !== identity.current) return;
      if (operation.kind === 'delete') client.removeQueries({ queryKey: equipmentKeys.detail(operation.id), exact: true });
      void client.invalidateQueries({ queryKey: equipmentKeys.all });
      onSuccess();
    },
    onError: async error => { if (!controller.current?.signal.aborted) await accessError(error); },
    onSettled: () => { active.current = false; },
  });
  return { ...mutation, submit: (operation: EquipmentOperation) => {
    if (active.current) return;
    active.current = true;
    mutation.mutate(operation);
  } };
}
