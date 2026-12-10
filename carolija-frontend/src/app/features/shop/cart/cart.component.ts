import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { DecimalPipe } from '@angular/common';
import { RouterLink } from '@angular/router';
import { CartItem } from '../../../core/models/cart.model';
import { errorMessage } from '../../../core/models/labels';
import { CartService } from '../../../core/services/cart.service';
import { ToastService } from '../../../core/services/toast.service';
import { IconComponent } from '../../../shared/components/icon/icon.component';

@Component({
  selector: 'app-cart',
  standalone: true,
  imports: [RouterLink, DecimalPipe, IconComponent],
  templateUrl: './cart.component.html',
  styleUrl: './cart.component.scss'
})
export class CartComponent implements OnInit {
  readonly cartService = inject(CartService);
  private toast = inject(ToastService);

  readonly loading = signal(true);
  readonly error = signal(false);
  readonly busy = signal<number | null>(null);

  readonly cart = this.cartService.cart;
  readonly problems = computed(() => this.cart().items.filter(i => !i.product.available || i.quantity > i.product.stockQuantity));
  readonly canCheckout = computed(() => this.cart().items.length > 0 && this.problems().length === 0);

  ngOnInit(): void {
    this.cartService.getCart().subscribe({
      next: () => this.loading.set(false),
      error: () => { this.error.set(true); this.loading.set(false); }
    });
  }

  maxFor(item: CartItem): number {
    return Math.min(100, Math.max(item.product.stockQuantity, 1));
  }

  change(item: CartItem, quantity: number): void {
    quantity = Math.floor(quantity);
    if (!quantity || quantity < 1 || quantity === item.quantity) return;
    quantity = Math.min(quantity, this.maxFor(item));
    this.busy.set(item.itemId);
    this.cartService.updateItem(item.itemId, quantity).subscribe({
      next: () => this.busy.set(null),
      error: err => { this.busy.set(null); this.toast.error(errorMessage(err, 'Količina nije promijenjena.')); }
    });
  }

  remove(item: CartItem): void {
    this.busy.set(item.itemId);
    this.cartService.removeItem(item.itemId).subscribe({
      next: () => { this.busy.set(null); this.toast.info(`${item.product.productName}${item.variantName ? ' (' + item.variantName + ')' : ''} je uklonjen iz košarice.`); },
      error: err => { this.busy.set(null); this.toast.error(errorMessage(err, 'Stavka nije uklonjena.')); }
    });
  }
}
