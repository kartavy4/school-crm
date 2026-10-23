import { useEffect, useRef } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { currentUserKey } from '../../auth/hooks/useCurrentUser';
import type { CurrentUser } from '../../auth/types';
import { createMaintenance, listMaintenance } from '../api/equipment';
import type { CreateMaintenanceRecordRequest, MaintenanceListQuery } from '../maintenanceTypes';
import { useEquipmentAccessError } from './useEquipment';

export const maintenanceKeys = {
  equipment: (id: string) => ['equipment', 'maintenance', id] as const,
  list: (id: string, params: MaintenanceListQuery) => ['equipment', 'maintenance', id, params] as const,
};

export function useMaintenance(id: string, params: MaintenanceListQuery) {
  const accessError = useEquipmentAccessError();
  const query = useQuery({ queryKey: maintenanceKeys.list(id, params), queryFn: ({ signal }) => listMaintenance(id, params, signal),
    retry: false, staleTime: 0, gcTime: 0, refetchInterval: false, refetchOnWindowFocus: false, refetchOnReconnect: false });
  useEffect(() => { if (query.error) void accessError(query.error); }, [query.error, accessError]);
  return query;
}

export function useCreateMaintenance(id: string, onSuccess: () => void) {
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
    mutationFn: (request: CreateMaintenanceRecordRequest) => createMaintenance(id, request, controller.current!.signal),
    onSuccess: () => {
      if (controller.current?.signal.aborted) return;
      const session = client.getQueryData<CurrentUser | null>(currentUserKey);
      if (!session?.roles.includes('Admin') || session.mustChangePassword || session.id !== identity.current) return;
      void client.invalidateQueries({ queryKey: maintenanceKeys.equipment(id) });
      onSuccess();
    },
    onError: async error => { if (!controller.current?.signal.aborted) await accessError(error); },
    onSettled: () => { active.current = false; },
  });
  return { ...mutation, submit: (request: CreateMaintenanceRecordRequest) => {
    if (active.current) return;
    active.current = true;
    mutation.mutate(request);
  } };
}
