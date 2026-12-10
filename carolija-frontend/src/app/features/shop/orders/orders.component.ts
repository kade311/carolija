import { Component, OnInit, inject, input, signal } from '@angular/core';
import { DatePipe, DecimalPipe } from '@angular/common';
import { RouterLink } from '@angular/router';
import { Order, OrderStatus } from '../../../core/models/order.model';
import { ORDER_STATUS_LABELS, errorMessage } from '../../../core/models/labels';
import { OrderService } from '../../../core/services/order.service';
import { ToastService } from '../../../core/services/toast.service';
import { IconComponent } from '../../../shared/components/icon/icon.component';

const STEPS: OrderStatus[] = ['Pending', 'Approved', 'Shipped', 'Delivered'];

@Component({
  selector: 'app-orders',
  standalone: true,
  imports: [RouterLink, DatePipe, DecimalPipe, IconComponent],
  templateUrl: './orders.component.html',
  styleUrl: './orders.component.scss'
})
export class OrdersComponent implements OnInit {
  /** ?created=ID nakon uspjesne narudzbe. */
  readonly created = input<string>();

  private ordersService = inject(OrderService);
  private toast = inject(ToastService);

  readonly orders = signal<Order[]>([]);
  readonly loading = signal(true);
  readonly cancelTarget = signal<Order | null>(null);
  readonly canceling = signal(false);
  readonly labels = ORDER_STATUS_LABELS;
  readonly steps = STEPS;
  readonly stepLabels: Record<string, string> = { Pending: 'Zaprimljena', Approved: 'Potvrđena', Shipped: 'Poslana', Delivered: 'Isporučena' };

  ngOnInit(): void {
    this.ordersService.getMine().subscribe({
      next: orders => { this.orders.set(orders); this.loading.set(false); },
      error: () => this.loading.set(false)
    });
  }

  stepIndex(order: Order): number {
    return STEPS.indexOf(order.status);
  }

  confirmCancel(): void {
    const order = this.cancelTarget();
    if (!order) return;
    this.canceling.set(true);
    this.ordersService.cancel(order.orderId).subscribe({
      next: result => {
        this.orders.update(list => list.map(o => o.orderId === order.orderId ? { ...o, status: result.status } : o));
        this.toast.success(`Narudžba #${order.orderId} je otkazana.`);
        this.cancelTarget.set(null);
        this.canceling.set(false);
      },
      error: err => {
        this.toast.error(errorMessage(err, 'Narudžbu nije moguće otkazati.'));
        this.cancelTarget.set(null);
        this.canceling.set(false);
      }
    });
  }
}
