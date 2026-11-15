import { useEffect } from 'react';
import { useQuery, useQueryClient } from '@tanstack/react-query';
import { currentUserKey, useCurrentUser } from '../../auth/hooks/useCurrentUser';
import { clearPrivateQueries } from '../../auth/hooks/useAuthMutations';
import type { CurrentUser } from '../../auth/types';
import { getAdminDashboard, getAdminHistory, getAdminWork, getManagerDashboard, getTeacherDashboard } from '../api/dashboard';
import { DashboardApiError } from '../api/errors';
import type { DashboardHistoryQuery, DashboardWorkQuery } from '../types';

// The cache of a panel belongs to one session only: the identity is part of every key.
export const dashboardIdentity = (user: CurrentUser | null | undefined) =>
  user ? `${user.id}:${[...user.roles].sort().join(',')}:${user.mustChangePassword}` : 'anonymous';

export const dashboardKeys = {
  all: ['dashboard'] as const,
  admin: (identity: string) => ['dashboard', 'admin', identity] as const,
  work: (params: DashboardWorkQuery, identity: string) => ['dashboard', 'work', identity, params] as const,
  history: (params: DashboardHistoryQuery, identity: string) => ['dashboard', 'history', identity, params] as const,
  manager: (identity: string) => ['dashboard', 'manager', identity] as const,
  teacher: (identity: string) => ['dashboard', 'teacher', identity] as const,
};

const queryOptions = { retry: false, gcTime: 0, refetchInterval: false, refetchOnWindowFocus: 'always', refetchOnReconnect: 'always' } as const;

function useDashboardAccess(error: unknown) {
  const client = useQueryClient();
  useEffect(() => {
    if (!(error instanceof DashboardApiError)) return;
    let active = true;
    const identity = dashboardIdentity(client.getQueryData<CurrentUser | null>(currentUserKey));
    if (error.status === 401) void clearPrivateQueries(client).then(() => {
      if (active && dashboardIdentity(client.getQueryData<CurrentUser | null>(currentUserKey)) === identity)
        client.setQueryData(currentUserKey, null);
    });
    else if (error.passwordChangeRequired) void client.invalidateQueries({ queryKey: currentUserKey });
    return () => { active = false; };
  }, [client, error]);
}

export function useAdminDashboard() {
  const identity = dashboardIdentity(useCurrentUser().data);
  const query = useQuery({ ...queryOptions, queryKey: dashboardKeys.admin(identity), queryFn: ({ signal }) => getAdminDashboard(signal) });
  useDashboardAccess(query.error); return query;
}
export function useAdminWork(params: DashboardWorkQuery) {
  const identity = dashboardIdentity(useCurrentUser().data);
  const query = useQuery({ ...queryOptions, queryKey: dashboardKeys.work(params, identity), queryFn: ({ signal }) => getAdminWork(params, signal) });
  useDashboardAccess(query.error); return query;
}
export function useAdminHistory(params: DashboardHistoryQuery) {
  const identity = dashboardIdentity(useCurrentUser().data);
  const query = useQuery({ ...queryOptions, queryKey: dashboardKeys.history(params, identity), queryFn: ({ signal }) => getAdminHistory(params, signal) });
  useDashboardAccess(query.error); return query;
}
export function useManagerDashboard() {
  const identity = dashboardIdentity(useCurrentUser().data);
  const query = useQuery({ ...queryOptions, queryKey: dashboardKeys.manager(identity), queryFn: ({ signal }) => getManagerDashboard(signal) });
  useDashboardAccess(query.error); return query;
}
export function useTeacherDashboard() {
  const identity = dashboardIdentity(useCurrentUser().data);
  const query = useQuery({ ...queryOptions, queryKey: dashboardKeys.teacher(identity), queryFn: ({ signal }) => getTeacherDashboard(signal) });
  useDashboardAccess(query.error); return query;
}
