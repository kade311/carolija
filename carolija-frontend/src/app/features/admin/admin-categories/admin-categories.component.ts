import { Component, OnInit, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { CategoryService } from '../../../core/services/category.service';
import { ToastService } from '../../../core/services/toast.service';
import { Category } from '../../../core/models/category.model';
import { errorMessage } from '../../../core/models/labels';
import { IconComponent } from '../../../shared/components/icon/icon.component';

type ModalType = 'delete' | 'restore' | 'permanent';

@Component({
  selector: 'app-admin-categories',
  imports: [RouterLink, IconComponent],
  templateUrl: './admin-categories.component.html',
  styleUrl: './admin-categories.component.scss'
})
export class AdminCategoriesComponent implements OnInit {
  private categoryService = inject(CategoryService);
  private toast = inject(ToastService);

  readonly categories = signal<Category[]>([]);
  readonly loading = signal(true);
  readonly modal = signal<{ category: Category; type: ModalType } | null>(null);
  readonly working = signal(false);

  ngOnInit(): void {
    this.load();
  }

  load(): void {
    this.categoryService.getCategoriesAdmin().subscribe({
      next: data => { this.categories.set(data); this.loading.set(false); },
      error: err => { this.loading.set(false); this.toast.error(errorMessage(err, 'Kategorije nije moguće učitati.')); }
    });
  }

  confirm(): void {
    const current = this.modal();
    if (!current) return;
    const { category, type } = current;
    const request = type === 'permanent'
      ? this.categoryService.permanentlyDeleteCategory(category.categoryID)
      : type === 'delete'
        ? this.categoryService.softDeleteCategory(category.categoryID)
        : this.categoryService.restoreCategory(category.categoryID);

    const messages: Record<ModalType, string> = {
      delete: `Kategorija „${category.categoryName}“ je sakrivena iz shopa.`,
      restore: `Kategorija „${category.categoryName}“ je ponovo vidljiva.`,
      permanent: `Kategorija „${category.categoryName}“ je trajno obrisana.`
    };

    this.working.set(true);
    request.subscribe({
      next: () => {
        this.working.set(false);
        this.modal.set(null);
        this.toast.success(messages[type]);
        this.load();
      },
      error: err => {
        this.working.set(false);
        this.modal.set(null);
        this.toast.error(errorMessage(err, 'Radnja nije uspjela.'));
      }
    });
  }
}
