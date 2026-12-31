import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { I18nService } from '../../../core/i18n/services/i18n.service';
import { ReviewStatus } from '../../../core/reviews/review.models';

@Component({
  selector: 'app-review-status',
  templateUrl: './review-status.html',
  styleUrl: './review-status.scss',
  host: { '[class.stopped]': "status() === 'Rejected'" },
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ReviewStatusBadge {
  protected readonly t = inject(I18nService).t;

  readonly status = input.required<ReviewStatus>();
  protected readonly key = computed(() => `review.status.${this.status()}` as const);
}
