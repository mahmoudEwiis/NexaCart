import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  computed,
  effect,
  inject,
  input,
  linkedSignal,
  signal,
  viewChild,
} from '@angular/core';
import { rxResource, takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { NonNullableFormBuilder, ReactiveFormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { ButtonDirective, ButtonIcon, ButtonLabel } from 'primeng/button';
import { firstValueFrom } from 'rxjs';
import { PagedResult } from '../../../../core/api/models/api.models';
import { errorKey } from '../../../../core/api/models/api-error';
import { I18nService } from '../../../../core/i18n/services/i18n.service';
import { AdminReviewService } from '../../../../core/reviews/admin-review.service';
import { AdminReview, REVIEW_STATUSES } from '../../../../core/reviews/review.models';
import { ToastService } from '../../../../core/toast/toast.service';
import { EmptyState } from '../../../../shared/components/empty-state/empty-state';
import { ListSkeleton } from '../../../../shared/components/list-skeleton/list-skeleton';
import { LoadError } from '../../../../shared/components/load-error/load-error';
import { Rating } from '../../../../shared/components/rating/rating';
import { ReviewStatusBadge } from '../../../../shared/components/review-status/review-status';
import { SelectField } from '../../../../shared/components/select-field/select-field';
import { TextField } from '../../../../shared/components/text-field/text-field';
import { TableFooter } from '../../table-footer/table-footer';
import { RejectReviewDialog } from '../reject-dialog/reject-dialog';

const STARS = [5, 4, 3, 2, 1];

/** What customers wrote, and whether it is in the store. The choices are in the address. */
@Component({
  selector: 'app-admin-reviews',
  imports: [
    ReactiveFormsModule,
    RouterLink,
    ButtonDirective,
    ButtonIcon,
    ButtonLabel,
    EmptyState,
    ListSkeleton,
    LoadError,
    Rating,
    RejectReviewDialog,
    ReviewStatusBadge,
    SelectField,
    TableFooter,
    TextField,
  ],
  templateUrl: './reviews.html',
  styleUrl: './reviews.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AdminReviews {
  private readonly toast = inject(ToastService);
  private readonly service = inject(AdminReviewService);
  private readonly router = inject(Router);
  protected readonly i18n = inject(I18nService);
  protected readonly t = this.i18n.t;

  private readonly heading = viewChild.required<ElementRef<HTMLElement>>('heading');
  private readonly dialog = viewChild.required(RejectReviewDialog);

  // From the query of the address, where people can write anything.
  readonly search = input<string>();
  readonly status = input<string>();
  readonly rating = input<string>();
  readonly page = input<string>();

  private readonly filter = computed(() => ({
    search: this.search(),
    status: REVIEW_STATUSES.find((status) => status === this.status()),
    rating: STARS.find((stars) => String(stars) === this.rating()),
  }));
  protected readonly filtered = computed(() => Object.values(this.filter()).some(Boolean));

  protected readonly form = inject(NonNullableFormBuilder).group({
    search: '',
    status: '',
    rating: '',
  });
  protected readonly statusOptions = computed(() => [
    { value: '', label: this.t('product.anyStatus') },
    ...REVIEW_STATUSES.map((status) => ({
      value: status as string,
      label: this.t(`review.status.${status}`),
    })),
  ]);
  protected readonly ratingOptions = computed(() => [
    { value: '', label: this.t('rating.any') },
    ...STARS.map((stars) => ({ value: String(stars), label: this.t('rating.of', { stars }) })),
  ]);

  protected readonly reviews = rxResource({
    params: () => ({
      ...this.filter(),
      page: Math.max(1, Math.trunc(Number(this.page())) || 1),
    }),
    stream: ({ params }) => this.service.find(params),
  });
  /** Stays while the list is loaded again after a decision. */
  protected readonly shown = linkedSignal<
    PagedResult<AdminReview> | undefined,
    PagedResult<AdminReview> | undefined
  >({
    source: () => (this.reviews.hasValue() ? this.reviews.value() : undefined),
    computation: (loaded, previous) => loaded ?? previous?.value,
  });

  protected readonly busy = signal<number | null>(null);

  constructor() {
    effect(() => {
      const { search = '', status = '', rating = '' } = this.filter();
      // Without an event, which would look like a new choice.
      this.form.setValue({ search, status, rating: String(rating) }, { emitEvent: false });
    });
    for (const { valueChanges } of [this.form.controls.status, this.form.controls.rating]) {
      valueChanges.pipe(takeUntilDestroyed()).subscribe(() => this.apply());
    }
  }

  protected apply(): void {
    const { search, status, rating } = this.form.getRawValue();
    // Without a page, because the old one may not exist in the new list.
    void this.router.navigate([], {
      queryParams: {
        search: search.trim() || null,
        status: status || null,
        rating: rating || null,
      },
    });
  }

  protected async approve(review: AdminReview): Promise<void> {
    if (this.busy() !== null) {
      return;
    }
    this.busy.set(review.id);
    try {
      await firstValueFrom(this.service.approve(review));
      this.finish();
    } catch (failure) {
      this.toast.error(errorKey(failure));
    } finally {
      this.busy.set(null);
    }
    // After a refusal too: the customer may just have changed the review.
    this.reviews.reload();
  }

  protected async reject(review: AdminReview): Promise<void> {
    if (await this.dialog().open(review)) {
      this.finish();
    }
    this.reviews.reload();
  }

  private finish(): void {
    this.toast.success('orders.saved');
    // The button that was pressed is gone.
    this.heading().nativeElement.focus();
  }
}
