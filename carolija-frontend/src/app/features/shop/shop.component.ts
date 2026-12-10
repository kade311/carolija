import { AfterViewInit, Component, DestroyRef, ElementRef, OnDestroy, OnInit, ViewChild, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Params, Router } from '@angular/router';
import { Subject, debounceTime, switchMap, tap, catchError, of } from 'rxjs';
import { Category } from '../../core/models/category.model';
import { Product, ProductFilters } from '../../core/models/product.model';
import { PagedResult } from '../../core/models/paged-result.model';
import { ProductService } from '../../core/services/product.service';
import { CategoryService } from '../../core/services/category.service';
import { ProductCardComponent } from '../../shared/components/product-card/product-card.component';
import { IconComponent } from '../../shared/components/icon/icon.component';

type FilterState = Omit<ProductFilters, 'pageNumber' | 'pageSize'>;

const DEFAULT_FILTERS: FilterState = {
  categoryId: null,
  search: '',
  minPrice: null,
  maxPrice: null,
  sortBy: 'newest',
  lightRequirement: '',
  wateringRequirement: '',
  petFriendly: false,
  inStock: false
};

const PAGE_SIZE = 16;

@Component({
  selector: 'app-shop',
  standalone: true,
  imports: [FormsModule, ProductCardComponent, IconComponent],
  templateUrl: './shop.component.html',
  styleUrls: ['./shop.component.scss']
})
export class ShopComponent implements OnInit, AfterViewInit, OnDestroy {
  private productService = inject(ProductService);
  private categoryService = inject(CategoryService);
  private route = inject(ActivatedRoute);
  private router = inject(Router);
  private destroyRef = inject(DestroyRef);

  @ViewChild('scrollAnchor') scrollAnchor?: ElementRef<HTMLDivElement>;
  private observer?: IntersectionObserver;

  readonly products = signal<Product[]>([]);
  readonly categories = signal<Category[]>([]);
  readonly totalCount = signal(0);
  readonly loading = signal(true);
  readonly loadingMore = signal(false);
  readonly error = signal(false);
  readonly filtersOpen = signal(false);
  readonly skeletons = Array.from({ length: 8 });

  filters: FilterState = { ...DEFAULT_FILTERS };
  private page = 1;
  private readonly reload$ = new Subject<{ append: boolean }>();
  private readonly searchInput$ = new Subject<void>();

  readonly allLoaded = computed(() => this.products().length >= this.totalCount());

  readonly lightOptions = [
    { value: 'Direct', label: 'Direktno sunce' },
    { value: 'Indirect', label: 'Indirektno svjetlo' },
    { value: 'Low', label: 'Polusjena' }
  ];
  readonly waterOptions = [
    { value: 'Low', label: 'Rijetko' },
    { value: 'Moderate', label: 'Umjereno' },
    { value: 'High', label: 'Često' }
  ];
  readonly sortOptions = [
    { value: 'newest', label: 'Najnovije' },
    { value: 'name_asc', label: 'Naziv (A–Ž)' },
    { value: 'price_asc', label: 'Cijena: niža prvo' },
    { value: 'price_desc', label: 'Cijena: viša prvo' }
  ];

  ngOnInit(): void {
    this.categoryService.getCategories().subscribe({ next: data => this.categories.set(data) });

    // switchMap otkazuje zastarjele zahtjeve – rezultati uvijek odgovaraju trenutnim filterima.
    this.reload$
      .pipe(
        tap(({ append }) => {
          if (append) this.loadingMore.set(true);
          else { this.loading.set(true); this.page = 1; }
          this.error.set(false);
        }),
        switchMap(({ append }) =>
          this.productService.getProducts({ ...this.filters, sortBy: this.effectiveSort, pageNumber: append ? this.page + 1 : 1, pageSize: PAGE_SIZE }).pipe(
            catchError(() => {
              this.error.set(true);
              return of(null as PagedResult<Product> | null);
            }),
            tap(result => this.applyResult(result, append))
          )
        ),
        takeUntilDestroyed(this.destroyRef)
      )
      .subscribe();

    this.searchInput$
      .pipe(debounceTime(350), takeUntilDestroyed(this.destroyRef))
      .subscribe(() => this.applyFilters());

    this.route.queryParamMap.pipe(takeUntilDestroyed(this.destroyRef)).subscribe(params => {
      this.filters = {
        categoryId: params.get('categoryId') ? Number(params.get('categoryId')) : null,
        search: params.get('search') ?? '',
        minPrice: params.get('minPrice') ? Number(params.get('minPrice')) : null,
        maxPrice: params.get('maxPrice') ? Number(params.get('maxPrice')) : null,
        sortBy: params.get('sortBy') ?? DEFAULT_FILTERS.sortBy,
        lightRequirement: params.get('lightRequirement') ?? '',
        wateringRequirement: params.get('wateringRequirement') ?? '',
        petFriendly: params.get('petFriendly') === 'true',
        inStock: params.get('inStock') === 'true'
      };
      this.reload$.next({ append: false });
    });
  }

