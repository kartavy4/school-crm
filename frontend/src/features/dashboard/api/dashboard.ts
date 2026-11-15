import axios from 'axios';
import { apiClient } from '../../../api/client';
import type { AdminDashboard, AuditHistoryPage, DashboardHistoryQuery, DashboardWorkQuery, ManagerDashboard, TeacherDashboard, UnifiedWorkPage } from '../types';
import { safeDashboardError } from './errors';

async function read<T>(path: string, params: Record<string, unknown> | undefined, signal: AbortSignal): Promise<T> {
  try { return (await apiClient.get<T>(path, { params, signal })).data; }
  catch (error) { if (axios.isCancel(error)) throw error; throw safeDashboardError(error); }
}

export function getAdminDashboard(signal: AbortSignal) {
  return read<AdminDashboard>('/dashboard/admin', undefined, signal);
}
export function getAdminWork(params: DashboardWorkQuery, signal: AbortSignal) {
  return read<UnifiedWorkPage>('/dashboard/admin/work', { ...params }, signal);
}
export function getAdminHistory(params: DashboardHistoryQuery, signal: AbortSignal) {
  return read<AuditHistoryPage>('/dashboard/admin/history', { ...params }, signal);
}
export function getManagerDashboard(signal: AbortSignal) {
  return read<ManagerDashboard>('/dashboard/manager', undefined, signal);
}
export function getTeacherDashboard(signal: AbortSignal) {
  return read<TeacherDashboard>('/dashboard/teacher', undefined, signal);
}
