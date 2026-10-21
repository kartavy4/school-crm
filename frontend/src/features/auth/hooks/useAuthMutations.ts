import { useMutation, useQueryClient, type QueryClient } from '@tanstack/react-query';
import { changeRequiredPassword, login, logout } from '../api/auth';
import { currentUserKey, currentUserOptions } from './useCurrentUser';

export async function clearPrivateQueries(client: QueryClient) {
  // Cancel before removing so an old response cannot repopulate a previous user's cache.
  await client.cancelQueries();
  client.removeQueries({ predicate: query => query.queryKey[0] !== currentUserKey[0]
    || query.queryKey[1] !== currentUserKey[1] });
}

export function useLogin() {
  const client = useQueryClient();
  return useMutation({
    mutationFn: login,
    retry: false,
    gcTime: 0,
    networkMode: 'always',
    onMutate: () => client.cancelQueries(),
    onSuccess: async () => {
      await clearPrivateQueries(client);
      // /me is the single source of session state, including after a successful POST.
      const user = await client.fetchQuery(currentUserOptions);
      if (!user) throw new Error('Session was not confirmed after login.');
    },
  });
}

export function useLogout() {
  const client = useQueryClient();
  return useMutation({
    mutationFn: logout,
    retry: false,
    gcTime: 0,
    networkMode: 'always',
    onSuccess: async () => {
      await clearPrivateQueries(client);
      client.setQueryData(currentUserKey, null);
    },
  });
}

export function useRequiredPasswordChange() {
  const client = useQueryClient();
  return useMutation({
    mutationFn: changeRequiredPassword,
    retry: false,
    gcTime: 0,
    networkMode: 'always',
    onSuccess: async () => {
      await clearPrivateQueries(client);
      client.setQueryData(currentUserKey, null);
    },
  });
}
