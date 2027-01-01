import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { Tag } from 'primeng/tag';
import { I18nService } from '../../../core/i18n/services/i18n.service';
import { OrderStatus } from '../../../core/orders/order.models';
import { ORDER_LOOKS } from './status-looks';

@Component({
  selector: 'app-order-status',
  imports: [Tag],
  templateUrl: './order-status.html',
  styleUrl: './order-status.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class OrderStatusBadge {
  protected readonly t = inject(I18nService).t;

  readonly status = input.required<OrderStatus>();
  protected readonly key = computed(() => `order.status.${this.status()}` as const);
  protected readonly look = computed(() => ORDER_LOOKS[this.status()]);
}
