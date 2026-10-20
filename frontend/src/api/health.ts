import axios from 'axios';
import { apiClient } from './client';

export type ServiceStatus = 'healthy' | 'unhealthy';

interface HealthResponse {
  serviceStatus: ServiceStatus;
  checks?: { postgresql?: ServiceStatus };
}

export async function getApiStatus(): Promise<ServiceStatus> {
  const { data } = await apiClient.get<HealthResponse>('/health/live');
  if (data.serviceStatus !== 'healthy') throw new Error('Не удалось проверить API.');
  return 'healthy';
}

export async function getDatabaseStatus(): Promise<ServiceStatus> {
  try {
    const { data } = await apiClient.get<HealthResponse>('/health/ready');
    if (data.serviceStatus !== 'healthy' || data.checks?.postgresql !== 'healthy') {
      throw new Error('Не удалось проверить базу данных.');
    }
    return 'healthy';
  } catch (error) {
    if (axios.isAxiosError<HealthResponse>(error) && error.response?.status === 503
      && error.response.data.checks?.postgresql === 'unhealthy') {
      return 'unhealthy';
    }
    throw new Error('Состояние базы данных неизвестно: проверка недоступна.');
  }
}
