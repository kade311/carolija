import { Component, OnInit, inject, input, signal } from '@angular/core';
import { FormArray, FormBuilder, FormGroup, FormControl, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { ProductService } from '../../../../core/services/product.service';
import { CategoryService } from '../../../../core/services/category.service';
import { ToastService } from '../../../../core/services/toast.service';
import { Category } from '../../../../core/models/category.model';
import { errorMessage } from '../../../../core/models/labels';
import { IconComponent } from '../../../../shared/components/icon/icon.component';

interface VariantForm {
  id: FormControl<number | null>;
  name: FormControl<string>;
  price: FormControl<number | null>;
  stockQuantity: FormControl<number>;
}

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
    description: ['', [Validators.maxLength(2000)]],
    variants: this.fb.array<FormGroup<VariantForm>>([])
  });

  get variants(): FormArray<FormGroup<VariantForm>> {
    return this.form.controls.variants;
  }

  get hasSizes(): boolean {
    return this.variants.length > 0;
  }

  private variantGroup(v?: { id?: number | null; name: string; price: number; stockQuantity: number }): FormGroup<VariantForm> {
    return new FormGroup<VariantForm>({
      id: new FormControl<number | null>(v?.id ?? null),
      name: new FormControl(v?.name ?? '', { nonNullable: true, validators: [Validators.required, Validators.maxLength(50)] }),
      price: new FormControl<number | null>(v?.price ?? null, [Validators.required, Validators.min(0.01)]),
      stockQuantity: new FormControl(v?.stockQuantity ?? 0, { nonNullable: true, validators: [Validators.required, Validators.min(0)] })
    });
  }

  addVariant(): void {
    if (this.variants.length >= 10) return;
    if (this.variants.length === 0) {
      // Prva veličina preuzima trenutnu cijenu i zalihu biljke.
      const v = this.form.getRawValue();
      this.variants.push(this.variantGroup({ name: 'Mala', price: Number(v.price) || 0, stockQuantity: Number(v.stockQuantity) || 0 }));
      this.variants.push(this.variantGroup({ name: 'Velika', price: (Number(v.price) || 0) + 4, stockQuantity: 0 }));
    } else {
      this.variants.push(this.variantGroup());
    }
    this.syncSimpleFields();
    this.form.markAsDirty();
  }

  removeVariant(index: number): void {
    const removed = this.variants.at(index).getRawValue();
    this.variants.removeAt(index);
    if (this.variants.length === 0) {
      // Zadnja veličina obrisana: biljka ponovo ima jednu cijenu/zalihu.
      this.form.controls.price.setValue(removed.price);
      this.form.controls.stockQuantity.setValue(removed.stockQuantity);
    }
    this.syncSimpleFields();
    this.form.markAsDirty();
  }

  /** Sa veličinama, cijena i zaliha biljke se računaju iz veličina (polja se zaključaju). */
  private syncSimpleFields(): void {
    const price = this.form.controls.price;
    const stock = this.form.controls.stockQuantity;
    if (this.hasSizes) { price.disable({ emitEvent: false }); stock.disable({ emitEvent: false }); }
    else { price.enable({ emitEvent: false }); stock.enable({ emitEvent: false }); }
  }

  get sizesSummary(): string {
    const list = this.variants.getRawValue().filter(v => Number(v.price) > 0);
    if (!list.length) return '';
    const min = Math.min(...list.map(v => Number(v.price)));
    const total = list.reduce((s, v) => s + (Number(v.stockQuantity) || 0), 0);
    return `Od ${min.toFixed(2).replace('.', ',')} KM · ukupno ${total} kom.`;
  }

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
          this.variants.clear();
          (p.variants ?? []).forEach(v => this.variants.push(this.variantGroup(v)));
          this.syncSimpleFields();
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
    const variants = value.variants.map(v => ({
      id: v.id,
      name: v.name.trim(),
      price: Number(v.price),
      stockQuantity: Math.floor(Number(v.stockQuantity))
    }));
    if (variants.length) {
      value.price = Math.min(...variants.map(v => v.price));
      value.stockQuantity = variants.reduce((s, v) => s + v.stockQuantity, 0);
    }
    const payload = {
      name: value.name.trim(),
      description: value.description,
      price: Number(value.price),
      categoryId: Number(value.categoryId),
      lightRequirement: value.lightRequirement,
      wateringRequirement: value.wateringRequirement,
      isPetFriendly: value.isPetFriendly,
      stockQuantity: Math.floor(Number(value.stockQuantity)),
      variants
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
