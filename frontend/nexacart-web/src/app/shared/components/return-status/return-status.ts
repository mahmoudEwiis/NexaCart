import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { I18nService } from '../../../core/i18n/services/i18n.service';
import { ReturnStatus } from '../../../core/orders/return.models';

@Component({
  selector: 'app-return-status',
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
  host: { '[class.stopped]': "status() === 'Rejected' || status() === 'Cancelled'" },
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ReturnStatusBadge {
  protected readonly t = inject(I18nService).t;

  readonly status = input.required<ReturnStatus>();
  protected readonly key = computed(() => `return.status.${this.status()}` as const);
}
