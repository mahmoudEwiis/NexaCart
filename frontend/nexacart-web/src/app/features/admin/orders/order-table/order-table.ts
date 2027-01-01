import { ChangeDetectionStrategy, Component, inject, input } from '@angular/core';
import { RouterLink } from '@angular/router';
import { TableModule } from 'primeng/table';
import { I18nService } from '../../../../core/i18n/services/i18n.service';
import { AdminOrderSummary } from '../../../../core/orders/admin-order.models';
import { OrderStatusBadge } from '../../../../shared/components/order-status/order-status';

/** Orders in a table, each with a link to its page. Where there is little room, every order is a card. */
@Component({
  selector: 'app-order-table',
  imports: [OrderStatusBadge, RouterLink, TableModule],
  templateUrl: './order-table.html',
  styleUrl: './order-table.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class OrderTable {
  protected readonly i18n = inject(I18nService);
  protected readonly t = this.i18n.t;

  readonly orders = input.required<readonly AdminOrderSummary[]>();
  /** The id of the heading that names the table. */
  readonly labelledBy = input.required<string>();

  protected paymentKey(order: AdminOrderSummary) {
    return `order.payment.${order.paymentMethod}` as const;
  }

  /** PrimeNG wants an array that it could change. */
  protected rowsOf(orders: readonly AdminOrderSummary[]): AdminOrderSummary[] {
    return orders as AdminOrderSummary[];
  }
}
