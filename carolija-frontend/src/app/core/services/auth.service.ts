import { HttpClient } from '@angular/common/http';
import { Injectable, computed, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { Observable, finalize, shareReplay, tap, throwError } from 'rxjs';
import { jwtDecode } from 'jwt-decode';
import { apiBaseUrl } from '../config/api-config';
import { AuthResponse, AuthUser, LoginRequest, RegisterRequest } from '../models/auth.model';

const TOKEN_KEY = 'token';
const REFRESH_KEY = 'refreshToken';
const USER_KEY = 'user';
const ROLE_CLAIM = 'http://schemas.microsoft.com/ws/2008/06/identity/claims/role';
const NAME_CLAIM = 'http://schemas.xmlsoap.org/ws/2005/05/identity/claims/name';

@Injectable({ providedIn: 'root' })
export class AuthService {
  private http = inject(HttpClient);
  private router = inject(Router);
  private apiUrl = `${apiBaseUrl}/api/auth`;
  private refreshInFlight$?: Observable<AuthResponse>;

  private readonly token = signal<string | null>(localStorage.getItem(TOKEN_KEY));
  private readonly userState = signal<AuthUser | null>(this.readStoredUser());

  /** Prijavljeni korisnik (ili null). */
  readonly user = this.userState.asReadonly();
  readonly isAuthenticated = computed(() => !!this.token() && (!!this.getRefreshToken() || !this.isTokenExpired(this.token())));
  readonly isAdminUser = computed(() => this.rolesFrom(this.token(), this.userState()).includes('Admin'));
  readonly displayName = computed(() => {
    const user = this.userState();
    if (user?.firstName) return user.firstName;
    const email = user?.email ?? this.emailFromToken(this.token());
    return email ? email.split('@')[0] : '';
  });
  readonly initials = computed(() => {
    const user = this.userState();
    const source = `${user?.firstName ?? ''} ${user?.lastName ?? ''}`.trim() || this.displayName();
    return source.split(/\s+/).filter(Boolean).slice(0, 2).map(part => part[0]!.toUpperCase()).join('') || '?';
  });

  constructor() {
    // Stari tokeni (prije refresh tokena) – osvjezi podatke o korisniku.
    if (this.token() && !this.userState() && !this.isTokenExpired(this.token())) {
      this.loadMe().subscribe({ error: () => undefined });
    }

    // Sinhronizacija prijave/odjave izmedju tabova.
    window.addEventListener('storage', event => {
      if (event.key === TOKEN_KEY || event.key === USER_KEY) {
        this.token.set(localStorage.getItem(TOKEN_KEY));
        this.userState.set(this.readStoredUser());
      }
    });
  }

  login(data: LoginRequest): Observable<AuthResponse> {
    return this.http.post<AuthResponse>(`${this.apiUrl}/login`, data).pipe(tap(res => this.storeSession(res)));
  }

  register(data: RegisterRequest): Observable<AuthResponse> {
    return this.http.post<AuthResponse>(`${this.apiUrl}/register`, data).pipe(tap(res => this.storeSession(res)));
  }

  loginWithGoogle(idToken: string): Observable<AuthResponse> {
    return this.http.post<AuthResponse>(`${this.apiUrl}/google`, { idToken }).pipe(tap(res => this.storeSession(res)));
  }

  loadMe(): Observable<AuthUser> {
    return this.http.get<AuthUser>(`${this.apiUrl}/me`).pipe(tap(user => this.setUser(user)));
  }

  /** Osvjezava access token. Paralelni pozivi dijele isti zahtjev. */
  refresh(): Observable<AuthResponse> {
    const refreshToken = this.getRefreshToken();
    if (!refreshToken) {
      return throwError(() => new Error('Nema refresh tokena.'));
    }

    if (!this.refreshInFlight$) {
      this.refreshInFlight$ = this.http
        .post<AuthResponse>(`${this.apiUrl}/refresh`, { refreshToken })
        .pipe(
          tap(res => this.storeSession(res)),
          finalize(() => (this.refreshInFlight$ = undefined)),
          shareReplay(1)
        );
    }
    return this.refreshInFlight$;
  }

  /** Primjenjuje novu sesiju (npr. nakon promjene lozinke). */
  storeSession(res: AuthResponse): void {
    localStorage.setItem(TOKEN_KEY, res.token);
    localStorage.setItem(REFRESH_KEY, res.refreshToken);
    this.token.set(res.token);
    this.setUser(res.user);
  }

  setUser(user: AuthUser): void {
    localStorage.setItem(USER_KEY, JSON.stringify(user));
    this.userState.set(user);
  }

  logout(redirect = true): void {
    const refreshToken = this.getRefreshToken();
    if (refreshToken) {
      this.http.post(`${this.apiUrl}/logout`, { refreshToken }).subscribe({ error: () => undefined });
    }
    this.clearSession();
    if (redirect) this.router.navigate(['/']);
  }

  clearSession(): void {
    localStorage.removeItem(TOKEN_KEY);
    localStorage.removeItem(REFRESH_KEY);
    localStorage.removeItem(USER_KEY);
    this.token.set(null);
    this.userState.set(null);
  }

  getToken(): string | null {
    return this.token();
  }

  getRefreshToken(): string | null {
    return localStorage.getItem(REFRESH_KEY);
  }

  isLoggedIn(): boolean {
    return this.isAuthenticated();
  }

  isAdmin(): boolean {
    return this.isAdminUser();
  }

  getUserEmail(): string | null {
    return this.userState()?.email ?? this.emailFromToken(this.token());
  }

  isTokenExpired(token: string | null, skewSeconds = 20): boolean {
    if (!token) return true;
    try {
      const { exp } = jwtDecode<{ exp?: number }>(token);
      return !exp || Date.now() >= (exp - skewSeconds) * 1000;
    } catch {
      return true;
    }
  }

  private rolesFrom(token: string | null, user: AuthUser | null): string[] {
    if (user?.roles?.length) return user.roles;
    if (!token) return [];
    try {
      const role = jwtDecode<Record<string, unknown>>(token)[ROLE_CLAIM];
      return Array.isArray(role) ? role.map(String) : role ? [String(role)] : [];
    } catch {
      return [];
    }
  }

  private emailFromToken(token: string | null): string | null {
    if (!token) return null;
    try {
      const decoded = jwtDecode<Record<string, unknown>>(token);
      return (decoded[NAME_CLAIM] ?? decoded['email'] ?? decoded['sub'] ?? null) as string | null;
    } catch {
      return null;
    }
  }

  private readStoredUser(): AuthUser | null {
    try {
      const raw = localStorage.getItem(USER_KEY);
      return raw ? (JSON.parse(raw) as AuthUser) : null;
    } catch {
      return null;
    }
  }
}

export function isAuthUrl(url: string): boolean {
  return /\/api\/auth\/(login|register|google|refresh|logout|config)/.test(url);
}

