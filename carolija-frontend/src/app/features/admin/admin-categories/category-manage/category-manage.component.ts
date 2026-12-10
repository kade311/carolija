import { Component, OnInit, inject, input, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { CategoryService } from '../../../../core/services/category.service';
import { ToastService } from '../../../../core/services/toast.service';
import { errorMessage } from '../../../../core/models/labels';
import { IconComponent } from '../../../../shared/components/icon/icon.component';

const MAX_IMAGE_BYTES = 5 * 1024 * 1024;
const ALLOWED_TYPES = ['image/jpeg', 'image/png', 'image/webp'];

@Component({
  selector: 'app-category-manage',
  imports: [FormsModule, RouterLink, IconComponent],
  templateUrl: './category-manage.component.html',
  styleUrl: './category-manage.component.scss'
})
export class CategoryManageComponent implements OnInit {
  readonly id = input<string>();

  private categoryService = inject(CategoryService);
  private toast = inject(ToastService);
  private router = inject(Router);

  readonly isEditMode = signal(false);
  readonly submitting = signal(false);
  readonly errorMessage = signal('');
  readonly imagePreview = signal<string | null>(null);
  selectedFile: File | null = null;
  categoryData = { name: '', description: '' };

  ngOnInit(): void {
    const id = Number(this.id());
    if (id) {
      this.isEditMode.set(true);
      this.categoryService.getCategoryAdminById(id).subscribe({
        next: data => {
          this.categoryData = { name: data.categoryName, description: data.categoryDescription || '' };
          this.imagePreview.set(data.imageUrl || null);
        },
        error: () => this.errorMessage.set('Kategorija nije pronađena.')
      });
    }
  }

  onFileSelected(event: Event): void {
    const file = (event.target as HTMLInputElement).files?.[0];
    if (!file) return;
    if (!ALLOWED_TYPES.includes(file.type)) {
      this.errorMessage.set('Dozvoljeni formati su JPG, PNG i WEBP.');
      return;
    }
    if (file.size > MAX_IMAGE_BYTES) {
      this.errorMessage.set('Maksimalna veličina slike je 5 MB.');
      return;
    }
    this.errorMessage.set('');
    this.selectedFile = file;
    const reader = new FileReader();
    reader.onload = () => this.imagePreview.set(reader.result as string);
    reader.readAsDataURL(file);
  }

  onSubmit(): void {
    if (this.submitting()) return;
    if (!this.categoryData.name.trim()) {
      this.errorMessage.set('Unesite naziv kategorije.');
      return;
    }

    this.submitting.set(true);
    this.errorMessage.set('');
    const { name, description } = this.categoryData;
    const request = this.isEditMode()
      ? this.categoryService.updateCategory(Number(this.id()), name.trim(), description, this.selectedFile)
      : this.categoryService.addCategory(name.trim(), description, this.selectedFile);

    request.subscribe({
      next: () => {
        this.toast.success(this.isEditMode() ? 'Kategorija je sačuvana.' : 'Kategorija je kreirana.');
        this.router.navigate(['/admin/categories']);
      },
      error: err => {
        this.submitting.set(false);
        this.errorMessage.set(errorMessage(err, 'Spremanje kategorije nije uspjelo.'));
      }
    });
  }
}
