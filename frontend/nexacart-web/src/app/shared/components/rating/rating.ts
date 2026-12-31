import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { I18nService } from '../../../core/i18n/services/i18n.service';
import { MAX_RATING } from '../../../core/reviews/review.models';

/** Stars that can't be changed: of one review, or the average of a product with the number of its reviews. */
@Component({
  selector: 'app-rating',
  template: `
    <meter
      min="0"
      [max]="max"
      [value]="value()"
      [style.--stars]="value()"
      [attr.aria-label]="t('rating.label')"
      [attr.aria-valuetext]="text()"
    >
      {{ text() }}
    </meter>
    @if (count(); as reviews) {
      <span aria-hidden="true"
        ><bdi>{{ value().toFixed(1) }}</bdi> <span class="soft"> ({{ reviews }})</span></span
      >
    }
  `,
  styleUrl: './rating.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Rating {
  protected readonly t = inject(I18nService).t;
  protected readonly max = MAX_RATING;

  readonly value = input.required<number>();
  /** Of the reviews behind an average. */
  readonly count = input<number>();

  protected readonly text = computed(() => {
    const stars = this.t('rating.of', { stars: this.value() });
    const count = this.count();
    return count ? `${stars}, ${this.t('reviews.count', { count })}` : stars;
  });
}
