import { Component, OnInit, inject, input, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { ProductService } from '../../../../core/services/product.service';
import { CategoryService } from '../../../../core/services/category.service';
import { ToastService } from '../../../../core/services/toast.service';
import { Category } from '../../../../core/models/category.model';
import { errorMessage } from '../../../../core/models/labels';
import { IconComponent } from '../../../../shared/components/icon/icon.component';

@Component({
  selector: 'app-product-manage',
  imports: [ReactiveFormsModule, RouterLink, IconComponent],
  templateUrl: './product-manage.component.html',
  styleUrl: './product-manage.component.scss'
})
export class ProductManageComponent implements OnInit {
  /** :catId pri kreiranju, :id pri uredjivanju. */
  readonly catId = input<string>();
  readonly id = input<string>();

  private fb = inject(FormBuilder);
  private productService = inject(ProductService);
  private categoryService = inject(CategoryService);
  private toast = inject(ToastService);
  private router = inject(Router);

  readonly isEditMode = signal(false);
  readonly loading = signal(false);
  readonly submitting = signal(false);
  readonly errorMessage = signal('');
  readonly categories = signal<Category[]>([]);

  readonly lightOptions = [
    { value: 'Direct', label: 'Direktno sunce', icon: 'sun' },
    { value: 'Indirect', label: 'Indirektno', icon: 'sun' },
    { value: 'Low', label: 'Polusjena', icon: 'sun' }
  ];
  readonly waterOptions = [
    { value: 'Low', label: 'Rijetko' },
    { value: 'Moderate', label: 'Umjereno' },
    { value: 'High', label: 'Često' }
  ];

  readonly form = this.fb.nonNullable.group({
    name: ['', [Validators.required, Validators.maxLength(150)]],
    categoryId: [0, [Validators.required, Validators.min(1)]],
    price: [null as number | null, [Validators.required, Validators.min(0.01)]],
    stockQuantity: [1, [Validators.required, Validators.min(0)]],
    lightRequirement: ['Indirect'],
    wateringRequirement: ['Moderate'],
    isPetFriendly: [false],
    description: ['', [Validators.maxLength(2000)]]
  });

  ngOnInit(): void {
    this.categoryService.getCategoriesAdmin().subscribe({ next: cats => this.categories.set(cats.filter(c => !c.isDeleted)) });

    const productId = Number(this.id());
    if (productId) {
      this.isEditMode.set(true);
      this.loading.set(true);
      this.productService.getProductAdmin(productId).subscribe({
        next: p => {
          this.form.reset({
            name: p.productName,
            categoryId: p.categoryID,
            price: p.productPrice,
            stockQuantity: p.stockQuantity,
            lightRequirement: p.lightRequirement || 'Indirect',
            wateringRequirement: p.wateringRequirement || 'Moderate',
            isPetFriendly: p.isPetFriendly,
            description: p.productDescription ?? ''
          });
          this.loading.set(false);
        },
        error: () => {
          this.loading.set(false);
          this.errorMessage.set('Biljka nije pronađena.');
        }
      });
    } else if (this.catId()) {
      this.form.controls.categoryId.setValue(Number(this.catId()));
    }
  }

  get backCategoryId(): number {
    return this.form.controls.categoryId.value || Number(this.catId()) || 0;
  }

  invalid(name: keyof typeof this.form.controls): boolean {
    const control = this.form.controls[name];
    return control.invalid && control.touched;
  }

  onSubmit(): void {
    if (this.form.invalid || this.submitting()) {
      this.form.markAllAsTouched();
      return;
    }
    const value = this.form.getRawValue();
    const payload = {
      name: value.name.trim(),
      description: value.description,
      price: Number(value.price),
      categoryId: Number(value.categoryId),
      lightRequirement: value.lightRequirement,
      wateringRequirement: value.wateringRequirement,
      isPetFriendly: value.isPetFriendly,
      stockQuantity: Math.floor(Number(value.stockQuantity))
    };

    this.submitting.set(true);
    this.errorMessage.set('');

    if (this.isEditMode()) {
      this.productService.updateProduct(Number(this.id()), payload).subscribe({
        next: () => {
          this.toast.success('Izmjene su sačuvane.');
          this.router.navigate(['/admin/products', payload.categoryId]);
        },
        error: err => this.fail(err)
      });
    } else {
      this.productService.addProduct(payload).subscribe({
        next: created => {
          this.toast.success('Biljka je kreirana — dodajte joj slike.');
          this.router.navigate(['/admin/products/images', created.productId]);
        },
        error: err => this.fail(err)
      });
    }
  }

  private fail(err: unknown): void {
    this.submitting.set(false);
    this.errorMessage.set(errorMessage(err, 'Spremanje biljke nije uspjelo.'));
  }
}
