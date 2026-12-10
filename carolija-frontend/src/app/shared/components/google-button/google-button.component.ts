import { AfterViewInit, Component, ElementRef, NgZone, OnDestroy, ViewChild, inject, input, output } from '@angular/core';

declare global {
  interface Window {
    google?: any;
  }
}

let scriptPromise: Promise<void> | null = null;

function loadGoogleScript(): Promise<void> {
  if (window.google?.accounts?.id) return Promise.resolve();
  if (!scriptPromise) {
    scriptPromise = new Promise((resolve, reject) => {
      const script = document.createElement('script');
      script.src = 'https://accounts.google.com/gsi/client';
      script.async = true;
      script.defer = true;
      script.onload = () => resolve();
      script.onerror = () => {
        scriptPromise = null;
        reject(new Error('Google skripta se nije učitala.'));
      };
      document.head.appendChild(script);
    });
  }
  return scriptPromise;
}

/**
 * "Nastavi s Google-om" dugme (Google Identity Services).
 * Emituje ID token (credential) koji backend validira.
 */
@Component({
  selector: 'app-google-button',
  standalone: true,
  template: `<div class="google-btn" #container></div>
    @if (failed) { <p class="small muted">Google prijava trenutno nije dostupna.</p> }`,
  styles: [`:host { display: block; } .google-btn { display: flex; justify-content: center; min-height: 44px; } p { text-align: center; margin: .5rem 0 0; }`]
})
export class GoogleButtonComponent implements AfterViewInit, OnDestroy {
  readonly clientId = input.required<string>();
  readonly text = input<'signin_with' | 'signup_with' | 'continue_with'>('continue_with');
  readonly credential = output<string>();

  @ViewChild('container', { static: true }) container!: ElementRef<HTMLDivElement>;
  private zone = inject(NgZone);
  private destroyed = false;
  failed = false;

  async ngAfterViewInit(): Promise<void> {
    try {
      await loadGoogleScript();
    } catch {
      this.failed = true;
      return;
    }
    if (this.destroyed || !window.google?.accounts?.id) return;

    window.google.accounts.id.initialize({
      client_id: this.clientId(),
      callback: (response: { credential: string }) => this.zone.run(() => this.credential.emit(response.credential)),
      ux_mode: 'popup',
      auto_select: false,
      cancel_on_tap_outside: true
    });

    const width = Math.min(Math.max(this.container.nativeElement.offsetWidth, 220), 400);
    window.google.accounts.id.renderButton(this.container.nativeElement, {
      type: 'standard',
      theme: 'outline',
      size: 'large',
      shape: 'pill',
      text: this.text(),
      logo_alignment: 'left',
      locale: 'hr',
      width
    });
  }

  ngOnDestroy(): void {
    this.destroyed = true;
  }
}
