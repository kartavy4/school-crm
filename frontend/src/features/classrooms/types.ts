export interface ClassroomResponse {
  id: string;
  number: string;
  name: string | null;
  floor: number | null;
  description: string | null;
  createdAt: string;
  updatedAt: string | null;
}

export interface ClassroomRequest {
  number: string;
  name: string | null;
  floor: number | null;
  description: string | null;
}

export interface ClassroomListQuery { page: number; pageSize: number; search?: string }
export interface ClassroomPage { items: ClassroomResponse[]; page: number; pageSize: number; totalCount: number }
export type ClassroomOperation = { kind: 'create'; request: ClassroomRequest }
  | { kind: 'update'; id: string; request: ClassroomRequest };

export const classroomLimits = { number: 32, name: 200, description: 2000 } as const;
