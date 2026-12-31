import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  inject,
  signal,
  viewChild,
} from '@angular/core';
import { NonNullableFormBuilder, ReactiveFormsModule } from '@angular/forms';
import { ButtonDirective } from 'primeng/button';
import { firstValueFrom } from 'rxjs';
import { I18nService } from '../../../../core/i18n/services/i18n.service';
import { AdminReviewService } from '../../../../core/reviews/admin-review.service';
import { AdminReview, REVIEW_ANSWER_MAX_LENGTH } from '../../../../core/reviews/review.models';
import { TextareaField } from '../../../../shared/components/textarea-field/textarea-field';
import { formSubmission } from '../../../../shared/forms/form-submission';
import { maximumLength } from '../../../../shared/forms/validators';

/** Keeps a review out of the store, or takes it out again, and can tell the customer why. */
@Component({
  selector: 'app-reject-review-dialog',
  imports: [ReactiveFormsModule, ButtonDirective, TextareaField],
  template: `
    <dialog #dialog aria-labelledby="reject-heading">
      <form [formGroup]="form" (ngSubmit)="submission.submit()">
        @let hiding = review()?.status === 'Approved';
        <h1 id="reject-heading">{{ t(hiding ? 'adminReviews.hide' : 'adminReviews.reject') }}</h1>
        <p>{{ t('adminReviews.reject.text') }}</p>
        @if (submission.error(); as error) {
          <p class="alert" role="alert">{{ t(error) }}</p>
        }
        <app-textarea-field
          name="answer"
          label="field.reviewAnswer"
          hint="field.reviewAnswer.hint"
          [required]="false"
          [control]="form.controls.answer"
        />
        <div class="buttons">
          <button pButton type="button" severity="secondary" (click)="dialog.close()">
            {{ t('form.cancel') }}
          </button>
          <button
            pButton
            type="submit"
            severity="danger"
            loadingIcon="pi pi-spin pi-spinner"
            [loading]="submission.busy()"
          >
            {{ t(hiding ? 'adminReviews.hide' : 'adminReviews.reject') }}
          </button>
        </div>
      </form>
    </dialog>
  `,
  styleUrl: '../../../../shared/components/confirm-dialog/confirm-dialog.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class RejectReviewDialog {
  private readonly service = inject(AdminReviewService);
  protected readonly t = inject(I18nService).t;
  private readonly dialog = viewChild.required<ElementRef<HTMLDialogElement>>('dialog');

  protected readonly review = signal<AdminReview | null>(null);
  private saved = false;

  protected readonly form = inject(NonNullableFormBuilder).group({
    answer: ['', maximumLength(REVIEW_ANSWER_MAX_LENGTH)],
  });
  protected readonly submission = formSubmission(this.form, async () => {
    const answer = this.form.getRawValue().answer.trim() || null;
    await firstValueFrom(this.service.reject(this.review()!, answer));
    this.saved = true;
    this.dialog().nativeElement.close();
  });

  /** Resolves to false when nothing was changed. */
  open(review: AdminReview): Promise<boolean> {
    this.saved = false;
    this.submission.clear();
    this.form.reset();
    this.review.set(review);

    const dialog = this.dialog().nativeElement;
    dialog.showModal();
    return new Promise((resolve) =>
      dialog.addEventListener('close', () => resolve(this.saved), { once: true }),
    );
  }
}
