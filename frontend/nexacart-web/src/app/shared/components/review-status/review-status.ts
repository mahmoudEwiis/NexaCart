import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { I18nService } from '../../../core/i18n/services/i18n.service';
import { ReviewStatus } from '../../../core/reviews/review.models';

@Component({
  selector: 'app-review-status',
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
  host: { '[class.stopped]': "status() === 'Rejected'" },
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ReviewStatusBadge {
  protected readonly t = inject(I18nService).t;

  readonly status = input.required<ReviewStatus>();
  protected readonly key = computed(() => `review.status.${this.status()}` as const);
}
