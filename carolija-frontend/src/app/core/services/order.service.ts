import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { apiBaseUrl } from '../config/api-config';
import { AdminSummary, CheckoutRequest, Order, OrderStatus } from '../models/order.model';
import { PagedResult } from '../models/paged-result.model';

@Injectable({ providedIn: 'root' })
export class OrderService {
  private http = inject(HttpClient);
  private apiUrl = `${apiBaseUrl}/api/orders`;

  create(request: CheckoutRequest): Observable<{ orderId: number; totalAmount: number }> {
    return this.http.post<{ orderId: number; totalAmount: number }>(this.apiUrl, request);
  }

  getMine(): Observable<Order[]> {
    return this.http.get<Order[]>(this.apiUrl);
  }

  cancel(id: number): Observable<{ orderId: number; status: OrderStatus }> {
    return this.http.post<{ orderId: number; status: OrderStatus }>(`${this.apiUrl}/${id}/cancel`, {});
  }

  getAdmin(options: { status?: string; search?: string; pageNumber?: number; pageSize?: number } = {}): Observable<PagedResult<Order>> {
    let params = new HttpParams();
    if (options.status) params = params.set('status', options.status);
    if (options.search) params = params.set('search', options.search);
    params = params.set('pageNumber', String(options.pageNumber ?? 1)).set('pageSize', String(options.pageSize ?? 25));
    return this.http.get<PagedResult<Order>>(`${this.apiUrl}/admin`, { params });
  }

  updateStatus(id: number, status: OrderStatus): Observable<{ orderId: number; status: OrderStatus }> {
    return this.http.put<{ orderId: number; status: OrderStatus }>(`${this.apiUrl}/${id}/status`, { status });
  }

  getSummary(): Observable<AdminSummary> {
    return this.http.get<AdminSummary>(`${this.apiUrl}/admin/summary`);
  }
}
