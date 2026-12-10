import { Component, DestroyRef, OnInit, inject, input, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { DecimalPipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { Subject, debounceTime, distinctUntilChanged } from 'rxjs';
import { ProductService } from '../../../core/services/product.service';
import { CategoryService } from '../../../core/services/category.service';
import { ToastService } from '../../../core/services/toast.service';
import { Product } from '../../../core/models/product.model';
import { errorMessage, mainImageOf } from '../../../core/models/labels';
import { IconComponent } from '../../../shared/components/icon/icon.component';

type ModalType = 'delete' | 'restore' | 'permanent';

@Component({
  selector: 'app-admin-products',
  imports: [RouterLink, DecimalPipe, FormsModule, IconComponent],
  templateUrl: './admin-products.component.html',
  styleUrl: './admin-products.component.scss'
})
export class AdminProductsComponent implements OnInit {
  /** :id iz rute = ID kategorije. */
  readonly id = input.required<string>();

  private productService = inject(ProductService);
  private categoryService = inject(CategoryService);
  private toast = inject(ToastService);
  private destroyRef = inject(DestroyRef);

  readonly products = signal<Product[]>([]);
  readonly totalCount = signal(0);
  readonly loading = signal(true);
  readonly categoryName = signal('');
  readonly modal = signal<{ product: Product; type: ModalType } | null>(null);
  readonly working = signal(false);
  readonly savingStock = signal<number | null>(null);

  readonly pageSize = 25;
  page = 1;
  search = '';
  sortBy = 'name_asc';
  private search$ = new Subject<string>();
  readonly mainImage = mainImageOf;

  get categoryId(): number {
    return Number(this.id());
  }

  get totalPages(): number {
    return Math.max(1, Math.ceil(this.totalCount() / this.pageSize));
  }

  ngOnInit(): void {
    this.categoryService.getCategoryAdminById(this.categoryId).subscribe({ next: cat => this.categoryName.set(cat.categoryName) });
    this.search$.pipe(debounceTime(300), distinctUntilChanged(), takeUntilDestroyed(this.destroyRef)).subscribe(() => {
      this.page = 1;
      this.load();
    });
    this.load();
  }

  load(): void {
    this.loading.set(true);
    this.productService.getProductsByCategoryAdmin(this.categoryId, this.search.trim(), this.page, this.pageSize, this.sortBy).subscribe({
      next: response => {
        this.products.set(response.items);
        this.totalCount.set(response.totalCount);
        this.loading.set(false);
      },
      error: err => {
        this.loading.set(false);
        this.toast.error(errorMessage(err, 'Biljke nije moguće učitati.'));
      }
    });
  }

  onSearch(): void { this.search$.next(this.search); }
  goTo(page: number): void { this.page = page; this.load(); }

  updateStock(product: Product, value: string | number): void {
    const quantity = Math.floor(Number(value));
    if (!Number.isFinite(quantity) || quantity < 0 || quantity === product.stockQuantity) return;
    this.savingStock.set(product.productId);
    this.productService.updateStock(product.productId, quantity).subscribe({
      next: result => {
        this.products.update(list => list.map(p => p.productId === product.productId ? { ...p, stockQuantity: result.stockQuantity } : p));
        this.savingStock.set(null);
        this.toast.success(`Zaliha za „${product.productName}“: ${result.stockQuantity} kom.`);
      },
      error: err => {
        this.savingStock.set(null);
        this.toast.error(errorMessage(err, 'Zaliha nije sačuvana.'));
      }
    });
  }

  confirm(): void {
    const current = this.modal();
    if (!current) return;
    const { product, type } = current;
    const request = type === 'permanent'
      ? this.productService.permanentlyDeleteProduct(product.productId)
      : type === 'delete'
        ? this.productService.deleteProduct(product.productId)
        : this.productService.restoreProduct(product.productId);
    const messages: Record<ModalType, string> = {
      delete: `„${product.productName}“ je sakrivena iz shopa.`,
      restore: `„${product.productName}“ je ponovo u shopu.`,
      permanent: `„${product.productName}“ je trajno obrisana.`
    };

    this.working.set(true);
    request.subscribe({
      next: () => {
        this.working.set(false);
        this.modal.set(null);
        this.toast.success(messages[type]);
        this.load();
      },
      error: err => {
        this.working.set(false);
        this.modal.set(null);
        this.toast.error(errorMessage(err, 'Radnja nije uspjela.'));
      }
    });
  }
}
