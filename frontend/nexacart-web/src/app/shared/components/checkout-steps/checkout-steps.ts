import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { Router } from '@angular/router';
import { MenuItem, MenuItemCommandEvent } from 'primeng/api';
import { Steps } from 'primeng/steps';
import { I18nService } from '../../../core/i18n/services/i18n.service';

const STEPS = ['cart', 'details', 'done'] as const;

/** How far the customer is with the order. */
@Component({
  selector: 'app-checkout-steps',
  imports: [Steps],
  templateUrl: './checkout-steps.html',
  styleUrl: './checkout-steps.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class CheckoutSteps {
  private readonly router = inject(Router);
  private readonly t = inject(I18nService).t;

  readonly step = input.required<(typeof STEPS)[number]>();

  protected readonly index = computed(() => STEPS.indexOf(this.step()));
  protected readonly items = computed<MenuItem[]>(() => [
    // The only way back. After the order there is nothing left in the cart.
    this.step() === 'details'
      ? {
          label: this.t('store.cart'),
          routerLink: '/cart',
          tabindex: '0',
          command: (event) => this.openWithKeyboard(event),
        }
      : { label: this.t('store.cart'), disabled: true },
    { label: this.t('checkout.step.details'), disabled: true },
    { label: this.t('checkout.step.done'), disabled: true },
  ]);

  /** PrimeNG stops the Enter key from following the link, so this does it. */
  private openWithKeyboard({ originalEvent }: MenuItemCommandEvent): void {
    if (originalEvent?.type === 'keydown') {
      void this.router.navigateByUrl('/cart');
    }
  }
}
