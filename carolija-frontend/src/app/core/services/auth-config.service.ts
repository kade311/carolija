import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable, catchError, of, shareReplay } from 'rxjs';
import { apiBaseUrl } from '../config/api-config';
import { PublicAuthConfig } from '../models/auth.model';

/** Javna auth konfiguracija (Turnstile, Google) – ucitava se jednom i kesira. */
@Injectable({ providedIn: 'root' })
export class AuthConfigService {
  private http = inject(HttpClient);

  readonly config$: Observable<PublicAuthConfig> = this.http
    .get<PublicAuthConfig>(`${apiBaseUrl}/api/auth/config`)
    .pipe(
      catchError(() => of({} as PublicAuthConfig)),
      shareReplay({ bufferSize: 1, refCount: false })
    );
}
