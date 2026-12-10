import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { Product } from '../../../core/models/product.model';
import { FavoriteService } from '../../../core/services/favorite.service';
import { ProductCardComponent } from '../../../shared/components/product-card/product-card.component';
import { IconComponent } from '../../../shared/components/icon/icon.component';

@Component({
  selector: 'app-favorites',
  standalone: true,
  imports: [RouterLink, ProductCardComponent, IconComponent],
  template: `
    <div class="container page">
      <div class="page-header">
        <div>
          <span class="eyebrow">Moj nalog</span>
          <h1>Favoriti</h1>
          <p>Biljke koje ste sačuvali za kasnije.</p>
        </div>
      </div>

      @if (loading()) {
        <div class="grid grid-products">
          @for (s of [1,2,3,4]; track s) { <div class="skeleton" style="aspect-ratio: 4/5; border-radius: 24px"></div> }
        </div>
      } @else if (visible().length === 0) {
        <div class="empty-state">
          <div class="empty-icon"><app-icon name="heart" /></div>
          <h3>Još nemate favorita</h3>
          <p>Kliknite na srce na biljci koja vam se sviđa i ona će se pojaviti ovdje.</p>
          <a routerLink="/shop" class="btn btn-primary">Pogledaj biljke</a>
        </div>
      } @else {
        <div class="grid grid-products">
          @for (product of visible(); track product.productId) { <app-product-card [product]="product" /> }
        </div>
      }
    </div>
  `
})
export class FavoritesComponent implements OnInit {
  private favorites = inject(FavoriteService);
  readonly products = signal<Product[]>([]);
  readonly loading = signal(true);
  /** Kad korisnik ukloni srce, kartica nestaje odmah. */
  readonly visible = computed(() => this.products().filter(p => this.favorites.ids().has(p.productId)));

  ngOnInit(): void {
    this.favorites.getIds().subscribe({ error: () => undefined });
    this.favorites.getProducts().subscribe({
      next: products => { this.products.set(products); this.loading.set(false); },
      error: () => this.loading.set(false)
    });
  }
}
