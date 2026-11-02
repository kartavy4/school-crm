import { useEffect, useRef } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { currentUserKey, useCurrentUser } from '../../auth/hooks/useCurrentUser';
import { clearPrivateQueries } from '../../auth/hooks/useAuthMutations';
import type { CurrentUser } from '../../auth/types';
import { changeWorkTaskStatus, createWorkTask, getWorkTask, listWorkTasks, taskAssignees, taskEquipment } from '../api/workTasks';
import { WorkTasksApiError } from '../api/errors';
import type { ChangeTaskStatus, CreateWorkTask, TaskListQuery, TaskLookupQuery, TaskPage, TaskPerson, TaskEquipment, WorkTaskDetail } from '../types';

export const taskIdentity = (user: CurrentUser | null | undefined) => user ? `${user.id}:${[...user.roles].sort().join(',')}:${user.mustChangePassword}` : 'anonymous';
export const workTaskKeys = {
  lists: ['work-tasks', 'list'] as const,
  list: (params: TaskListQuery, identity: string) => ['work-tasks', 'list', identity, params] as const,
  detail: (id: string, identity: string) => ['work-tasks', 'detail', identity, id] as const,
  lookup: (kind: string, params: TaskLookupQuery, identity: string) => ['work-tasks', kind, identity, params] as const,
};
const queryOptions = { retry: false, gcTime: 0, refetchInterval: false, refetchOnWindowFocus: false, refetchOnReconnect: false } as const;
function useTaskAccess(error: unknown) {
  const client = useQueryClient();
  useEffect(() => {
    if (!(error instanceof WorkTasksApiError)) return;
    let active = true;
    const identity = taskIdentity(client.getQueryData<CurrentUser | null>(currentUserKey));
    if (error.status === 401) void clearPrivateQueries(client).then(() => {
      if (active && taskIdentity(client.getQueryData<CurrentUser | null>(currentUserKey)) === identity) client.setQueryData(currentUserKey, null);
    });
    else if (error.passwordChangeRequired) void client.invalidateQueries({ queryKey: currentUserKey });
    return () => { active = false; };
  }, [client, error]);
}
export function useWorkTasks(params: TaskListQuery) {
  const identity = taskIdentity(useCurrentUser().data);
  const query = useQuery({ ...queryOptions, staleTime: 0, refetchOnWindowFocus: 'always', refetchOnReconnect: 'always', queryKey: workTaskKeys.list(params, identity), queryFn: ({ signal }) => listWorkTasks(params, signal) });
  useTaskAccess(query.error); return query;
}
export function useWorkTask(id: string, automaticRefresh = true) {
  const identity = taskIdentity(useCurrentUser().data);
  const query = useQuery({ ...queryOptions, staleTime: 0, refetchOnMount: 'always', refetchOnWindowFocus: automaticRefresh ? 'always' : false, refetchOnReconnect: automaticRefresh ? 'always' : false, queryKey: workTaskKeys.detail(id, identity), queryFn: ({ signal }) => getWorkTask(id, signal) });
  useTaskAccess(query.error); return query;
}
export function useTaskLookup(kind: 'assignees' | 'equipment', params: TaskLookupQuery) {
  const identity = taskIdentity(useCurrentUser().data);
  const query = useQuery<TaskPage<TaskPerson | TaskEquipment>>({ ...queryOptions, queryKey: workTaskKeys.lookup(kind, params, identity),
    queryFn: ({ signal }) => kind === 'assignees' ? taskAssignees(params, signal) : taskEquipment(params, signal) });
  useTaskAccess(query.error); return query;
}
export function useCreateWorkTask(onCreated: (value: WorkTaskDetail) => void) {
  const client = useQueryClient();
  const identity = useRef(taskIdentity(client.getQueryData<CurrentUser | null>(currentUserKey)));
  const controller = useRef<AbortController | null>(null);
  const active = useRef(false);
  useEffect(() => { const current = new AbortController(); controller.current = current; return () => current.abort(); }, []);
  const sameSession = () => !controller.current?.signal.aborted && taskIdentity(client.getQueryData<CurrentUser | null>(currentUserKey)) === identity.current;
  const mutation = useMutation({ retry: false, gcTime: 0, networkMode: 'always',
    mutationFn: async (request: CreateWorkTask) => {
      const result = await createWorkTask(request, controller.current!.signal);
      if (!sameSession()) return;
      // Invalidate only this Manager's created lists, including the server totalCount.
      void client.invalidateQueries({ queryKey: workTaskKeys.lists, predicate: q => q.queryKey[2] === identity.current && (q.queryKey[3] as TaskListQuery)?.scope === 'created' });
      // A Manager+Admin can assign to themselves.
      if (result.assignedTo.id === client.getQueryData<CurrentUser | null>(currentUserKey)?.id)
        void client.invalidateQueries({ queryKey: workTaskKeys.lists, predicate: q => q.queryKey[2] === identity.current && (q.queryKey[3] as TaskListQuery)?.scope === 'assigned' });
      onCreated(result);
    },
    onError: async error => {
      if (!sameSession() || !(error instanceof WorkTasksApiError)) return;
      if (error.status === 401) { await clearPrivateQueries(client); if (sameSession()) client.setQueryData(currentUserKey, null); }
      else if (error.passwordChangeRequired) await client.invalidateQueries({ queryKey: currentUserKey });
    },
    onSettled: () => { active.current = false; },
  });
  return { ...mutation, submit: (request: CreateWorkTask) => {
    const user = client.getQueryData<CurrentUser | null>(currentUserKey);
    if (active.current || !sameSession() || !user?.roles.includes('Manager') || user.mustChangePassword) return;
    active.current = true; mutation.mutate(request);
  } };
}

export function useWorkTaskStatus(onSaved: () => void, onFailure: (error: unknown) => void) {
  const client = useQueryClient();
  const identity = useRef(taskIdentity(client.getQueryData<CurrentUser | null>(currentUserKey)));
  const controller = useRef<AbortController | null>(null);
  const active = useRef(false);
  useEffect(() => { const current = new AbortController(); controller.current = current; return () => current.abort(); }, []);
  const sameSession = () => !controller.current?.signal.aborted && taskIdentity(client.getQueryData<CurrentUser | null>(currentUserKey)) === identity.current;
  const mutation = useMutation({ retry: false, gcTime: 0, networkMode: 'always',
    mutationFn: async (request: ChangeTaskStatus) => {
      const result = await changeWorkTaskStatus(request, controller.current!.signal);
      if (!sameSession()) return;
      client.setQueryData(workTaskKeys.detail(request.id, identity.current), result);
      void client.invalidateQueries({ queryKey: workTaskKeys.lists, predicate: q => q.queryKey[2] === identity.current });
      onSaved();
    },
    onError: async error => {
      if (!sameSession()) return;
      onFailure(error);
      if (!(error instanceof WorkTasksApiError)) return;
      if (error.status === 401) { await clearPrivateQueries(client); if (sameSession()) client.setQueryData(currentUserKey, null); }
      else if (error.passwordChangeRequired) await client.invalidateQueries({ queryKey: currentUserKey });
    },
    onSettled: () => { active.current = false; },
  });
  return { ...mutation, submit: (request: ChangeTaskStatus) => {
    const user = client.getQueryData<CurrentUser | null>(currentUserKey);
    if (active.current || !sameSession() || !user?.roles.includes('Admin') || user.mustChangePassword) return;
    active.current = true; mutation.mutate(request);
  } };
}
