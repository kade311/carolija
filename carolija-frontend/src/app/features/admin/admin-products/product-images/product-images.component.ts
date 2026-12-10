import { Component, OnInit, inject, input, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { HttpEventType } from '@angular/common/http';
import { ProductImage } from '../../../../core/models/productimage.model';
import { ProductImageService } from '../../../../core/services/productimage.service';
import { ProductService } from '../../../../core/services/product.service';
import { ToastService } from '../../../../core/services/toast.service';
import { errorMessage } from '../../../../core/models/labels';
import { IconComponent } from '../../../../shared/components/icon/icon.component';

const MAX_BYTES = 5 * 1024 * 1024;
const ALLOWED = ['image/jpeg', 'image/png', 'image/webp'];

@Component({
  selector: 'app-product-images',
  imports: [RouterLink, IconComponent],
  templateUrl: './product-images.component.html',
  styleUrl: './product-images.component.scss'
})
export class ProductImagesComponent implements OnInit {
  readonly id = input.required<string>();

  private imageService = inject(ProductImageService);
  private productService = inject(ProductService);
  private toast = inject(ToastService);

  readonly images = signal<ProductImage[]>([]);
  readonly productName = signal('');
  readonly categoryId = signal<number | null>(null);
  readonly loading = signal(true);
  readonly uploading = signal(false);
  readonly progress = signal(0);
  readonly errorMessage = signal('');
  readonly deleteTarget = signal<ProductImage | null>(null);
  readonly dragOver = signal(false);

  private get productId(): number { return Number(this.id()); }

  ngOnInit(): void {
    this.productService.getProductAdmin(this.productId).subscribe({
      next: p => { this.productName.set(p.productName); this.categoryId.set(p.categoryID); }
    });
    this.loadImages();
  }

  loadImages(): void {
    this.imageService.getImagesByProductId(this.productId).subscribe({
      next: imgs => {
        this.images.set([...imgs].sort((a, b) => Number(b.isMain) - Number(a.isMain)));
        this.loading.set(false);
      },
      error: () => { this.loading.set(false); this.errorMessage.set('Slike nije moguće učitati.'); }
    });
  }

  onFileInput(event: Event): void {
    const inputEl = event.target as HTMLInputElement;
    this.uploadFiles(Array.from(inputEl.files ?? []));
    inputEl.value = '';
  }

  onDrop(event: DragEvent): void {
    event.preventDefault();
    this.dragOver.set(false);
    this.uploadFiles(Array.from(event.dataTransfer?.files ?? []));
  }

  private uploadFiles(files: File[]): void {
    if (!files.length || this.uploading()) return;
    const valid: File[] = [];
    for (const f of files) {
      if (!ALLOWED.includes(f.type)) { this.toast.error(`${f.name}: dozvoljeni su JPG, PNG i WEBP.`); continue; }
      if (f.size > MAX_BYTES) { this.toast.error(`${f.name}: slika je veća od 5 MB.`); continue; }
      valid.push(f);
    }
    if (valid.length) this.uploadNext(valid, 0);
  }

  private uploadNext(files: File[], index: number): void {
    if (index >= files.length) {
      this.uploading.set(false);
      this.loadImages();
      this.toast.success(files.length > 1 ? `Dodano ${files.length} slika.` : 'Slika je dodana.');
      return;
    }
    this.uploading.set(true);
    this.progress.set(0);
    this.errorMessage.set('');
    this.imageService.uploadImage(this.productId, files[index]).subscribe({
      next: ev => {
        if (ev.type === HttpEventType.UploadProgress) {
          const part = ev.total ? ev.loaded / ev.total : 0;
          this.progress.set(Math.round(((index + part) / files.length) * 100));
        } else if (ev.type === HttpEventType.Response) {
          this.uploadNext(files, index + 1);
        }
      },
      error: err => {
        this.uploading.set(false);
        this.errorMessage.set(errorMessage(err, 'Upload slike nije uspio.'));
        this.loadImages();
      }
    });
  }

  setMain(img: ProductImage): void {
    if (img.isMain) return;
    this.imageService.changeImageToMain(img.imageID).subscribe({
      next: () => {
        this.images.update(list => list
          .map(i => ({ ...i, isMain: i.imageID === img.imageID }))
          .sort((a, b) => Number(b.isMain) - Number(a.isMain)));
        this.toast.success('Glavna slika je promijenjena.');
      },
      error: err => this.toast.error(errorMessage(err, 'Promjena nije uspjela.'))
    });
  }

  confirmDelete(): void {
    const img = this.deleteTarget();
    if (!img) return;
    this.imageService.deleteImage(img.imageID).subscribe({
      next: () => {
        this.deleteTarget.set(null);
        this.toast.success('Slika je obrisana.');
        this.loadImages();
      },
      error: err => {
        this.deleteTarget.set(null);
        this.toast.error(errorMessage(err, 'Brisanje nije uspjelo.'));
      }
    });
  }
}
