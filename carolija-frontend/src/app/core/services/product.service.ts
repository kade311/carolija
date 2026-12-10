import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { apiBaseUrl } from '../config/api-config';
import { PagedResult } from '../models/paged-result.model';
import { Product, ProductFilters } from '../models/product.model';

export interface ProductPayload {
  name: string;
  description: string;
  price: number;
  categoryId: number;
  lightRequirement: string;
  wateringRequirement: string;
  isPetFriendly: boolean;
  stockQuantity: number;
  /** Prazno = biljka bez veličina. */
  variants?: { id?: number | null; name: string; price: number; stockQuantity: number }[];
}

@Injectable({ providedIn: 'root' })
export class ProductService {
  private http = inject(HttpClient);
  private apiUrl = `${apiBaseUrl}/api/products`;

  getProducts(filters: ProductFilters): Observable<PagedResult<Product>> {
    let params = new HttpParams()
      .set('pageNumber', String(filters.pageNumber))
      .set('pageSize', String(filters.pageSize));

    if (filters.categoryId) params = params.set('categoryId', String(filters.categoryId));
    if (filters.search?.trim()) params = params.set('search', filters.search.trim());
    if (filters.minPrice != null && filters.minPrice !== ('' as any)) params = params.set('minPrice', String(filters.minPrice));
    if (filters.maxPrice != null && filters.maxPrice !== ('' as any)) params = params.set('maxPrice', String(filters.maxPrice));
    if (filters.sortBy) params = params.set('sortBy', filters.sortBy);
    if (filters.lightRequirement) params = params.set('lightRequirement', filters.lightRequirement);
    if (filters.wateringRequirement) params = params.set('wateringRequirement', filters.wateringRequirement);
    if (filters.petFriendly) params = params.set('petFriendly', 'true');
    if (filters.inStock) params = params.set('inStock', 'true');

    return this.http.get<PagedResult<Product>>(this.apiUrl, { params });
  }

  getLatestProducts(arraySize = 15): Observable<Product[]> {
    return this.http.get<Product[]>(`${this.apiUrl}/latest`, { params: { arraySize } });
  }

  getProductById(id: number): Observable<Product> {
    return this.http.get<Product>(`${this.apiUrl}/${id}`);
  }

  getRelated(id: number, count = 4): Observable<Product[]> {
    return this.http.get<Product[]>(`${this.apiUrl}/${id}/related`, { params: { count } });
  }

  // ---------- Admin ----------

  getProductAdmin(id: number): Observable<Product> {
    return this.http.get<Product>(`${this.apiUrl}/admin/${id}`);
  }

  getProductsByCategoryAdmin(categoryId: number, search = '', pageNumber = 1, pageSize = 25, sortBy = 'name_asc'): Observable<PagedResult<Product>> {
    const params = new HttpParams()
      .set('search', search)
      .set('sortBy', sortBy)
      .set('pageNumber', String(pageNumber))
      .set('pageSize', String(pageSize));
    return this.http.get<PagedResult<Product>>(`${this.apiUrl}/admin/category/${categoryId}`, { params });
  }

  addProduct(payload: ProductPayload): Observable<Product> {
    return this.http.post<Product>(this.apiUrl, this.toFormData(payload));
  }

  updateProduct(id: number, payload: ProductPayload): Observable<Product> {
    return this.http.put<Product>(`${this.apiUrl}/${id}`, this.toFormData(payload));
  }

  deleteProduct(id: number): Observable<unknown> {
    return this.http.delete(`${this.apiUrl}/${id}`);
  }

  restoreProduct(id: number): Observable<unknown> {
    return this.http.put(`${this.apiUrl}/restore/${id}`, {});
  }

  permanentlyDeleteProduct(id: number): Observable<void> {
    return this.http.delete<void>(`${this.apiUrl}/${id}/permanent`);
  }

  updateStock(id: number, stockQuantity: number): Observable<{ productId: number; stockQuantity: number }> {
    return this.http.put<{ productId: number; stockQuantity: number }>(`${this.apiUrl}/${id}/stock`, { stockQuantity });
  }

  private toFormData(payload: ProductPayload): FormData {
    const formData = new FormData();
    formData.append('name', payload.name);
    formData.append('description', payload.description ?? '');
    formData.append('price', String(payload.price));
    formData.append('categoryId', String(payload.categoryId));
    formData.append('lightRequirement', payload.lightRequirement);
    formData.append('wateringRequirement', payload.wateringRequirement);
    formData.append('isPetFriendly', String(payload.isPetFriendly));
    formData.append('stockQuantity', String(payload.stockQuantity));
    formData.append('variantsJson', JSON.stringify(payload.variants ?? []));
    return formData;
  }
}
