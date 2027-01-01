import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { Tag } from 'primeng/tag';
import { I18nService } from '../../../core/i18n/services/i18n.service';
import { ReturnStatus } from '../../../core/orders/return.models';

const LOOKS = {
  Requested: { icon: 'pi pi-clock', severity: 'warn' },
  Approved: { icon: 'pi pi-check', severity: 'info' },
  Received: { icon: 'pi pi-box', severity: 'success' },
  Rejected: { icon: 'pi pi-times', severity: 'danger' },
  Cancelled: { icon: 'pi pi-undo', severity: 'secondary' },
} as const satisfies Record<ReturnStatus, unknown>;

@Component({
  selector: 'app-return-status',
  imports: [Tag],
  templateUrl: './return-status.html',
  styleUrl: './return-status.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ReturnStatusBadge {
  protected readonly t = inject(I18nService).t;

  readonly status = input.required<ReturnStatus>();
  protected readonly key = computed(() => `return.status.${this.status()}` as const);
  protected readonly look = computed(() => LOOKS[this.status()]);
}
