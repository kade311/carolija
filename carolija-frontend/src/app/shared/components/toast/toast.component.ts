import { Component, inject } from '@angular/core';
import { RouterLink } from '@angular/router';
import { ToastService } from '../../../core/services/toast.service';
import { IconComponent } from '../icon/icon.component';

@Component({
  selector: 'app-toasts',
  imports: [RouterLink, IconComponent],
  template: `
    <div class="toast-stack" aria-live="polite">
      @for (toast of toasts.toasts(); track toast.id) {
        <div class="toast" [class]="'toast toast-' + toast.kind">
          <app-icon [name]="toast.kind === 'success' ? 'checkCircle' : toast.kind === 'error' ? 'alert' : 'info'" [size]="20" />
          <span class="msg">{{ toast.message }}</span>
          @if (toast.action) {
            <a [routerLink]="toast.action.link" (click)="toasts.dismiss(toast.id)">{{ toast.action.label }}</a>
          }
          <button type="button" aria-label="Zatvori" (click)="toasts.dismiss(toast.id)"><app-icon name="close" [size]="16" /></button>
        </div>
      }
    </div>
  `,
  styles: [`
    .toast-stack { position: fixed; bottom: 1.25rem; right: 1.25rem; z-index: 300; display: flex; flex-direction: column; gap: .6rem; max-width: min(420px, calc(100vw - 2.5rem)); }
    .toast { display: flex; align-items: center; gap: .7rem; padding: .85rem 1rem; border-radius: 14px; background: var(--green-950); color: #fff; box-shadow: var(--shadow-lg); animation: pop-in .2s var(--ease); font-size: .925rem; }
    .toast-success app-icon { color: var(--sage-300); }
    .toast-error { background: #5b1f17; }
    .toast-error app-icon { color: #ffb4a8; }
    .msg { flex: 1; }
    a { color: var(--sage-300); font-weight: 600; white-space: nowrap; }
    button { background: none; border: 0; color: rgba(255,255,255,.6); cursor: pointer; padding: 2px; display: grid; }
    button:hover { color: #fff; }
    @media (max-width: 520px) { .toast-stack { left: 1rem; right: 1rem; bottom: 1rem; max-width: none; } }
  `]
})
export class ToastComponent {
  readonly toasts = inject(ToastService);
}
