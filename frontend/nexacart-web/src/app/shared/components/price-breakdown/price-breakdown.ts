import { ChangeDetectionStrategy, Component, inject, input } from '@angular/core';
import { I18nService } from '../../../core/i18n/services/i18n.service';
import { OrderPrice } from '../../../core/orders/order.models';

/** What an order costs, and why. */
@Component({
  selector: 'app-price-breakdown',
  templateUrl: './price-breakdown.html',
  styleUrl: './price-breakdown.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class PriceBreakdown {
  protected readonly i18n = inject(I18nService);
  protected readonly t = this.i18n.t;

  readonly price = input.required<OrderPrice>();
  /** The code of the coupon that is in the price. */
  readonly coupon = input<string | null>(null);
}
