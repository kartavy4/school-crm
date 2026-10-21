export interface CurrentUser {
  id: string;
  userName: string;
  displayName: string;
  roles: string[];
  mustChangePassword: boolean;
}

export interface LoginRequest {
  userName: string;
  password: string;
}

export interface ChangePasswordRequest {
  currentPassword: string;
  newPassword: string;
}
