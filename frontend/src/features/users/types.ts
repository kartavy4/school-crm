export type StaffRole = 'Teacher' | 'Manager';
export type UserRole = StaffRole | 'Admin';

export interface UserResponse {
  id: string;
  userName: string;
  displayName: string;
  roles: UserRole[];
  isActive: boolean;
  mustChangePassword: boolean;
  createdAt: string;
  updatedAt: string | null;
}

export interface UserListQuery {
  page: number;
  pageSize: number;
  search?: string;
  role?: StaffRole;
  isActive?: boolean;
}

export interface UserPage {
  items: UserResponse[];
  page: number;
  pageSize: number;
  totalCount: number;
}

export interface UserProfileRequest {
  userName: string;
  displayName: string;
}

export interface CreateUserRequest extends UserProfileRequest {
  roles: StaffRole[];
}

export interface TemporaryPasswordResponse {
  user: UserResponse;
  temporaryPassword: string;
}

export type UserOperation =
  | { kind: 'create'; request: CreateUserRequest }
  | { kind: 'update'; id: string; request: UserProfileRequest }
  | { kind: 'roles'; id: string; request: { roles: StaffRole[] } }
  | { kind: 'disable' | 'enable' | 'reset-password'; id: string };
