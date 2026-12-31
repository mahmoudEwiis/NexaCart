import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { I18nService } from '../../../core/i18n/services/i18n.service';
import { OrderStatus } from '../../../core/orders/order.models';

@Component({
  selector: 'app-order-status',
  templateUrl: './order-status.html',
  styleUrl: './order-status.scss',
  host: { '[class.stopped]': "status() === 'Cancelled' || status() === 'Returned'" },
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class OrderStatusBadge {
  protected readonly t = inject(I18nService).t;

  readonly status = input.required<OrderStatus>();
  protected readonly key = computed(() => `order.status.${this.status()}` as const);
}
