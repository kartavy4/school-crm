export interface CurrentUser {
  id: string;
  userName: string;
  displayName: string;
  roles: string[];
}

export interface LoginRequest {
  userName: string;
  password: string;
}
