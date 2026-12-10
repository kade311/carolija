import { Component } from '@angular/core';
import { RouterOutlet } from '@angular/router';
import { NavbarComponent } from './shared/components/navbar/navbar.component';
import { FooterComponent } from './shared/components/footer/footer.component';
import { ToastComponent } from './shared/components/toast/toast.component';

@Component({
  selector: 'app-root',
  imports: [RouterOutlet, NavbarComponent, FooterComponent, ToastComponent],
  template: `
    <a href="#main" class="skip-link">Preskoči na sadržaj</a>
    <app-navbar />
    <main id="main"><router-outlet /></main>
    <app-footer />
    <app-toasts />
  `,
  styles: [`
    :host { display: flex; flex-direction: column; min-height: 100vh; }
    main { flex: 1; }
    .skip-link { position: absolute; left: -9999px; top: 0; z-index: 999; background: #fff; padding: .5rem 1rem; }
    .skip-link:focus { left: 1rem; top: 1rem; }
  `]
})
export class AppComponent {}
