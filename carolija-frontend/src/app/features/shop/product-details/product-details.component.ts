import { Component, computed, effect, inject, input, signal, untracked } from '@angular/core';
import { DecimalPipe } from '@angular/common';
import { Router, RouterLink } from '@angular/router';
import { Title } from '@angular/platform-browser';
import { Product, ProductVariant } from '../../../core/models/product.model';
import { ProductImage } from '../../../core/models/productimage.model';
import { LIGHT_LABELS, WATERING_LABELS, errorMessage, mainImageOf } from '../../../core/models/labels';
import { ProductService } from '../../../core/services/product.service';
import { CartService } from '../../../core/services/cart.service';
import { FavoriteService } from '../../../core/services/favorite.service';
import { AuthService } from '../../../core/services/auth.service';
import { ToastService } from '../../../core/services/toast.service';
import { IconComponent } from '../../../shared/components/icon/icon.component';
import { ProductCardComponent } from '../../../shared/components/product-card/product-card.component';

const CARE_TIPS: Record<string, string> = {
  Direct: 'Postavite je uz južni ili zapadni prozor — voli nekoliko sati direktnog sunca dnevno.',
  Indirect: 'Najbolje uspijeva u svijetloj prostoriji, ali zaštićena od direktnog podnevnog sunca.',
  Low: 'Podnosi tamnije kutke i sjevernu stranu — idealna za hodnike i kancelarije.'
};
const WATER_TIPS: Record<string, string> = {
  Low: 'Zalijevajte tek kada se zemlja potpuno osuši — otprilike svake 2–3 sedmice.',
  Moderate: 'Zalijevajte kada se gornjih par centimetara zemlje osuši — obično jednom sedmično.',
  High: 'Voli stalno blago vlažnu zemlju; ljeti zalijevajte i 2–3 puta sedmično.'
};

@Component({
  selector: 'app-product-details',
  standalone: true,
  imports: [RouterLink, DecimalPipe, IconComponent, ProductCardComponent],
  templateUrl: './product-details.component.html',
  styleUrl: './product-details.component.scss'
})
export class ProductDetailsComponent {
  /** Route parametar :id (withComponentInputBinding). */
  readonly id = input.required<string>();

  private productService = inject(ProductService);
  private cartService = inject(CartService);
  private favorites = inject(FavoriteService);
  private toast = inject(ToastService);
  private router = inject(Router);
  private title = inject(Title);
  readonly auth = inject(AuthService);

  readonly product = signal<Product | null>(null);
  readonly related = signal<Product[]>([]);
  readonly loading = signal(true);
  readonly notFound = signal(false);
  readonly selectedImage = signal('');
  readonly quantity = signal(1);
  readonly adding = signal(false);

  readonly images = computed<ProductImage[]>(() => this.product()?.productImages ?? []);
  readonly variants = computed<ProductVariant[]>(() => this.product()?.variants ?? []);
  readonly selectedVariantId = signal<number | null>(null);
  readonly selectedVariant = computed(() => this.variants().find(v => v.id === this.selectedVariantId()) ?? null);
  readonly price = computed(() => this.selectedVariant()?.price ?? this.product()?.productPrice ?? 0);
  /** Zaliha odabrane veličine, odnosno biljke ako nema veličina. */
  readonly stock = computed(() => this.selectedVariant()?.stockQuantity ?? (this.variants().length ? 0 : this.product()?.stockQuantity ?? 0));
  /** Rasprodano: biljka (sve veličine) nema zalihe. */
  readonly soldOut = computed(() => (this.product()?.stockQuantity ?? 0) <= 0);
  readonly sizeSoldOut = computed(() => !this.soldOut() && this.stock() <= 0);
  readonly maxQuantity = computed(() => Math.min(this.stock(), 100));
  readonly isFavorite = computed(() => {
    const p = this.product();
    return !!p && this.favorites.ids().has(p.productId);
  });
  readonly lightLabel = computed(() => LIGHT_LABELS[this.product()?.lightRequirement ?? ''] ?? this.product()?.lightRequirement);
  readonly waterLabel = computed(() => WATERING_LABELS[this.product()?.wateringRequirement ?? ''] ?? this.product()?.wateringRequirement);
  readonly lightTip = computed(() => CARE_TIPS[this.product()?.lightRequirement ?? ''] ?? '');
  readonly waterTip = computed(() => WATER_TIPS[this.product()?.wateringRequirement ?? ''] ?? '');

