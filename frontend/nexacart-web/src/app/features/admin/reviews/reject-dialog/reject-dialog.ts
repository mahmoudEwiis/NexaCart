import {
  ChangeDetectionStrategy,
  Component,
  computed,
  inject,
  signal,
  viewChild,
} from '@angular/core';
import { NonNullableFormBuilder } from '@angular/forms';
import { firstValueFrom } from 'rxjs';
import { I18nService } from '../../../../core/i18n/services/i18n.service';
import { AdminReviewService } from '../../../../core/reviews/admin-review.service';
import {
  AdminReview,
  REVIEW_ANSWER_MAX_LENGTH,
  ReviewsDecided,
} from '../../../../core/reviews/review.models';
import { FormDialog } from '../../../../shared/components/form-dialog/form-dialog';
import { TextareaField } from '../../../../shared/components/textarea-field/textarea-field';
import { formSubmission } from '../../../../shared/forms/form-submission';
import { maximumLength } from '../../../../shared/forms/validators';

/** Keeps reviews out of the store, or takes them out again, and can tell the customers why. */
@Component({
  selector: 'app-reject-review-dialog',
  imports: [FormDialog, TextareaField],
  templateUrl: './reject-dialog.html',
  styleUrl: './reject-dialog.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class RejectReviewDialog {
  private readonly service = inject(AdminReviewService);
  protected readonly i18n = inject(I18nService);
  protected readonly t = this.i18n.t;
  private readonly dialog = viewChild.required(FormDialog);

  protected readonly reviews = signal<readonly AdminReview[]>([]);
  protected readonly action = computed(() => {
    const [first, ...others] = this.reviews();
    if (others.length > 0) {
      return 'adminReviews.rejectChosen';
    }
    return first?.status === 'Approved' ? 'adminReviews.hide' : 'adminReviews.reject';
  });
  private decided: ReviewsDecided | null = null;

  protected readonly form = inject(NonNullableFormBuilder).group({
    answer: ['', maximumLength(REVIEW_ANSWER_MAX_LENGTH)],
  });
  protected readonly submission = formSubmission(this.form, async () => {
    const answer = this.form.getRawValue().answer.trim() || null;
    const reviews = this.reviews();
    if (reviews.length === 1) {
      await firstValueFrom(this.service.reject(reviews[0], answer));
      this.decided = { changed: 1, skipped: 0 };
    } else {
      this.decided = await firstValueFrom(this.service.rejectAll(reviews, answer));
    }
    this.dialog().close();
  });

  /** Resolves to null when nothing was decided. */
  async open(reviews: readonly AdminReview[]): Promise<ReviewsDecided | null> {
    this.decided = null;
    this.submission.clear();
    this.form.reset();
    this.reviews.set(reviews);

    await this.dialog().open();
    return this.decided;
  }
}
