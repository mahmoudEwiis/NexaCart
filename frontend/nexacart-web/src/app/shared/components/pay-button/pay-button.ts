import { ChangeDetectionStrategy, Component, inject, input, output, signal } from '@angular/core';
import { ButtonDirective } from 'primeng/button';
import { errorKey } from '../../../core/api/models/api-error';
import { TranslationKey } from '../../../core/i18n/models/translation.models';
import { I18nService } from '../../../core/i18n/services/i18n.service';
import { PaymentService } from '../../../core/orders/payment.service';

/** Takes the customer to the page of the payment provider. */
@Component({
  selector: 'app-pay-button',
  imports: [ButtonDirective],
  template: `
    @if (error(); as text) {
      <p role="alert">{{ t(text) }}</p>
    }
    <button
      pButton
      type="button"
      loadingIcon="pi pi-spin pi-spinner"
      [loading]="busy()"
      (click)="pay()"
    >
      {{ t('payment.pay') }}
    </button>
  `,
  styles: `
    :host {
      display: grid;
      justify-items: start;
      gap: 0.75rem;
    }

    p {
      color: var(--danger);
    }
  `,
  host: { '(window:pageshow)': 'onPageShow($event)' },
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class PayButton {
  private readonly payments = inject(PaymentService);
  protected readonly t = inject(I18nService).t;

  readonly orderId = input.required<number>();
  /** The customer is still here, or here again. The order may have changed. */
  readonly stopped = output();

  protected readonly busy = signal(false);
  protected readonly error = signal<TranslationKey | null>(null);

  async pay(): Promise<void> {
    if (this.busy()) {
      return;
    }
    this.busy.set(true);
    this.error.set(null);
    try {
      // Stays busy afterwards, because the browser takes a moment to leave.
      await this.payments.pay(this.orderId());
    } catch (failure) {
      this.error.set(errorKey(failure));
      this.stop();
    }
  }

  /** Going back can show this page as it was left. */
  protected onPageShow({ persisted }: PageTransitionEvent): void {
    if (persisted) {
      this.stop();
    }
  }

  private stop(): void {
    this.busy.set(false);
    this.stopped.emit();
  }
}
