import axios from 'axios';
import { apiClient } from '../../../api/client';
import type { ChangePasswordRequest, CurrentUser, LoginRequest } from '../types';

interface CsrfToken {
  requestToken: string;
  headerName: string;
}

export async function getCurrentUser(signal?: AbortSignal): Promise<CurrentUser | null> {
  try {
    const { data } = await apiClient.get<CurrentUser>('/auth/me', { signal });
    return data;
  } catch (error) {
    if (axios.isAxiosError(error) && error.response?.status === 401) return null;
    throw error;
  }
}

export async function csrfHeaders(signal?: AbortSignal) {
  // Tokens are identity-bound. Fetch for every action, including after login/logout;
  // never cache an anonymous token for use by an authenticated user.
  const { data } = await apiClient.get<CsrfToken>('/auth/csrf', { signal });
  return { [data.headerName]: data.requestToken };
}

export async function login(request: LoginRequest): Promise<CurrentUser> {
  const headers = await csrfHeaders();
  const { data } = await apiClient.post<CurrentUser>('/auth/login', request, { headers });
  return data;
}

export async function logout(): Promise<void> {
  try {
    const headers = await csrfHeaders();
    await apiClient.post('/auth/logout', undefined, { headers });
  } catch (error) {
    // An expired session is already logged out. Other failures must remain visible.
    if (axios.isAxiosError(error) && error.response?.status === 401) return;
    throw error;
  }
}

export async function changeRequiredPassword(request: ChangePasswordRequest): Promise<void> {
  const headers = await csrfHeaders();
  await apiClient.post('/auth/change-password', request, { headers });
}
