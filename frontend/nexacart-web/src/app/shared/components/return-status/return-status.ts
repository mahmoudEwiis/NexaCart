import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { I18nService } from '../../../core/i18n/services/i18n.service';
import { ReturnStatus } from '../../../core/orders/return.models';

@Component({
  selector: 'app-return-status',
  templateUrl: './return-status.html',
  styleUrl: './return-status.scss',
  host: { '[class.stopped]': "status() === 'Rejected' || status() === 'Cancelled'" },
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ReturnStatusBadge {
  protected readonly t = inject(I18nService).t;

  readonly status = input.required<ReturnStatus>();
  protected readonly key = computed(() => `return.status.${this.status()}` as const);
}
