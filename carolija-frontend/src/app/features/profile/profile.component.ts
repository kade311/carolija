import { Component, OnInit, inject, signal } from '@angular/core';
import { DatePipe, DecimalPipe } from '@angular/common';
import { AbstractControl, FormBuilder, ReactiveFormsModule, ValidationErrors, Validators } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { ProfileService } from '../../core/services/profile.service';
import { AuthService } from '../../core/services/auth.service';
import { ToastService } from '../../core/services/toast.service';
import { UserProfile } from '../../core/models/profile.model';
import { errorMessage } from '../../core/models/labels';
import { IconComponent } from '../../shared/components/icon/icon.component';

const PHONE_PATTERN = /^[0-9+()\-\s/]{0,30}$/;
const STRONG_PASSWORD = /^(?=.*[a-z])(?=.*[A-Z])(?=.*\d).{8,}$/;

function passwordsMatch(group: AbstractControl): ValidationErrors | null {
  const next = group.get('newPassword')?.value;
  const confirm = group.get('confirmPassword')?.value;
  return next && confirm && next !== confirm ? { mismatch: true } : null;
}

@Component({
  selector: 'app-profile',
  standalone: true,
  imports: [ReactiveFormsModule, RouterLink, DatePipe, DecimalPipe, IconComponent],
  templateUrl: './profile.component.html',
  styleUrl: './profile.component.scss'
})
export class ProfileComponent implements OnInit {
  private fb = inject(FormBuilder);
  private profileService = inject(ProfileService);
  private toast = inject(ToastService);
  readonly auth = inject(AuthService);

  readonly profile = signal<UserProfile | null>(null);
  readonly loading = signal(true);
  readonly saving = signal(false);
  readonly savingPassword = signal(false);
  readonly tab = signal<'details' | 'security'>('details');
  readonly passwordError = signal('');

  readonly form = this.fb.nonNullable.group({
    firstName: ['', [Validators.required, Validators.maxLength(100)]],
    lastName: ['', [Validators.maxLength(100)]],
    phone: ['', [Validators.pattern(PHONE_PATTERN)]],
    address: ['', [Validators.maxLength(250)]],
    city: ['', [Validators.maxLength(100)]],
    postalCode: ['', [Validators.maxLength(20)]],
    deliveryNote: ['', [Validators.maxLength(500)]],
    newsletterOptIn: [false]
  });

  readonly passwordForm = this.fb.nonNullable.group({
    currentPassword: [''],
    newPassword: ['', [Validators.required, Validators.pattern(STRONG_PASSWORD)]],
    confirmPassword: ['', [Validators.required]]
  }, { validators: passwordsMatch });

  ngOnInit(): void {
    this.profileService.get().subscribe({
      next: profile => this.applyProfile(profile),
      error: () => this.loading.set(false)
    });
  }

  applyProfile(profile: UserProfile): void {
    this.profile.set(profile);
    this.form.reset({
      firstName: profile.firstName,
      lastName: profile.lastName,
      phone: profile.phone,
      address: profile.address,
      city: profile.city,
      postalCode: profile.postalCode,
      deliveryNote: profile.deliveryNote ?? '',
      newsletterOptIn: profile.newsletterOptIn
    });
    this.loading.set(false);
  }

  invalid(name: keyof typeof this.form.controls): boolean {
    const control = this.form.controls[name];
    return control.invalid && control.touched;
  }

  save(): void {
    if (this.form.invalid || this.saving()) {
      this.form.markAllAsTouched();
      return;
    }
    this.saving.set(true);
    this.profileService.update(this.form.getRawValue()).subscribe({
      next: profile => {
        this.applyProfile(profile);
        this.saving.set(false);
        this.toast.success('Podaci su sačuvani.');
      },
      error: err => {
        this.saving.set(false);
        this.toast.error(errorMessage(err, 'Podaci nisu sačuvani.'));
      }
    });
  }

  changePassword(): void {
    this.passwordError.set('');
    const hasPassword = this.profile()?.hasPassword;
    if (this.passwordForm.invalid || (hasPassword && !this.passwordForm.controls.currentPassword.value)) {
      this.passwordForm.markAllAsTouched();
      if (hasPassword && !this.passwordForm.controls.currentPassword.value) this.passwordError.set('Unesite trenutnu lozinku.');
      return;
    }
    const { currentPassword, newPassword } = this.passwordForm.getRawValue();
    this.savingPassword.set(true);
    this.profileService.changePassword(hasPassword ? currentPassword : null, newPassword).subscribe({
      next: () => {
        this.savingPassword.set(false);
        this.passwordForm.reset();
        this.profile.update(p => p ? { ...p, hasPassword: true } : p);
        this.toast.success(hasPassword ? 'Lozinka je promijenjena. Ostali uređaji su odjavljeni.' : 'Lozinka je postavljena — sada se možete prijaviti i emailom.');
      },
      error: err => {
        this.savingPassword.set(false);
        this.passwordError.set(errorMessage(err, 'Lozinka nije promijenjena.'));
      }
    });
  }
}
