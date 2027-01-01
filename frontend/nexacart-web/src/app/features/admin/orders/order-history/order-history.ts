import { ChangeDetectionStrategy, Component, inject, input } from '@angular/core';
import { Timeline } from 'primeng/timeline';
import { I18nService } from '../../../../core/i18n/services/i18n.service';
import { AdminOrderStep } from '../../../../core/orders/admin-order.models';
import { ORDER_LOOKS } from '../../../../shared/components/order-status/status-looks';

/** What happened to an order, who did it, and what they wrote about it. */
@Component({
  selector: 'app-order-history',
  imports: [Timeline],
  templateUrl: './order-history.html',
  styleUrl: './order-history.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class OrderHistory {
  protected readonly i18n = inject(I18nService);
  protected readonly t = this.i18n.t;

  /** The oldest first. */
  readonly steps = input.required<readonly AdminOrderStep[]>();

  /** PrimeNG draws plain boxes, which screen readers would not count. */
  protected readonly attributes = { event: { role: 'listitem' } };

  /** PrimeNG wants an array that it could change. */
  protected rowsOf(steps: readonly AdminOrderStep[]): AdminOrderStep[] {
    return steps as AdminOrderStep[];
  }

  /** The templates of PrimeNG don't know the type of a step. */
  protected readonly lookOf = ({ status }: AdminOrderStep) => ORDER_LOOKS[status];
  protected readonly labelOf = ({ status }: AdminOrderStep) => `order.status.${status}` as const;
}
