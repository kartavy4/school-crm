import { useEffect, useRef } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { currentUserKey, useCurrentUser } from '../../auth/hooks/useCurrentUser';
import { clearPrivateQueries } from '../../auth/hooks/useAuthMutations';
import type { CurrentUser } from '../../auth/types';
import { addTaskComment, cancelWorkTask, changeWorkTaskStatus, createWorkTask, getWorkTask, listTaskComments, listTaskHistory, listWorkTasks, taskAssignees, taskEquipment, updateWorkTaskManagement } from '../api/workTasks';
import { WorkTasksApiError } from '../api/errors';
import { dashboardKeys } from '../../dashboard/hooks/useDashboard';
import type { CancelWorkTask, ChangeTaskStatus, CreateWorkTask, ManageWorkTask, TaskActivityQuery, TaskListQuery, TaskLookupQuery, TaskPage, TaskPerson, TaskEquipment, WorkTaskDetail } from '../types';

export const taskIdentity = (user: CurrentUser | null | undefined) => user ? `${user.id}:${[...user.roles].sort().join(',')}:${user.mustChangePassword}` : 'anonymous';
export const workTaskKeys = {
  lists: ['work-tasks', 'list'] as const,
  list: (params: TaskListQuery, identity: string) => ['work-tasks', 'list', identity, params] as const,
  detail: (id: string, identity: string) => ['work-tasks', 'detail', identity, id] as const,
  lookup: (kind: string, params: TaskLookupQuery, identity: string) => ['work-tasks', kind, identity, params] as const,
  comments: (id: string, identity: string) => ['work-tasks', 'comments', identity, id] as const,
  history: (id: string, identity: string) => ['work-tasks', 'history', identity, id] as const,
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
      void client.invalidateQueries({ queryKey: dashboardKeys.all });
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

export function useWorkTaskStatus(onSaved: () => void, onFailure: (error: unknown) => void, onSettled?: () => void) {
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
      void client.invalidateQueries({ queryKey: workTaskKeys.history(request.id, identity.current) });
      void client.invalidateQueries({ queryKey: dashboardKeys.all });
      onSaved();
    },
    onError: async error => {
      if (!sameSession()) return;
      onFailure(error);
      if (!(error instanceof WorkTasksApiError)) return;
      if (error.status === 401) { await clearPrivateQueries(client); if (sameSession()) client.setQueryData(currentUserKey, null); }
      else if (error.passwordChangeRequired) await client.invalidateQueries({ queryKey: currentUserKey });
    },
    onSettled: () => { active.current = false; onSettled?.(); },
  });
  return { ...mutation, submit: (request: ChangeTaskStatus) => {
    const user = client.getQueryData<CurrentUser | null>(currentUserKey);
    if (active.current || !sameSession() || !user?.roles.includes('Admin') || user.mustChangePassword) return;
    active.current = true; mutation.mutate(request);
  } };
}

// Manager control of priority, deadline and assignee of an own assignment.
export function useWorkTaskManagement(onSaved: () => void, onFailure: (error: unknown) => void, onSettled?: () => void) {
  const client = useQueryClient();
  const identity = useRef(taskIdentity(client.getQueryData<CurrentUser | null>(currentUserKey)));
  const controller = useRef<AbortController | null>(null);
  const active = useRef(false);
  useEffect(() => { const current = new AbortController(); controller.current = current; return () => current.abort(); }, []);
  const sameSession = () => !controller.current?.signal.aborted && taskIdentity(client.getQueryData<CurrentUser | null>(currentUserKey)) === identity.current;
  const mutation = useMutation({ retry: false, gcTime: 0, networkMode: 'always',
    mutationFn: async (request: ManageWorkTask) => {
      const result = await updateWorkTaskManagement(request, controller.current!.signal);
      if (!sameSession()) return;
      client.setQueryData(workTaskKeys.detail(request.id, identity.current), result);
      void client.invalidateQueries({ queryKey: workTaskKeys.lists, predicate: q => q.queryKey[2] === identity.current });
      void client.invalidateQueries({ queryKey: workTaskKeys.history(request.id, identity.current) });
      void client.invalidateQueries({ queryKey: dashboardKeys.all });
      onSaved();
    },
    onError: async error => {
      if (!sameSession()) return;
      onFailure(error);
      if (!(error instanceof WorkTasksApiError)) return;
      if (error.status === 401) { await clearPrivateQueries(client); if (sameSession()) client.setQueryData(currentUserKey, null); }
      else if (error.passwordChangeRequired) await client.invalidateQueries({ queryKey: currentUserKey });
    },
    onSettled: () => { active.current = false; onSettled?.(); },
  });
  return { ...mutation, submit: (request: ManageWorkTask) => {
    const user = client.getQueryData<CurrentUser | null>(currentUserKey);
    if (active.current || !sameSession() || !user?.roles.includes('Manager') || user.mustChangePassword) return;
    active.current = true; mutation.mutate(request);
  } };
}

