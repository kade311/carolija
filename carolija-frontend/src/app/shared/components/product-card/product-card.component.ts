import { ChangeDetectionStrategy, Component, computed, inject, input, signal } from '@angular/core';
import { DecimalPipe } from '@angular/common';
import { Router, RouterLink } from '@angular/router';
import { Product } from '../../../core/models/product.model';
import { LIGHT_LABELS, WATERING_LABELS, errorMessage, mainImageOf } from '../../../core/models/labels';
import { AuthService } from '../../../core/services/auth.service';
import { CartService } from '../../../core/services/cart.service';
import { FavoriteService } from '../../../core/services/favorite.service';
import { ToastService } from '../../../core/services/toast.service';
import { IconComponent } from '../icon/icon.component';

const NEW_PRODUCT_DAYS = 14;

@Component({
  selector: 'app-product-card',
  imports: [RouterLink, DecimalPipe, IconComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './product-card.component.html',
  styleUrl: './product-card.component.scss'
})
export class ProductCardComponent {
  readonly product = input.required<Product>();

  private auth = inject(AuthService);
  private cart = inject(CartService);
  private favorites = inject(FavoriteService);
  private toast = inject(ToastService);
  private router = inject(Router);

  readonly adding = signal(false);
  readonly image = computed(() => mainImageOf(this.product().productImages));
  readonly soldOut = computed(() => this.product().stockQuantity <= 0 || !this.product().available);
  readonly lowStock = computed(() => !this.soldOut() && this.product().stockQuantity <= 3);
  readonly isNew = computed(() => Date.now() - new Date(this.product().createdAt).getTime() < NEW_PRODUCT_DAYS * 86400000);
  readonly isFavorite = computed(() => this.favorites.ids().has(this.product().productId));
  readonly hasSizes = computed(() => (this.product().variants?.length ?? 0) > 0);
  readonly lightLabel = computed(() => LIGHT_LABELS[this.product().lightRequirement] ?? this.product().lightRequirement);
  readonly waterLabel = computed(() => WATERING_LABELS[this.product().wateringRequirement] ?? this.product().wateringRequirement);

  toggleFavorite(event: Event): void {
    event.preventDefault();
    event.stopPropagation();
    if (!this.auth.isAuthenticated()) {
      this.router.navigate(['/login'], { queryParams: { returnUrl: this.router.url } });
      return;
    }
    this.favorites.toggle(this.product().productId).subscribe({
      next: ({ isFavorite }) => this.toast.success(isFavorite ? 'Dodano u favorite.' : 'Uklonjeno iz favorita.'),
      error: err => this.toast.error(errorMessage(err, 'Favorit nije sačuvan.'))
    });
  }

  addToCart(event: Event): void {
    event.preventDefault();
    event.stopPropagation();
    if (!this.auth.isAuthenticated()) {
      this.router.navigate(['/login'], { queryParams: { returnUrl: this.router.url } });
      return;
    }
    if (this.hasSizes()) {
      // Biljka s veličinama: kupac bira veličinu na stranici biljke.
      this.router.navigate(['/products', this.product().productId]);
      return;
    }
    this.adding.set(true);
    this.cart.addItem(this.product().productId, 1).subscribe({
      next: () => {
        this.adding.set(false);
        this.toast.success(`${this.product().productName} je u košarici.`, { label: 'Košarica', link: '/cart' });
      },
      error: err => {
        this.adding.set(false);
        this.toast.error(errorMessage(err, 'Proizvod nije dodan u košaricu.'));
      }
    });
  }
}
