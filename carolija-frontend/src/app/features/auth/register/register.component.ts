import { Component, OnInit, ViewChild, computed, inject, input, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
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
  selector: 'app-register',
  imports: [ReactiveFormsModule, RouterLink, TurnstileComponent, GoogleButtonComponent, IconComponent],
  templateUrl: './register.component.html'
})
export class RegisterComponent implements OnInit {
  @ViewChild(TurnstileComponent) turnstileComponent?: TurnstileComponent;

  readonly returnUrl = input<string>();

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

  readonly registerForm = this.fb.nonNullable.group({
    firstName: ['', [Validators.required, Validators.maxLength(100)]],
    lastName: ['', [Validators.maxLength(100)]],
    email: ['', [Validators.required, Validators.email]],
    password: ['', [Validators.required, Validators.minLength(8), Validators.pattern(/^(?=.*[a-z])(?=.*[A-Z])(?=.*\d).+$/)]],
    acceptTerms: [false, Validators.requiredTrue]
  });

  private readonly password = toSignal(this.registerForm.controls.password.valueChanges, { initialValue: '' });
  readonly checks = computed(() => {
    const value = this.password();
    return {
      length: value.length >= 8,
      upper: /[A-Z]/.test(value),
      lower: /[a-z]/.test(value),
      digit: /\d/.test(value)
    };
  });

  ngOnInit(): void {
    this.authConfig.config$.subscribe(config => {
      this.turnstileSiteKey.set(config.turnstileSiteKey ?? '');
      this.googleClientId.set(config.googleClientId ?? '');
      this.configLoaded.set(true);
    });
  }

  invalid(name: keyof typeof this.registerForm.controls): boolean {
    const control = this.registerForm.controls[name];
    return control.invalid && control.touched;
  }

  onRegister(): void {
    this.errorMessage.set('');
    if (this.registerForm.invalid) {
      this.registerForm.markAllAsTouched();
      return;
    }
    if (this.turnstileSiteKey() && !this.turnstileToken) {
      this.errorMessage.set('Potvrdite da niste robot.');
      return;
    }
    if (this.submitting()) return;

    const { acceptTerms, ...data } = this.registerForm.getRawValue();
    this.submitting.set(true);
    this.authService.register({ ...data, turnstileToken: this.turnstileToken }).subscribe({
      next: res => this.onSuccess(res.user.firstName),
      error: err => {
        this.submitting.set(false);
        this.errorMessage.set(errorMessage(err, 'Registracija nije uspjela.'));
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
    this.toast.success(firstName ? `Dobro došli u Čaroliju, ${firstName}!` : 'Nalog je kreiran.');
    const target = this.returnUrl();
    this.router.navigateByUrl(target && target.startsWith('/') && !target.startsWith('//') ? target : '/');
  }
}
