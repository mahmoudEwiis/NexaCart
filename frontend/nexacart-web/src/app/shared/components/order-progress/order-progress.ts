import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { Timeline } from 'primeng/timeline';
import { I18nService } from '../../../core/i18n/services/i18n.service';
import { Order, OrderStatus } from '../../../core/orders/order.models';
import { ORDER_LOOKS } from '../order-status/status-looks';

/** What every order goes through when nothing goes wrong. */
const WAY: readonly OrderStatus[] = ['Pending', 'Confirmed', 'Processing', 'Shipped', 'Delivered'];

interface Step {
  readonly status: OrderStatus;
  /** Null for what is still to come. */
  readonly createdAt: string | null;
}

/** What happened to an order, and what comes next. */
@Component({
  selector: 'app-order-progress',
  imports: [Timeline],
  templateUrl: './order-progress.html',
  styleUrl: './order-progress.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class OrderProgress {
  protected readonly i18n = inject(I18nService);
  protected readonly t = this.i18n.t;

  /** The oldest first. */
  readonly history = input.required<Order['history']>();

  protected readonly steps = computed<Step[]>(() => {
    const history = this.history();
    const reached = WAY.indexOf(history.at(-1)?.status ?? 'Delivered');
    const later = reached < 0 ? [] : WAY.slice(reached + 1);
    return [...history, ...later.map((status) => ({ status, createdAt: null }))];
  });

  /** PrimeNG draws plain boxes, which screen readers would not count. */
  protected readonly attributes = { event: { role: 'listitem' } };

  /** The templates of PrimeNG don't know the type of a step. */
  protected readonly lookOf = ({ status }: Step) => ORDER_LOOKS[status];
  protected readonly labelOf = ({ status }: Step) => `order.status.${status}` as const;
}
