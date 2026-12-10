import { HttpClient } from '@angular/common/http';
import { Injectable, effect, inject, signal, untracked } from '@angular/core';
import { Observable, tap } from 'rxjs';
import { apiBaseUrl } from '../config/api-config';
import { Product } from '../models/product.model';
import { AuthService } from './auth.service';

@Injectable({ providedIn: 'root' })
export class FavoriteService {
  private http = inject(HttpClient);
  private auth = inject(AuthService);
  private apiUrl = `${apiBaseUrl}/api/favorites`;

  /** ID-jevi omiljenih proizvoda prijavljenog korisnika. */
  readonly ids = signal<Set<number>>(new Set());

  constructor() {
    effect(() => {
      const loggedIn = this.auth.isAuthenticated();
      untracked(() => {
        if (loggedIn) this.getIds().subscribe({ error: () => undefined });
        else this.ids.set(new Set());
      });
    });
  }

  isFavorite(productId: number): boolean {
    return this.ids().has(productId);
  }

  getIds(): Observable<number[]> {
    return this.http.get<number[]>(this.apiUrl).pipe(tap(ids => this.ids.set(new Set(ids))));
  }

  getProducts(): Observable<Product[]> {
    return this.http.get<Product[]>(`${this.apiUrl}/products`);
  }

  toggle(productId: number): Observable<{ isFavorite: boolean }> {
    return this.http.post<{ isFavorite: boolean }>(`${this.apiUrl}/${productId}`, {}).pipe(
      tap(({ isFavorite }) => this.ids.update(set => {
        const next = new Set(set);
        if (isFavorite) next.add(productId); else next.delete(productId);
        return next;
      }))
    );
  }
}
