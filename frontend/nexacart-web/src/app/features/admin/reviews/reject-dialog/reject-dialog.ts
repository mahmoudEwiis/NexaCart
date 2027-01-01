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
import { AdminReview, REVIEW_ANSWER_MAX_LENGTH } from '../../../../core/reviews/review.models';
import { FormDialog } from '../../../../shared/components/form-dialog/form-dialog';
import { TextareaField } from '../../../../shared/components/textarea-field/textarea-field';
import { formSubmission } from '../../../../shared/forms/form-submission';
import { maximumLength } from '../../../../shared/forms/validators';

/** Keeps a review out of the store, or takes it out again, and can tell the customer why. */
@Component({
  selector: 'app-reject-review-dialog',
  imports: [FormDialog, TextareaField],
  templateUrl: './reject-dialog.html',
  styleUrl: './reject-dialog.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class RejectReviewDialog {
  private readonly service = inject(AdminReviewService);
  protected readonly t = inject(I18nService).t;
  private readonly dialog = viewChild.required(FormDialog);

  private readonly review = signal<AdminReview | null>(null);
  protected readonly action = computed(() =>
    this.review()?.status === 'Approved' ? 'adminReviews.hide' : 'adminReviews.reject',
  );
  private saved = false;

  protected readonly form = inject(NonNullableFormBuilder).group({
    answer: ['', maximumLength(REVIEW_ANSWER_MAX_LENGTH)],
  });
  protected readonly submission = formSubmission(this.form, async () => {
    const answer = this.form.getRawValue().answer.trim() || null;
    await firstValueFrom(this.service.reject(this.review()!, answer));
    this.saved = true;
    this.dialog().close();
  });

  /** Resolves to false when nothing was changed. */
  async open(review: AdminReview): Promise<boolean> {
    this.saved = false;
    this.submission.clear();
    this.form.reset();
    this.review.set(review);

    await this.dialog().open();
    return this.saved;
  }
}
