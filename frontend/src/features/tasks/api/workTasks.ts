import axios from 'axios';
import { apiClient } from '../../../api/client';
import { csrfHeaders } from '../../auth/api/auth';
import type { CancelWorkTask, ChangeTaskStatus, CreateWorkTask, ManageWorkTask, TaskActivityQuery, TaskComment, TaskCommentPage, TaskEquipment, TaskHistoryPage, TaskListQuery, TaskLookupQuery, TaskPage, TaskPerson, WorkTaskDetail, WorkTaskItem } from '../types';
import { safeTaskError, WorkTasksApiError } from './errors';

async function read<T>(path: string, params: TaskListQuery | TaskLookupQuery | TaskActivityQuery | undefined, signal: AbortSignal) {
  try { return (await apiClient.get<T>(`/work-tasks${path}`, { params, signal })).data; }
  catch (error) { if (axios.isCancel(error)) throw error; throw safeTaskError(error); }
}
export const listWorkTasks = (params: TaskListQuery, signal: AbortSignal) => read<TaskPage<WorkTaskItem>>('', params, signal);
export const getWorkTask = (id: string, signal: AbortSignal) => read<WorkTaskDetail>(`/${id}`, undefined, signal);
export const taskAssignees = (params: TaskLookupQuery, signal: AbortSignal) => read<TaskPage<TaskPerson>>('/assignees', params, signal);
export const taskEquipment = (params: TaskLookupQuery, signal: AbortSignal) => read<TaskPage<TaskEquipment>>('/equipment', params, signal);
export async function createWorkTask(body: CreateWorkTask, signal: AbortSignal) {
  try {
    const headers = await csrfHeaders(signal);
    const response = await apiClient.post<WorkTaskDetail>('/work-tasks', {
      title: body.title, description: body.description, assignedToId: body.assignedToId,
      priority: body.priority, dueDate: body.dueDate, equipmentId: body.equipmentId,
    }, { headers, signal });
    if (response.status !== 201) throw new WorkTasksApiError();
    return response.data;
  } catch (error) {
    if (axios.isCancel(error) || error instanceof WorkTasksApiError) throw error;
    throw safeTaskError(error);
  }
}

export async function changeWorkTaskStatus(body: ChangeTaskStatus, signal: AbortSignal) {
  try {
    const headers = await csrfHeaders(signal);
    const response = await apiClient.put<WorkTaskDetail>(`/work-tasks/${body.id}/status`, {
      status: body.status, version: body.version,
    }, { headers, signal });
    if (response.status !== 200) throw new WorkTasksApiError();
    return response.data;
  } catch (error) {
    if (axios.isCancel(error) || error instanceof WorkTasksApiError) throw error;
    throw safeTaskError(error);
  }
}

// The manager controls exactly three fields; the expected version protects the concurrent change.
export async function updateWorkTaskManagement(body: ManageWorkTask, signal: AbortSignal) {
  try {
    const headers = await csrfHeaders(signal);
    const response = await apiClient.put<WorkTaskDetail>(`/work-tasks/${body.id}/management`, {
      priority: body.priority, dueDate: body.dueDate, assignedToId: body.assignedToId, version: body.version,
    }, { headers, signal });
    if (response.status !== 200) throw new WorkTasksApiError();
    return response.data;
  } catch (error) {
    if (axios.isCancel(error) || error instanceof WorkTasksApiError) throw error;
    throw safeTaskError(error);
  }
}

export async function cancelWorkTask(body: CancelWorkTask, signal: AbortSignal) {
  try {
    const headers = await csrfHeaders(signal);
    const response = await apiClient.post<WorkTaskDetail>(`/work-tasks/${body.id}/cancel`, { version: body.version }, { headers, signal });
    if (response.status !== 200) throw new WorkTasksApiError();
    return response.data;
  } catch (error) {
    if (axios.isCancel(error) || error instanceof WorkTasksApiError) throw error;
    throw safeTaskError(error);
  }
}

export const listTaskComments = (id: string, params: TaskActivityQuery, signal: AbortSignal) =>
  read<TaskCommentPage>(`/${id}/comments`, params, signal);
export const listTaskHistory = (id: string, params: TaskActivityQuery, signal: AbortSignal) =>
  read<TaskHistoryPage>(`/${id}/history`, params, signal);

export async function addTaskComment(id: string, text: string, signal: AbortSignal) {
  try {
    const headers = await csrfHeaders(signal);
    const response = await apiClient.post<TaskComment>(`/work-tasks/${id}/comments`, { text }, { headers, signal });
    if (response.status !== 201) throw new WorkTasksApiError();
    return response.data;
  } catch (error) {
    if (axios.isCancel(error) || error instanceof WorkTasksApiError) throw error;
    throw safeTaskError(error);
  }
}
