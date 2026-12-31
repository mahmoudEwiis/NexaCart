import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  Injector,
  afterNextRender,
  computed,
  inject,
  input,
  linkedSignal,
  output,
  signal,
  viewChild,
} from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { NonNullableFormBuilder, ReactiveFormsModule, ValidatorFn } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { ButtonDirective } from 'primeng/button';
import { firstValueFrom } from 'rxjs';
import { errorKey } from '../../../core/api/models/api-error';
import { SessionService } from '../../../core/auth/services/session.service';
import { TranslationKey } from '../../../core/i18n/models/translation.models';
import { I18nService } from '../../../core/i18n/services/i18n.service';
import { MyReview, OwnReview, REVIEW_MAX_LENGTH } from '../../../core/reviews/review.models';
import { ReviewService } from '../../../core/reviews/review.service';
import { ToastService } from '../../../core/toast/toast.service';
import { ConfirmDialog } from '../../../shared/components/confirm-dialog/confirm-dialog';
import { LoadError } from '../../../shared/components/load-error/load-error';
import { RatingField } from '../../../shared/components/rating-field/rating-field';
import { Rating } from '../../../shared/components/rating/rating';
import { ReviewStatusBadge } from '../../../shared/components/review-status/review-status';
import { TextareaField } from '../../../shared/components/textarea-field/textarea-field';
import { formSubmission } from '../../../shared/forms/form-submission';
import { maximumLength } from '../../../shared/forms/validators';

const stars: ValidatorFn = (control) => (control.value > 0 ? null : { rating: true });

/** Where the customer who received a product writes, changes and deletes their review of it. */
@Component({
  selector: 'app-own-review',
  imports: [
    ReactiveFormsModule,
    RouterLink,
    ButtonDirective,
    ConfirmDialog,
    LoadError,
    Rating,
    RatingField,
    ReviewStatusBadge,
    TextareaField,
  ],
  templateUrl: './own-review.html',
  styleUrl: './own-review.scss',
  // Receives the focus after a button is gone.
  host: { tabindex: '-1' },
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class OwnReviewBox {
  private readonly toast = inject(ToastService);
  private readonly reviews = inject(ReviewService);
  private readonly router = inject(Router);
  protected readonly session = inject(SessionService);
  protected readonly t = inject(I18nService).t;

  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef).nativeElement;
  private readonly injector = inject(Injector);
  private readonly dialog = viewChild.required(ConfirmDialog);

  readonly productId = input.required<number>();
  /** An approved review may have left the store. */
  readonly changed = output();

  private readonly userId = computed(() => this.session.user()?.id);
  protected readonly mine = rxResource({
    params: () => (this.userId() === undefined ? undefined : { id: this.productId() }),
    stream: ({ params }) => this.reviews.mine(params.id),
  });
  /** Whether it has its size. */
  readonly settled = computed(() => !this.session.user() || !this.mine.isLoading());
  protected readonly editing = linkedSignal({ source: this.productId, computation: () => false });
  protected readonly error = linkedSignal<number, TranslationKey | null>({
    source: this.productId,
    computation: () => null,
  });
  protected readonly busy = signal(false);

  protected readonly form = inject(NonNullableFormBuilder).group({
    rating: [0, stars],
    comment: ['', maximumLength(REVIEW_MAX_LENGTH)],
  });
  protected readonly submission = formSubmission(this.form, async () => {
    const { rating, comment } = this.form.getRawValue();
    const review = { rating, comment: comment.trim() || null };
    const id = this.productId();
    const exists = this.mine.hasValue() && this.mine.value().review !== null;
    this.show(
      await firstValueFrom(
        exists ? this.reviews.update(id, review) : this.reviews.create(id, review),
      ),
    );
    this.changed.emit();
  });

  protected address(): string {
    return this.router.url.split('#')[0] + '#reviews';
  }

  protected write(own: OwnReview | null): void {
    this.error.set(null);
    this.submission.clear();
    this.form.reset({ rating: own?.rating ?? 0, comment: own?.comment ?? '' });
    this.editing.set(true);
    this.focus('input[name="rating"]');
  }

  protected cancel(): void {
    this.editing.set(false);
    this.focus();
  }

  protected async remove(): Promise<void> {
    this.error.set(null);
    if (this.busy() || !(await this.dialog().ask())) {
      return;
    }
    this.busy.set(true);
    try {
      await firstValueFrom(this.reviews.delete(this.productId()));
      this.toast.success('review.deleted');
      this.focus();
      this.changed.emit();
    } catch (failure) {
      this.error.set(errorKey(failure));
    } finally {
      this.busy.set(false);
    }
    this.mine.reload();
  }

  private show(mine: MyReview): void {
    this.mine.set(mine);
    this.editing.set(false);
    this.toast.success(mine.review?.status === 'Pending' ? 'review.waits' : 'review.saved');
    this.focus();
  }

  /** The button that was pressed is gone. */
  private focus(selector?: string): void {
    afterNextRender(
      {
        read: () =>
          (selector ? this.host.querySelector<HTMLElement>(selector) : this.host)?.focus(),
      },
      { injector: this.injector },
    );
  }
}
