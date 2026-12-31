import { ChangeDetectionStrategy, Component, inject, input } from '@angular/core';
import { I18nService } from '../../../core/i18n/services/i18n.service';
import { OrderPrice } from '../../../core/orders/order.models';

/** What an order costs, and why. */
@Component({
  selector: 'app-price-breakdown',
  template: `
    @let amounts = price();
    <p>
      <span>{{ t('cart.subtotal') }}</span>
      <bdi>{{ i18n.formatPrice(amounts.subtotal) }}</bdi>
    </p>
    @if (coupon() || amounts.discountTotal > 0) {
      <p class="discount">
        <span>
          {{ t('coupon.title') }}&ngsp;
          <bdi>{{ coupon() }}</bdi>
        </span>
        <bdi>{{
          amounts.discountTotal > 0
            ? i18n.formatPrice(-amounts.discountTotal)
            : t('coupon.type.FreeShipping')
        }}</bdi>
      </p>
    }
    <p>
      <span>{{ t('order.shipping') }}</span>
      <bdi>{{
        amounts.shippingFee === 0 ? t('order.free') : i18n.formatPrice(amounts.shippingFee)
      }}</bdi>
    </p>
    <p class="total">
      <span>{{ t('order.total') }}</span>
      <bdi>{{ i18n.formatPrice(amounts.grandTotal) }}</bdi>
    </p>
    @if (amounts.taxTotal > 0) {
      <p class="tax">
        <span>{{ t('order.tax') }}</span>
        <bdi>{{ i18n.formatPrice(amounts.taxTotal) }}</bdi>
      </p>
    }
  `,
  styles: `
    :host {
      display: grid;
      gap: 0.5rem;
    }

    p {
      display: flex;
      justify-content: space-between;
      gap: 1rem;
    }

    .discount {
      color: var(--brand);
      overflow-wrap: anywhere;
    }

    .total {
      font-size: 1.125rem;
      font-weight: 600;
    }

    .tax {
      color: var(--ink-soft);
      font-size: 0.875rem;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class PriceBreakdown {
  protected readonly i18n = inject(I18nService);
  protected readonly t = this.i18n.t;

  readonly price = input.required<OrderPrice>();
  /** The code of the coupon that is in the price. */
  readonly coupon = input<string | null>(null);
}
