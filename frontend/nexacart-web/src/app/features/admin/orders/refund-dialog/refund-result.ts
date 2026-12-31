import { ChangeDetectionStrategy, Component, inject, input } from '@angular/core';
import { I18nService } from '../../../../core/i18n/services/i18n.service';
import { Refund } from '../../../../core/orders/admin-order.models';

/** Says what the payment provider answered. Always on the page, so screen readers announce it. */
@Component({
  selector: 'app-refund-result',
  template: `
    <p role="status" [class.bad]="refund()?.status === 'Failed'">
      @if (refund(); as shown) {
        {{ t(RESULTS[shown.status]) }}
      }
    </p>
  `,
  styles: `
    :host:not(:has(p:not(:empty))) {
      position: absolute;
    }

    p {
      color: var(--brand);
      font-weight: 500;
    }

    .bad {
      color: var(--danger);
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class RefundResult {
  protected readonly t = inject(I18nService).t;
  protected readonly RESULTS = {
    Completed: 'refund.result.Completed',
    Pending: 'refund.result.Pending',
    Failed: 'refund.result.Failed',
  } as const;

  readonly refund = input.required<Refund | null>();
}
