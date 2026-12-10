import { HttpErrorResponse, HttpInterceptorFn, HttpRequest } from '@angular/common/http';
import { inject } from '@angular/core';
import { Router } from '@angular/router';
import { catchError, switchMap, throwError } from 'rxjs';
import { AuthService, isAuthUrl } from '../services/auth.service';
import { apiBaseUrl } from '../config/api-config';

const withToken = (req: HttpRequest<unknown>, token: string | null) =>
  token ? req.clone({ setHeaders: { Authorization: `Bearer ${token}` } }) : req;

/** Server nedostupan (npr. Render se budi) – ne odjavljuj korisnika zbog toga. */
const isNetworkError = (error: unknown) => error instanceof HttpErrorResponse && (error.status === 0 || error.status >= 500);

/**
 * Dodaje JWT na API zahtjeve, automatski osvjezava istekli token preko refresh tokena
 * i ponavlja zahtjev nakon 401. Tek ako osvjezavanje ne uspije, korisnik se odjavljuje.
 */
export const authInterceptor: HttpInterceptorFn = (req, next) => {
  if (!req.url.startsWith(apiBaseUrl) || isAuthUrl(req.url)) {
    return next(req);
  }

  const auth = inject(AuthService);
  const router = inject(Router);
  const token = auth.getToken();

  const handleAuthFailure = (error: unknown) => {
    auth.clearSession();
    router.navigate(['/login'], { queryParams: { returnUrl: router.url, expired: 1 } });
    return throwError(() => error);
  };

  const send = (accessToken: string | null) =>
    next(withToken(req, accessToken)).pipe(
      catchError((error: HttpErrorResponse) => {
        if (error.status !== 401 || !accessToken) {
          return throwError(() => error);
        }
        if (!auth.getRefreshToken()) {
          return handleAuthFailure(error);
        }
        return auth.refresh().pipe(
          switchMap(res => next(withToken(req, res.token))),
          catchError(refreshError => isNetworkError(refreshError) ? throwError(() => error) : handleAuthFailure(error))
        );
      })
    );

  // Token je istekao, ali imamo refresh token â€“ osvjezi prije slanja.
  if (token && auth.isTokenExpired(token) && auth.getRefreshToken()) {
    return auth.refresh().pipe(
      catchError(error => isNetworkError(error) ? throwError(() => error) : handleAuthFailure(error)),
      switchMap(res => send(res.token))
    );
  }

  return send(token && !auth.isTokenExpired(token) ? token : null);
};
