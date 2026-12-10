import { Component, OnInit, inject, signal } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { apiBaseUrl } from '../../../../core/config/api-config';
import { ToastService } from '../../../../core/services/toast.service';
import { errorMessage } from '../../../../core/models/labels';
import { IconComponent } from '../../../../shared/components/icon/icon.component';

interface MigrationStatus { cloudinaryConfigured: boolean; total: number; onCloudinary: number; remaining: number; }
interface MigrationFailure { type: string; id: number; productId?: number; url: string; }
interface MigrationResult { migrated: number; failed: MigrationFailure[]; remaining: number; }

/** Kartica na dashboardu: prebacuje stare (ImgBB) slike na Cloudinary. Vidljiva samo dok ima šta za prebaciti. */
@Component({
  selector: 'app-image-migration',
  imports: [IconComponent],
  template: `
    @if (status(); as s) {
      @if (s.cloudinaryConfigured && s.remaining > 0) {
        <section class="card migration">
          <div class="text">
            <h3><app-icon name="image" [size]="20" /> Prebacivanje slika na Cloudinary</h3>
            <p class="muted">{{ s.remaining }} od {{ s.total }} slika je još na starom servisu. Prebacivanje je sigurno i može se ponoviti.</p>
            @if (failed().length) {
              <p class="small error-text">{{ failed().length }} slika se ne može preuzeti sa starog servisa — ponovo ih uploadajte kod tih biljaka.</p>
            }
          </div>
          <button type="button" class="btn btn-primary" (click)="migrate()" [disabled]="running()">
            @if (running()) { <span class="spinner"></span> Prebacujem… {{ done() }} } @else { Prebaci slike }
          </button>
        </section>
      }
    }
  `,
  styles: [`
    .migration { display: flex; align-items: center; justify-content: space-between; gap: 1rem; margin-bottom: 1.25rem; flex-wrap: wrap; }
    .migration h3 { display: flex; align-items: center; gap: .5rem; margin: 0 0 .25rem; }
    .migration p { margin: 0; }
  `]
})
export class ImageMigrationComponent implements OnInit {
  private http = inject(HttpClient);
  private toast = inject(ToastService);
  private url = `${apiBaseUrl}/api/admin/images`;

  readonly status = signal<MigrationStatus | null>(null);
  readonly running = signal(false);
  readonly done = signal(0);
  readonly failed = signal<MigrationFailure[]>([]);

  ngOnInit(): void {
    this.http.get<MigrationStatus>(`${this.url}/status`).subscribe({ next: s => this.status.set(s), error: () => {} });
  }

  migrate(): void {
    this.running.set(true);
    this.done.set(0);
    this.batch();
  }

  private batch(): void {
    this.http.post<MigrationResult>(`${this.url}/migrate-to-cloudinary?batchSize=10`, {}).subscribe({
      next: r => {
        this.done.update(d => d + r.migrated);
        this.failed.set(r.failed);
        this.status.update(s => s ? { ...s, remaining: r.remaining, onCloudinary: s.total - r.remaining } : s);
        // Nastavi dok ima napretka; slike koje se ne mogu preuzeti ostaju i prekidaju petlju.
        if (r.remaining > 0 && r.migrated > 0) { this.batch(); return; }
        this.running.set(false);
        if (r.remaining === 0) this.toast.success(`Sve slike su na Cloudinaryju (${this.done()} prebačeno).`);
        else this.toast.error(`Prebačeno ${this.done()}, ${r.remaining} slika se ne može preuzeti.`);
      },
      error: err => {
        this.running.set(false);
        this.toast.error(errorMessage(err, 'Prebacivanje slika nije uspjelo.'));
      }
    });
  }
}
