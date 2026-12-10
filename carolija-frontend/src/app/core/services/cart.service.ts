import { HttpClient } from '@angular/common/http';
import { Injectable, computed, effect, inject, signal, untracked } from '@angular/core';
import { Observable, tap } from 'rxjs';
import { apiBaseUrl } from '../config/api-config';
import { Cart } from '../models/cart.model';
import { AuthService } from './auth.service';

const EMPTY_CART: Cart = { items: [], total: 0, itemCount: 0 };

@Injectable({ providedIn: 'root' })
export class CartService {
  private http = inject(HttpClient);
  private auth = inject(AuthService);
  private apiUrl = `${apiBaseUrl}/api/cart`;

  private readonly state = signal<Cart>(EMPTY_CART);
  readonly cart = this.state.asReadonly();
  readonly count = computed(() => this.state().itemCount ?? this.state().items.reduce((sum, i) => sum + i.quantity, 0));

  constructor() {
    // Ucitaj kosaricu pri prijavi, isprazni pri odjavi.
    effect(() => {
      const loggedIn = this.auth.isAuthenticated();
      untracked(() => {
        if (loggedIn) this.getCart().subscribe({ error: () => undefined });
        else this.state.set(EMPTY_CART);
      });
    });
  }

  getCart(): Observable<Cart> {
    return this.http.get<Cart>(this.apiUrl).pipe(tap(cart => this.state.set(cart)));
  }

  addItem(productId: number, quantity = 1): Observable<Cart> {
    return this.http.post<Cart>(`${this.apiUrl}/items`, { productId, quantity }).pipe(tap(cart => this.state.set(cart)));
  }

  updateItem(productId: number, quantity: number): Observable<Cart> {
    return this.http.put<Cart>(`${this.apiUrl}/items/${productId}`, { productId, quantity }).pipe(tap(cart => this.state.set(cart)));
  }

  removeItem(productId: number): Observable<Cart> {
    return this.http.delete<Cart>(`${this.apiUrl}/items/${productId}`).pipe(tap(cart => this.state.set(cart)));
  }

  clearLocal(): void {
    this.state.set(EMPTY_CART);
  }
}
