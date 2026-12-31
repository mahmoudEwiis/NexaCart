import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { I18nService } from '../../../core/i18n/services/i18n.service';
import { OrderStatus } from '../../../core/orders/order.models';

@Component({
  selector: 'app-order-status',
  template: `{{ t(key()) }}`,
  styles: `
    :host {
      display: inline-block;
      padding: 0.125rem 0.625rem;
      border-radius: 1rem;
      background: var(--brand-soft);
      color: var(--brand-strong);
      font-size: 0.8125rem;
      font-weight: 500;
    }

    :host(.stopped) {
      background: #fdecea;
      color: var(--danger);
    }
  `,
  host: { '[class.stopped]': "status() === 'Cancelled' || status() === 'Returned'" },
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class OrderStatusBadge {
  protected readonly t = inject(I18nService).t;

  readonly status = input.required<OrderStatus>();
  protected readonly key = computed(() => `order.status.${this.status()}` as const);
}
