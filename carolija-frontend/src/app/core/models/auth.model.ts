export interface AuthUser {
  id: string;
  email: string;
  firstName: string;
  lastName: string;
  avatarUrl?: string | null;
  hasPassword: boolean;
  hasGoogleLogin: boolean;
  createdAt: string;
  roles: string[];
}

export interface AuthResponse {
  token: string;
  expiration: string;
  refreshToken: string;
  refreshTokenExpiration: string;
  user: AuthUser;
}

export interface PublicAuthConfig {
  turnstileSiteKey?: string | null;
  googleClientId?: string | null;
}

export interface LoginRequest {
  email: string;
  password: string;
  turnstileToken: string;
}

export interface RegisterRequest extends LoginRequest {
  firstName?: string;
  lastName?: string;
}
