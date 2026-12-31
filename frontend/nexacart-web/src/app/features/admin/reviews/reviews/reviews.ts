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
import { rxResource } from '@angular/core/rxjs-interop';
import { NonNullableFormBuilder, ReactiveFormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { ButtonDirective } from 'primeng/button';
import { firstValueFrom } from 'rxjs';
import { PagedResult } from '../../../../core/api/models/api.models';
import { errorKey } from '../../../../core/api/models/api-error';
import { TranslationKey } from '../../../../core/i18n/models/translation.models';
import { I18nService } from '../../../../core/i18n/services/i18n.service';
import { AdminReviewService } from '../../../../core/reviews/admin-review.service';
import { AdminReview, REVIEW_STATUSES } from '../../../../core/reviews/review.models';
import { ToastService } from '../../../../core/toast/toast.service';
import { LoadError } from '../../../../shared/components/load-error/load-error';
import { Pager } from '../../../../shared/components/pager/pager';
import { Rating } from '../../../../shared/components/rating/rating';
import { ReviewStatusBadge } from '../../../../shared/components/review-status/review-status';
import { SelectField } from '../../../../shared/components/select-field/select-field';
import { TextField } from '../../../../shared/components/text-field/text-field';
import { RejectReviewDialog } from '../reject-dialog/reject-dialog';

const STARS = [5, 4, 3, 2, 1];

/** What customers wrote, and whether it is in the store. The choices are in the address. */
@Component({
  selector: 'app-admin-reviews',
  imports: [
    ReactiveFormsModule,
    RouterLink,
    ButtonDirective,
    LoadError,
    Pager,
    Rating,
    RejectReviewDialog,
    ReviewStatusBadge,
    SelectField,
    TextField,
  ],
  templateUrl: './reviews.html',
  styleUrls: [
    '../../../../shared/styles/page.scss',
    '../../catalog/catalog-list.scss',
    '../../inventory/inventory.scss',
    './reviews.scss',
  ],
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
  protected readonly error = signal<TranslationKey | null>(null);

  constructor() {
    effect(() => {
      const { search = '', status = '', rating = '' } = this.filter();
      this.form.setValue({ search, status, rating: String(rating) });
    });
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
    this.error.set(null);
    this.busy.set(review.id);
    try {
      await firstValueFrom(this.service.approve(review));
      this.finish();
    } catch (failure) {
      this.error.set(errorKey(failure));
    } finally {
      this.busy.set(null);
    }
    // After a refusal too: the customer may just have changed the review.
    this.reviews.reload();
  }

  protected async reject(review: AdminReview): Promise<void> {
    this.error.set(null);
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
