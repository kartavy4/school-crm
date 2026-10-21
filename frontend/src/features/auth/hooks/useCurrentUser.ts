import { queryOptions, useQuery } from '@tanstack/react-query';
import { getCurrentUser } from '../api/auth';

export const currentUserKey = ['auth', 'current-user'] as const;

export const currentUserOptions = queryOptions({
  queryKey: currentUserKey,
  queryFn: ({ signal }) => getCurrentUser(signal),
  staleTime: 0,
  retry: false,
  refetchInterval: false,
  refetchOnMount: false,
  networkMode: 'always',
});

export function useCurrentUser() {
  return useQuery(currentUserOptions);
}
