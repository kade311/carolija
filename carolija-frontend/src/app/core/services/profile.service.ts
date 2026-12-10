import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable, tap } from 'rxjs';
import { apiBaseUrl } from '../config/api-config';
import { AuthResponse } from '../models/auth.model';
import { ProfileUpdate, UserProfile } from '../models/profile.model';
import { AuthService } from './auth.service';

@Injectable({ providedIn: 'root' })
export class ProfileService {
  private http = inject(HttpClient);
  private auth = inject(AuthService);
  private apiUrl = `${apiBaseUrl}/api/profile`;

  get(): Observable<UserProfile> {
    return this.http.get<UserProfile>(this.apiUrl);
  }

  update(profile: ProfileUpdate): Observable<UserProfile> {
    return this.http.put<UserProfile>(this.apiUrl, profile).pipe(
      tap(updated => {
        const user = this.auth.user();
        if (user) this.auth.setUser({ ...user, firstName: updated.firstName, lastName: updated.lastName });
      })
    );
  }

  changePassword(currentPassword: string | null, newPassword: string): Observable<AuthResponse> {
    return this.http.post<AuthResponse>(`${this.apiUrl}/password`, { currentPassword, newPassword }).pipe(
      tap(res => this.auth.storeSession(res))
    );
  }
}
