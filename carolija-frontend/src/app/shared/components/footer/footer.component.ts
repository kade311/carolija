import { Component } from '@angular/core';
import { RouterLink } from '@angular/router';
import { IconComponent } from '../icon/icon.component';
import { facebookUrl } from '../../../core/config/api-config';

@Component({
  selector: 'app-footer',
  imports: [RouterLink, IconComponent],
  template: `
    <footer class="site-footer">
      <div class="container footer-grid">
        <div class="footer-brand">
          <a routerLink="/" class="brand">
            <span class="brand-mark"><app-icon name="sprout" [size]="20" /></span>
            <span>Čarolija</span>
          </a>
          <p>Biljke uzgojene s ljubavlju u našem plasteniku — od reznice do vašeg doma.</p>
          @if (facebookUrl) {
            <a [href]="facebookUrl" target="_blank" rel="noopener" class="social"><app-icon name="facebook" [size]="18" /> Pratite nas na Facebooku</a>
          }
        </div>
        <div>
          <h4>Kupovina</h4>
          <a routerLink="/shop">Sve biljke</a>
          <a routerLink="/shop" [queryParams]="{ petFriendly: true }">Sigurne za ljubimce</a>
          <a routerLink="/shop" [queryParams]="{ sortBy: 'newest' }">Novo u ponudi</a>
        </div>
        <div>
          <h4>Moj nalog</h4>
          <a routerLink="/profile">Profil</a>
          <a routerLink="/orders">Narudžbe</a>
          <a routerLink="/favorites">Favoriti</a>
        </div>
        <div>
          <h4>Kako naručiti</h4>
          <p class="small">Dodajte biljke u košaricu i potvrdite narudžbu. Javit ćemo vam se telefonom radi potvrde i dogovora oko dostave.</p>
        </div>
      </div>
      <div class="container footer-bottom">
        <span>© {{ year }} Čarolija. Sva prava zadržana.</span>
        <span>Uzgojeno u plasteniku 🌱</span>
      </div>
    </footer>
  `,
  styles: [`
    .site-footer { background: var(--green-950); color: #c9d6cd; margin-top: auto; }
    .footer-grid { display: grid; grid-template-columns: 1.6fr 1fr 1fr 1.3fr; gap: 2.5rem; padding-top: 3.5rem; padding-bottom: 2.5rem; }
    .brand { display: inline-flex; align-items: center; gap: .6rem; color: #fff; font-family: var(--font-display); font-size: 1.35rem; font-weight: 700; margin-bottom: .9rem; }
    .brand-mark { width: 34px; height: 34px; border-radius: 10px; display: grid; place-items: center; background: var(--green-700); color: var(--sage-100); }
    p { color: #9fb2a6; font-size: .925rem; max-width: 320px; }
    h4 { font-family: var(--font-body); font-size: .8rem; letter-spacing: .12em; text-transform: uppercase; color: #fff; margin-bottom: 1rem; }
    a:not(.brand) { display: flex; align-items: center; gap: .4rem; color: #c9d6cd; font-size: .925rem; padding: .25rem 0; }
    a:not(.brand):hover { color: #fff; }
    .footer-bottom { display: flex; justify-content: space-between; flex-wrap: wrap; gap: .5rem; padding-top: 1.25rem; padding-bottom: 1.5rem; border-top: 1px solid rgba(255,255,255,.08); font-size: .825rem; color: #87998e; }
    @media (max-width: 860px) { .footer-grid { grid-template-columns: 1fr 1fr; } }
    @media (max-width: 520px) { .footer-grid { grid-template-columns: 1fr; gap: 1.75rem; } }
  `]
})
export class FooterComponent {
  readonly facebookUrl = facebookUrl;
  readonly year = new Date().getFullYear();
}
