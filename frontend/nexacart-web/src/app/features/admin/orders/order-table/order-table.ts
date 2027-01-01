import { NgTemplateOutlet } from '@angular/common';
import {
  ChangeDetectionStrategy,
  Component,
  TemplateRef,
  contentChild,
  inject,
  input,
} from '@angular/core';
import { RouterLink } from '@angular/router';
import { TableModule } from 'primeng/table';
import { Tag } from 'primeng/tag';
import { I18nService } from '../../../../core/i18n/services/i18n.service';
import { AdminOrderSummary } from '../../../../core/orders/admin-order.models';
import { OrderStatusBadge } from '../../../../shared/components/order-status/order-status';

/**
 * Orders in a table, each with a link to its page. Where there is little room, every order is a card.
 * A template inside it makes the buttons of a row. It gets the order.
 */
@Component({
  selector: 'app-order-table',
  imports: [NgTemplateOutlet, OrderStatusBadge, RouterLink, TableModule, Tag],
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
  protected readonly actions =
    contentChild<TemplateRef<{ $implicit: AdminOrderSummary }>>('actions');

  protected paymentKey(order: AdminOrderSummary) {
    return `order.payment.${order.paymentMethod}` as const;
  }

  /** The payment confirms it, so the store has nothing to do yet. */
  protected waitsForPayment({ status, paymentMethod }: AdminOrderSummary): boolean {
    return status === 'Pending' && paymentMethod === 'Online';
  }

  protected paidKey({ isPaid, canCollectPayment }: AdminOrderSummary) {
    return isPaid ? 'orders.paid' : canCollectPayment ? 'orders.notCollected' : 'orders.notPaid';
  }

  /** A row that changes keeps its elements, and the focus in them. */
  protected readonly byId = (_: number, { id }: AdminOrderSummary): string => id;

  /** PrimeNG wants an array that it could change. */
  protected rowsOf(orders: readonly AdminOrderSummary[]): AdminOrderSummary[] {
    return orders as AdminOrderSummary[];
  }
}