  ngAfterViewInit(): void {
    if (!this.scrollAnchor || typeof IntersectionObserver === 'undefined') return;
    this.observer = new IntersectionObserver(
      entries => {
        if (entries.some(e => e.isIntersecting)) this.loadMore();
      },
      { rootMargin: '0px 0px 400px 0px' }
    );
    this.observer.observe(this.scrollAnchor.nativeElement);
  }

  ngOnDestroy(): void {
    this.observer?.disconnect();
  }

  get activeFilterCount(): number {
    const f = this.filters;
    return [f.categoryId, f.minPrice != null, f.maxPrice != null, f.lightRequirement, f.wateringRequirement, f.petFriendly, f.inStock].filter(Boolean).length;
  }

  /** Uz pretragu i podrazumijevano sortiranje, najsličniji nazivi idu prvi (tolerantno na greške u kucanju). */
  get effectiveSort(): string {
    return this.filters.search?.trim() && this.filters.sortBy === DEFAULT_FILTERS.sortBy ? 'relevance' : (this.filters.sortBy ?? DEFAULT_FILTERS.sortBy!);
  }

  get selectedCategoryName(): string {
    return this.categories().find(c => c.categoryID === this.filters.categoryId)?.categoryName ?? '';
  }

  onSearchInput(): void {
    this.searchInput$.next();
  }

  setCategory(id: number | null): void {
    this.filters.categoryId = id;
    this.applyFilters();
  }

  toggleValue(key: 'lightRequirement' | 'wateringRequirement', value: string): void {
    this.filters[key] = this.filters[key] === value ? '' : value;
    this.applyFilters();
  }

  onPriceChange(): void {
    if (this.filters.minPrice != null && this.filters.minPrice < 0) this.filters.minPrice = 0;
    if (this.filters.maxPrice != null && this.filters.minPrice != null && this.filters.maxPrice < this.filters.minPrice) {
      this.filters.maxPrice = this.filters.minPrice;
    }
    this.searchInput$.next();
  }

  /** Upisuje filtere u URL (moze se podijeliti link, back dugme radi), sto pokrece ucitavanje. */
  applyFilters(): void {
    const f = this.filters;
    const queryParams: Params = {
      categoryId: f.categoryId || null,
      search: f.search?.trim() || null,
      minPrice: f.minPrice ?? null,
      maxPrice: f.maxPrice ?? null,
      sortBy: f.sortBy !== DEFAULT_FILTERS.sortBy ? f.sortBy : null,
      lightRequirement: f.lightRequirement || null,
      wateringRequirement: f.wateringRequirement || null,
      petFriendly: f.petFriendly ? 'true' : null,
      inStock: f.inStock ? 'true' : null
    };
    this.router.navigate([], { relativeTo: this.route, queryParams, replaceUrl: true });
  }

  clearFilters(): void {
    this.filters = { ...DEFAULT_FILTERS };
    this.applyFilters();
  }

  retry(): void {
    this.reload$.next({ append: false });
  }

  loadMore(): void {
    if (this.loading() || this.loadingMore() || this.allLoaded() || this.error()) return;
    this.reload$.next({ append: true });
  }

  trackById(_: number, p: Product): number {
    return p.productId;
  }

  private applyResult(result: PagedResult<Product> | null, append: boolean): void {
    this.loading.set(false);
    this.loadingMore.set(false);
    if (!result) return;

    this.page = result.pageNumber;
    this.totalCount.set(result.totalCount);
    this.products.set(append ? [...this.products(), ...result.items] : result.items);

    // Ako stranica nije dovoljno visoka za scroll, ucitaj jos.
    queueMicrotask(() => {
      if (!this.allLoaded() && document.documentElement.scrollHeight <= window.innerHeight + 200) this.loadMore();
    });
  }
}