  constructor() {
    // Ponovno ucitavanje kad se promijeni :id (npr. klik na slican proizvod).
    effect(() => {
      const id = Number(this.id());
      untracked(() => this.load(id));
    });
  }

  private load(id: number): void {
    this.loading.set(true);
    this.notFound.set(false);
    this.quantity.set(1);
    this.related.set([]);

    if (!Number.isInteger(id) || id <= 0) {
      this.notFound.set(true);
      this.loading.set(false);
      return;
    }

    this.productService.getProductById(id).subscribe({
      next: product => {
        this.product.set(product);
        // Predodaberi prvu veličinu koja je na stanju.
        const firstAvailable = product.variants?.find(v => v.stockQuantity > 0) ?? product.variants?.[0];
        this.selectedVariantId.set(firstAvailable?.id ?? null);
        this.selectedImage.set(mainImageOf(product.productImages));
        this.title.setTitle(`${product.productName} · Čarolija`);
        this.loading.set(false);
        this.productService.getRelated(id, 4).subscribe({ next: items => this.related.set(items) });
      },
      error: () => {
        this.product.set(null);
        this.notFound.set(true);
        this.loading.set(false);
      }
    });
  }

  selectVariant(variant: ProductVariant): void {
    this.selectedVariantId.set(variant.id);
    this.setQuantity(this.quantity());
  }

  setQuantity(value: number): void {
    const max = Math.max(1, this.maxQuantity());
    this.quantity.set(Math.min(Math.max(1, Math.floor(value || 1)), max));
  }

  addToCart(): void {
    const product = this.product();
    if (!product) return;
    if (!this.auth.isAuthenticated()) {
      this.router.navigate(['/login'], { queryParams: { returnUrl: this.router.url } });
      return;
    }
    const variant = this.selectedVariant();
    if (this.variants().length && !variant) {
      this.toast.error('Odaberite veličinu.');
      return;
    }
    this.adding.set(true);
    this.cartService.addItem(product.productId, this.quantity(), variant?.id).subscribe({
      next: () => {
        this.adding.set(false);
        const label = variant ? `${product.productName}, ${variant.name}` : product.productName;
        this.toast.success(`${label} (${this.quantity()} kom.) je u košarici.`, { label: 'Košarica', link: '/cart' });
      },
      error: err => {
        this.adding.set(false);
        this.toast.error(errorMessage(err, 'Proizvod nije moguće dodati u košaricu.'));
      }
    });
  }

  toggleFavorite(): void {
    const product = this.product();
    if (!product) return;
    if (!this.auth.isAuthenticated()) {
      this.router.navigate(['/login'], { queryParams: { returnUrl: this.router.url } });
      return;
    }
    this.favorites.toggle(product.productId).subscribe({
      next: ({ isFavorite }) => this.toast.success(isFavorite ? 'Dodano u favorite.' : 'Uklonjeno iz favorita.'),
      error: err => this.toast.error(errorMessage(err, 'Favorit nije sačuvan.'))
    });
  }

  async share(): Promise<void> {
    const product = this.product();
    if (!product) return;
    const url = window.location.href;
    try {
      if (navigator.share) {
        await navigator.share({ title: product.productName, url });
      } else {
        await navigator.clipboard.writeText(url);
        this.toast.success('Link je kopiran.');
      }
    } catch { /* korisnik je odustao */ }
  }
}
