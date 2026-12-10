import { Component, OnInit, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { Product } from '../../core/models/product.model';
import { Category } from '../../core/models/category.model';
import { mainImageOf } from '../../core/models/labels';
import { ProductService } from '../../core/services/product.service';
import { CategoryService } from '../../core/services/category.service';
import { AuthService } from '../../core/services/auth.service';
import { CarouselComponent } from '../../shared/components/carousel/carousel.component';
import { IconComponent } from '../../shared/components/icon/icon.component';

@Component({
  selector: 'app-home',
  imports: [RouterLink, CarouselComponent, IconComponent],
  templateUrl: './home.component.html',
  styleUrl: './home.component.scss'
})
export class HomeComponent implements OnInit {
  private productService = inject(ProductService);
  private categoryService = inject(CategoryService);
  readonly auth = inject(AuthService);

  readonly latest = signal<Product[]>([]);

  heroImage(index: number): string | null {
    const product = this.latest()[index];
    return mainImageOf(product?.productImages) || null;
  }
  readonly categories = signal<Category[]>([]);
  readonly loadingProducts = signal(true);
  readonly loadingCategories = signal(true);
  readonly skeletons = Array.from({ length: 4 });

  readonly benefits = [
    { icon: 'greenhouse', title: 'Iz našeg plastenika', text: 'Svaku biljku sami razmnožavamo i njegujemo — bez posrednika.' },
    { icon: 'shield', title: 'Zdrave i prilagođene', text: 'Biljke su naviknute na naše uslove pa se lakše primaju kod vas.' },
    { icon: 'truck', title: 'Pažljivo pakovanje', text: 'Pakujemo ih kao za sebe i dogovaramo dostavu ili preuzimanje.' },
    { icon: 'chat', title: 'Savjeti za njegu', text: 'Uz svaku biljku rado ćemo vam reći kako da je održite sretnom.' }
  ];

  ngOnInit(): void {
    this.productService.getLatestProducts(12).subscribe({
      next: data => { this.latest.set(data); this.loadingProducts.set(false); },
      error: () => this.loadingProducts.set(false)
    });

    this.categoryService.getCategories().subscribe({
      next: data => { this.categories.set(data); this.loadingCategories.set(false); },
      error: () => this.loadingCategories.set(false)
    });
  }
}