// Cancellation of an own active assignment.
export function useCancelWorkTask(onSaved: () => void, onFailure: (error: unknown) => void, onSettled?: () => void) {
  const client = useQueryClient();
  const identity = useRef(taskIdentity(client.getQueryData<CurrentUser | null>(currentUserKey)));
  const controller = useRef<AbortController | null>(null);
  const active = useRef(false);
  useEffect(() => { const current = new AbortController(); controller.current = current; return () => current.abort(); }, []);
  const sameSession = () => !controller.current?.signal.aborted && taskIdentity(client.getQueryData<CurrentUser | null>(currentUserKey)) === identity.current;
  const mutation = useMutation({ retry: false, gcTime: 0, networkMode: 'always',
    mutationFn: async (request: CancelWorkTask) => {
      const result = await cancelWorkTask(request, controller.current!.signal);
      if (!sameSession()) return;
      client.setQueryData(workTaskKeys.detail(request.id, identity.current), result);
      void client.invalidateQueries({ queryKey: workTaskKeys.lists, predicate: q => q.queryKey[2] === identity.current });
      void client.invalidateQueries({ queryKey: workTaskKeys.history(request.id, identity.current) });
      void client.invalidateQueries({ queryKey: dashboardKeys.all });
      onSaved();
    },
    onError: async error => {
      if (!sameSession()) return;
      onFailure(error);
      if (!(error instanceof WorkTasksApiError)) return;
      if (error.status === 401) { await clearPrivateQueries(client); if (sameSession()) client.setQueryData(currentUserKey, null); }
      else if (error.passwordChangeRequired) await client.invalidateQueries({ queryKey: currentUserKey });
    },
    onSettled: () => { active.current = false; onSettled?.(); },
  });
  return { ...mutation, submit: (request: CancelWorkTask) => {
    const user = client.getQueryData<CurrentUser | null>(currentUserKey);
    if (active.current || !sameSession() || !user?.roles.includes('Manager') || user.mustChangePassword) return;
    active.current = true; mutation.mutate(request);
  } };
}

export function useTaskComments(id: string, params: TaskActivityQuery) {
  const identity = taskIdentity(useCurrentUser().data);
  const query = useQuery({ ...queryOptions, staleTime: 0, queryKey: [...workTaskKeys.comments(id, identity), params.page, params.pageSize],
    queryFn: ({ signal }) => listTaskComments(id, params, signal) });
  useTaskAccess(query.error); return query;
}

export function useTaskHistory(id: string, params: TaskActivityQuery) {
  const identity = taskIdentity(useCurrentUser().data);
  const query = useQuery({ ...queryOptions, staleTime: 0, queryKey: [...workTaskKeys.history(id, identity), params.page, params.pageSize],
    queryFn: ({ signal }) => listTaskHistory(id, params, signal) });
  useTaskAccess(query.error); return query;
}

export function useAddTaskComment(id: string, onSuccess: () => void) {
  const client = useQueryClient();
  const identity = useRef(taskIdentity(client.getQueryData<CurrentUser | null>(currentUserKey)));
  const controller = useRef<AbortController | null>(null);
  const active = useRef(false);
  useEffect(() => { const current = new AbortController(); controller.current = current; return () => current.abort(); }, []);
  const sameSession = () => !controller.current?.signal.aborted && taskIdentity(client.getQueryData<CurrentUser | null>(currentUserKey)) === identity.current;
  const mutation = useMutation({ retry: false, gcTime: 0, networkMode: 'always',
    mutationFn: async (text: string) => { await addTaskComment(id, text, controller.current!.signal); },
    onSuccess: async () => {
      if (!sameSession()) return;
      onSuccess();
      // A comment never changes the assignment itself.
      await client.invalidateQueries({ queryKey: workTaskKeys.comments(id, identity.current) });
    },
    onError: async error => {
      if (!sameSession() || !(error instanceof WorkTasksApiError)) return;
      if (error.status === 401) { await clearPrivateQueries(client); if (sameSession()) client.setQueryData(currentUserKey, null); }
      else if (error.passwordChangeRequired) await client.invalidateQueries({ queryKey: currentUserKey });
    },
    onSettled: () => { active.current = false; },
  });
  return { ...mutation, submit: (text: string) => {
    const user = client.getQueryData<CurrentUser | null>(currentUserKey);
    if (active.current || !sameSession() || user?.mustChangePassword || !user?.roles.some(role => role === 'Admin' || role === 'Manager')) return;
    active.current = true; mutation.mutate(text);
  } };
}
