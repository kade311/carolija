import { Component, OnInit, ViewChild, inject, input, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { AuthService } from '../../../core/services/auth.service';
import { AuthConfigService } from '../../../core/services/auth-config.service';
import { ToastService } from '../../../core/services/toast.service';
import { errorMessage } from '../../../core/models/labels';
import { TurnstileComponent } from '../../../shared/components/turnstile/turnstile.component';
import { GoogleButtonComponent } from '../../../shared/components/google-button/google-button.component';
import { IconComponent } from '../../../shared/components/icon/icon.component';

@Component({
  selector: 'app-login',
  imports: [ReactiveFormsModule, RouterLink, TurnstileComponent, GoogleButtonComponent, IconComponent],
  templateUrl: './login.component.html'
})
export class LoginComponent implements OnInit {
  @ViewChild(TurnstileComponent) turnstileComponent?: TurnstileComponent;

  readonly returnUrl = input<string>();
  readonly expired = input<string>();

  private fb = inject(FormBuilder);
  private router = inject(Router);
  private authService = inject(AuthService);
  private authConfig = inject(AuthConfigService);
  private toast = inject(ToastService);

  readonly showPassword = signal(false);
  readonly errorMessage = signal('');
  readonly submitting = signal(false);
  readonly configLoaded = signal(false);
  readonly turnstileSiteKey = signal('');
  readonly googleClientId = signal('');
  turnstileToken = '';

  readonly loginForm = this.fb.nonNullable.group({
    email: ['', [Validators.required, Validators.email]],
    password: ['', [Validators.required]]
  });

  ngOnInit(): void {
    this.authConfig.config$.subscribe(config => {
      this.turnstileSiteKey.set(config.turnstileSiteKey ?? '');
      this.googleClientId.set(config.googleClientId ?? '');
      this.configLoaded.set(true);
    });
  }

  get needsTurnstile(): boolean {
    return !!this.turnstileSiteKey();
  }

  onLogin(): void {
    this.errorMessage.set('');
    if (this.loginForm.invalid) {
      this.loginForm.markAllAsTouched();
      return;
    }
    if (this.needsTurnstile && !this.turnstileToken) {
      this.errorMessage.set('Potvrdite da niste robot.');
      return;
    }
    if (this.submitting()) return;

    this.submitting.set(true);
    this.authService.login({ ...this.loginForm.getRawValue(), turnstileToken: this.turnstileToken }).subscribe({
      next: res => this.onSuccess(res.user.firstName),
      error: err => {
        this.submitting.set(false);
        this.errorMessage.set(errorMessage(err, 'Pogrešan email ili lozinka.'));
        this.turnstileToken = '';
        this.turnstileComponent?.reset();
      }
    });
  }

  onGoogleCredential(credential: string): void {
    this.errorMessage.set('');
    this.submitting.set(true);
    this.authService.loginWithGoogle(credential).subscribe({
      next: res => this.onSuccess(res.user.firstName),
      error: err => {
        this.submitting.set(false);
        this.errorMessage.set(errorMessage(err, 'Google prijava nije uspjela.'));
      }
    });
  }

  private onSuccess(firstName: string): void {
    this.toast.success(firstName ? `Dobro došli, ${firstName}!` : 'Uspješno ste prijavljeni.');
    const target = this.returnUrl();
    this.router.navigateByUrl(target && target.startsWith('/') && !target.startsWith('//') ? target : '/');
  }
}
