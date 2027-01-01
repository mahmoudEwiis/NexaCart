import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { Tag } from 'primeng/tag';
import { I18nService } from '../../../core/i18n/services/i18n.service';
import { ReviewStatus } from '../../../core/reviews/review.models';

const LOOKS = {
  Pending: { icon: 'pi pi-clock', severity: 'warn' },
  Approved: { icon: 'pi pi-check', severity: 'success' },
  Rejected: { icon: 'pi pi-eye-slash', severity: 'danger' },
} as const satisfies Record<ReviewStatus, unknown>;

@Component({
  selector: 'app-review-status',
  imports: [Tag],
  templateUrl: './review-status.html',
  styleUrl: './review-status.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ReviewStatusBadge {
  protected readonly t = inject(I18nService).t;

  readonly status = input.required<ReviewStatus>();
  protected readonly key = computed(() => `review.status.${this.status()}` as const);
  protected readonly look = computed(() => LOOKS[this.status()]);
}
