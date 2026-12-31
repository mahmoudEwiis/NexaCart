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
  template: `
    @if (!session.user()) {
      <p class="soft">
        {{ t('review.onlyBuyers') }}
        <a class="link" routerLink="/login" [queryParams]="{ returnUrl: address() }">{{
          t('review.signIn')
        }}</a>
      </p>
    } @else if (mine.error(); as loadError) {
      <app-load-error [error]="loadError" (retry)="mine.reload()" />
    } @else if (mine.hasValue()) {
      @let own = mine.value().review;
      <p class="success" role="status" tabindex="-1">{{ saved() ? t(saved()!) : '' }}</p>
      @if (error(); as text) {
        <p class="alert" role="alert">{{ t(text) }}</p>
      }
      @if (editing()) {
        <form class="box" [formGroup]="form" (ngSubmit)="submission.submit()">
          <h3>{{ t(own ? 'review.edit' : 'review.write') }}</h3>
          @if (submission.error(); as text) {
            <p class="alert" role="alert">{{ t(text) }}</p>
          }
          <app-rating-field name="rating" label="field.rating" [control]="form.controls.rating" />
          <app-textarea-field
            name="comment"
            label="field.review"
            hint="field.review.hint"
            [required]="false"
            [control]="form.controls.comment"
          />
          <div class="buttons">
            <button
              pButton
              type="submit"
              loadingIcon="pi pi-spin pi-spinner"
              [loading]="submission.busy()"
            >
              {{ t('review.send') }}
            </button>
            <button pButton type="button" severity="secondary" (click)="cancel()">
              {{ t('form.cancel') }}
            </button>
          </div>
        </form>
      } @else if (own) {
        <article class="box">
          <header>
            <h3>{{ t('review.yours') }}</h3>
            <app-review-status [status]="own.status" />
          </header>
          <app-rating [value]="own.rating" />
          @if (own.comment) {
            <p class="comment" dir="auto">{{ own.comment }}</p>
          }
          @if (own.answer) {
            <p>
              <span class="soft">{{ t('return.answer') }}</span>&ngsp;
              <bdi>{{ own.answer }}</bdi>
            </p>
          }
          <div class="buttons">
            <button pButton type="button" severity="secondary" (click)="write(own)">
              {{ t('form.edit') }}
            </button>
            <button
              pButton
              type="button"
              severity="danger"
              [text]="true"
              loadingIcon="pi pi-spin pi-spinner"
              [loading]="busy()"
              (click)="remove()"
            >
              {{ t('form.delete') }}
            </button>
          </div>
        </article>
      } @else if (mine.value().canReview) {
        <button pButton type="button" severity="secondary" (click)="write(null)">
          {{ t('review.write') }}
        </button>
      } @else {
        <p class="soft">{{ t('review.onlyBuyers') }}</p>
      }
    }
    <app-confirm-dialog heading="review.delete.ask" action="form.delete">
      <p>{{ t('review.delete.text') }}</p>
    </app-confirm-dialog>
  `,
  styleUrls: ['../../../shared/styles/page.scss', './product-reviews.scss'],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class OwnReviewBox {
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
  protected readonly saved = linkedSignal<number, TranslationKey | null>({
    source: this.productId,
    computation: () => null,
  });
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
    this.saved.set(null);
    this.error.set(null);
    this.submission.clear();
    this.form.reset({ rating: own?.rating ?? 0, comment: own?.comment ?? '' });
    this.editing.set(true);
    this.focus('input[name="rating"]');
  }

  protected cancel(): void {
    this.editing.set(false);
    this.focus('[role="status"]');
  }

  protected async remove(): Promise<void> {
    this.saved.set(null);
    this.error.set(null);
    if (this.busy() || !(await this.dialog().ask())) {
      return;
    }
    this.busy.set(true);
    try {
      await firstValueFrom(this.reviews.delete(this.productId()));
      this.saved.set('review.deleted');
      this.focus('[role="status"]');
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
    this.saved.set(mine.review?.status === 'Pending' ? 'review.waits' : 'review.saved');
    this.focus('[role="status"]');
  }

  /** The button that was pressed is gone. */
  private focus(selector: string): void {
    afterNextRender(
      { read: () => this.host.querySelector<HTMLElement>(selector)?.focus() },
      { injector: this.injector },
    );
  }
}
