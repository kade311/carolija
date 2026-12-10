import { Component, OnInit, inject, signal } from '@angular/core';
import { DecimalPipe } from '@angular/common';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { CartService } from '../../../core/services/cart.service';
import { OrderService } from '../../../core/services/order.service';
import { ProfileService } from '../../../core/services/profile.service';
import { ToastService } from '../../../core/services/toast.service';
import { errorMessage } from '../../../core/models/labels';
import { IconComponent } from '../../../shared/components/icon/icon.component';

const PHONE_PATTERN = /^[0-9+()\-\s/]{6,30}$/;

@Component({
  selector: 'app-checkout',
  standalone: true,
  imports: [ReactiveFormsModule, RouterLink, DecimalPipe, IconComponent],
  templateUrl: './checkout.component.html',
  styleUrl: './checkout.component.scss'
})
export class CheckoutComponent implements OnInit {
  private fb = inject(FormBuilder);
  readonly cartService = inject(CartService);
  private orderService = inject(OrderService);
  private profileService = inject(ProfileService);
  private toast = inject(ToastService);
  private router = inject(Router);

  readonly cart = this.cartService.cart;
  readonly loading = signal(true);
  readonly submitting = signal(false);
  readonly errorMessage = signal('');

  readonly form = this.fb.nonNullable.group({
    customerName: ['', [Validators.required, Validators.maxLength(150)]],
    phone: ['', [Validators.required, Validators.pattern(PHONE_PATTERN)]],
    address: ['', [Validators.required, Validators.maxLength(250)]],
    city: ['', [Validators.maxLength(100)]],
    postalCode: ['', [Validators.maxLength(20)]],
    note: ['', [Validators.maxLength(500)]],
    saveToProfile: [true]
  });

  ngOnInit(): void {
    this.cartService.getCart().subscribe({
      next: cart => {
        this.loading.set(false);
        if (cart.items.length === 0) this.router.navigate(['/cart']);
      },
      error: () => this.router.navigate(['/cart'])
    });

    this.profileService.get().subscribe({
      next: profile => {
        this.form.patchValue({
          customerName: profile.fullName,
          phone: profile.phone,
          address: profile.address,
          city: profile.city,
          postalCode: profile.postalCode,
          note: profile.deliveryNote ?? ''
        });
        // Ako profil vec ima adresu, ne prepisuj ga automatski.
        if (profile.address) this.form.controls.saveToProfile.setValue(false);
      }
    });
  }

  invalid(name: keyof typeof this.form.controls): boolean {
    const control = this.form.controls[name];
    return control.invalid && (control.touched || control.dirty);
  }

  submit(): void {
    if (this.form.invalid || this.submitting()) {
      this.form.markAllAsTouched();
      return;
    }
    this.submitting.set(true);
    this.errorMessage.set('');
    this.orderService.create(this.form.getRawValue()).subscribe({
      next: result => {
        this.cartService.clearLocal();
        this.toast.success(`Narudžba #${result.orderId} je zaprimljena. Hvala!`);
        this.router.navigate(['/orders'], { queryParams: { created: result.orderId } });
      },
      error: err => {
        this.errorMessage.set(errorMessage(err, 'Narudžbu nije moguće kreirati.'));
        this.submitting.set(false);
        this.cartService.getCart().subscribe({ error: () => undefined });
      }
    });
  }
}
