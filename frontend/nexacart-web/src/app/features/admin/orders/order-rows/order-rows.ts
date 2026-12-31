import { ChangeDetectionStrategy, Component, inject, input } from '@angular/core';
import { RouterLink } from '@angular/router';
import { I18nService } from '../../../../core/i18n/services/i18n.service';
import { AdminOrderSummary } from '../../../../core/orders/admin-order.models';
import { OrderStatusBadge } from '../../../../shared/components/order-status/order-status';

/** Orders in a list, each with a link to its page. */
@Component({
  selector: 'app-order-rows',
  imports: [RouterLink, OrderStatusBadge],
  templateUrl: './order-rows.html',
  styleUrls: [
    '../../../../shared/styles/page.scss',
    '../../catalog/catalog-list.scss',
    './order-rows.scss',
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class OrderRows {
  protected readonly i18n = inject(I18nService);
  protected readonly t = this.i18n.t;

  readonly orders = input.required<readonly AdminOrderSummary[]>();
}
