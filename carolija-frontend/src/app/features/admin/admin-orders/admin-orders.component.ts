import { Component, DestroyRef, OnInit, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { DatePipe, DecimalPipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute } from '@angular/router';
import { Subject, debounceTime } from 'rxjs';
import { OrderService } from '../../../core/services/order.service';
import { ToastService } from '../../../core/services/toast.service';
import { Order, OrderStatus } from '../../../core/models/order.model';
import { ORDER_STATUSES, ORDER_STATUS_LABELS, errorMessage } from '../../../core/models/labels';
import { IconComponent } from '../../../shared/components/icon/icon.component';

@Component({
  selector: 'app-admin-orders',
  standalone: true,
  imports: [FormsModule, DatePipe, DecimalPipe, IconComponent],
  templateUrl: './admin-orders.component.html',
  styleUrl: './admin-orders.component.scss'
})
export class AdminOrdersComponent implements OnInit {
  private orderService = inject(OrderService);
  private toast = inject(ToastService);
  private route = inject(ActivatedRoute);
  private destroyRef = inject(DestroyRef);

  readonly orders = signal<Order[]>([]);
  readonly totalCount = signal(0);
  readonly loading = signal(true);
  readonly expanded = signal<number | null>(null);
  readonly updating = signal<number | null>(null);
  readonly cancelTarget = signal<Order | null>(null);

  readonly statuses = ORDER_STATUSES;
  readonly labels = ORDER_STATUS_LABELS;
  readonly pageSize = 20;
  selectedStatus = '';

  statusLabel(status: string): string {
    return (this.labels as Record<string, string>)[status] ?? status;
  }
  search = '';
  page = 1;
  private search$ = new Subject<void>();

  ngOnInit(): void {
    this.selectedStatus = this.route.snapshot.queryParamMap.get('status') ?? '';
    this.search$.pipe(debounceTime(350), takeUntilDestroyed(this.destroyRef)).subscribe(() => { this.page = 1; this.load(); });
    this.load();
  }

  get totalPages(): number {
    return Math.max(1, Math.ceil(this.totalCount() / this.pageSize));
  }

  load(): void {
    this.loading.set(true);
    this.orderService.getAdmin({ status: this.selectedStatus, search: this.search.trim(), pageNumber: this.page, pageSize: this.pageSize }).subscribe({
      next: result => {
        this.orders.set(result.items);
        this.totalCount.set(result.totalCount);
        this.loading.set(false);
      },
      error: err => {
        this.loading.set(false);
        this.toast.error(errorMessage(err, 'Narudžbe nije moguće učitati.'));
      }
    });
  }

  onSearch(): void { this.search$.next(); }
  setStatus(status: string): void { this.selectedStatus = status; this.page = 1; this.load(); }
  goTo(page: number): void { this.page = page; this.load(); }
  toggle(order: Order): void { this.expanded.set(this.expanded() === order.orderId ? null : order.orderId); }

  /** Dozvoljeni sljedeci statusi (otkazana narudzba je konacna). */
  optionsFor(order: Order): OrderStatus[] {
    return order.status === 'Canceled' ? ['Canceled'] : this.statuses;
  }

  changeStatus(order: Order, status: OrderStatus, select: HTMLSelectElement): void {
    if (status === order.status) return;
    if (status === 'Canceled') {
      select.value = order.status;
      this.cancelTarget.set(order);
      return;
    }
    this.applyStatus(order, status, select);
  }

  confirmCancel(): void {
    const order = this.cancelTarget();
    this.cancelTarget.set(null);
    if (order) this.applyStatus(order, 'Canceled');
  }

  private applyStatus(order: Order, status: OrderStatus, select?: HTMLSelectElement): void {
    this.updating.set(order.orderId);
    this.orderService.updateStatus(order.orderId, status).subscribe({
      next: result => {
        this.orders.update(list => list.map(o => o.orderId === order.orderId ? { ...o, status: result.status } : o));
        this.updating.set(null);
        this.toast.success(`Narudžba #${order.orderId}: ${this.labels[result.status]}.`);
      },
      error: err => {
        if (select) select.value = order.status;
        this.updating.set(null);
        this.toast.error(errorMessage(err, 'Status nije promijenjen.'));
      }
    });
  }

  callLink(phone: string): string {
    return 'tel:' + phone.replace(/[^0-9+]/g, '');
  }
}
