import { Component, HostListener, inject, signal } from '@angular/core';
import { NavigationEnd, Router, RouterLink, RouterLinkActive } from '@angular/router';
import { FormsModule } from '@angular/forms';
import { filter } from 'rxjs';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { AuthService } from '../../../core/services/auth.service';
import { CartService } from '../../../core/services/cart.service';
import { FavoriteService } from '../../../core/services/favorite.service';
import { IconComponent } from '../icon/icon.component';

@Component({
  selector: 'app-navbar',
  imports: [RouterLink, RouterLinkActive, FormsModule, IconComponent],
  templateUrl: './navbar.component.html',
  styleUrl: './navbar.component.scss'
})
export class NavbarComponent {
  readonly auth = inject(AuthService);
  readonly cart = inject(CartService);
  readonly favorites = inject(FavoriteService);
  private router = inject(Router);

  readonly menuOpen = signal(false);
  readonly userMenuOpen = signal(false);
  readonly showLogoutModal = signal(false);
  readonly scrolled = signal(false);
  search = '';

  constructor() {
    this.router.events
      .pipe(filter(e => e instanceof NavigationEnd), takeUntilDestroyed())
      .subscribe(() => {
        this.menuOpen.set(false);
        this.userMenuOpen.set(false);
      });
  }

  @HostListener('window:scroll')
  onScroll(): void {
    this.scrolled.set(window.scrollY > 8);
  }

  @HostListener('document:keydown.escape')
  onEscape(): void {
    this.userMenuOpen.set(false);
    this.menuOpen.set(false);
    this.showLogoutModal.set(false);
  }

  @HostListener('document:click', ['$event'])
  onDocumentClick(event: MouseEvent): void {
    const target = event.target as HTMLElement;
    if (!target.closest('.user-menu')) this.userMenuOpen.set(false);
  }

  submitSearch(): void {
    const term = this.search.trim();
    this.router.navigate(['/shop'], { queryParams: term ? { search: term } : {} });
    this.search = '';
  }

  confirmLogout(): void {
    this.showLogoutModal.set(true);
    this.userMenuOpen.set(false);
    this.menuOpen.set(false);
  }

  logout(): void {
    this.showLogoutModal.set(false);
    this.auth.logout();
  }
}
