import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { DecimalPipe } from '@angular/common';
import { RouterLink } from '@angular/router';
import { OrderService } from '../../../core/services/order.service';
import { AdminSummary } from '../../../core/models/order.model';
import { ORDER_STATUS_LABELS } from '../../../core/models/labels';
import { IconComponent } from '../../../shared/components/icon/icon.component';
import { ImageMigrationComponent } from './image-migration/image-migration.component';

const MONTHS = ['Jan', 'Feb', 'Mar', 'Apr', 'Maj', 'Jun', 'Jul', 'Aug', 'Sep', 'Okt', 'Nov', 'Dec'];

@Component({
  selector: 'app-dashboard',
  imports: [DecimalPipe, RouterLink, IconComponent, ImageMigrationComponent],
  templateUrl: './dashboard.component.html',
  styleUrl: './dashboard.component.scss'
})
export class DashboardComponent implements OnInit {
  private orders = inject(OrderService);

  readonly summary = signal<AdminSummary | null>(null);
  readonly loading = signal(true);
  readonly error = signal(false);
  readonly statusLabels = ORDER_STATUS_LABELS;

  readonly months = computed(() => {
    const data = this.summary()?.monthlyRevenue ?? [];
    const max = Math.max(1, ...data.map(m => m.revenue));
    return data.map(m => ({
      ...m,
      label: MONTHS[Number(m.month.slice(5, 7)) - 1] ?? m.month,
      height: Math.round((m.revenue / max) * 100)
    }));
  });

  readonly statusTotal = computed(() => Math.max(1, this.summary()?.totalOrders ?? 0));

  ngOnInit(): void {
    this.load();
  }

  load(): void {
    this.loading.set(true);
    this.error.set(false);
    this.orders.getSummary().subscribe({
      next: summary => { this.summary.set(summary); this.loading.set(false); },
      error: () => { this.error.set(true); this.loading.set(false); }
    });
  }
}
