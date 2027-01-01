import { DOCUMENT } from '@angular/common';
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
import { FormsModule, NonNullableFormBuilder, ReactiveFormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { ButtonDirective, ButtonIcon, ButtonLabel } from 'primeng/button';
import { Checkbox } from 'primeng/checkbox';
import { firstValueFrom } from 'rxjs';
import { PagedResult } from '../../../../core/api/models/api.models';
import { errorKey } from '../../../../core/api/models/api-error';
import { SessionService } from '../../../../core/auth/services/session.service';
import { I18nService } from '../../../../core/i18n/services/i18n.service';
import { AdminReviewService } from '../../../../core/reviews/admin-review.service';
import {
  AdminReview,
  REVIEW_STATUSES,
  ReviewStatus,
  ReviewsDecided,
} from '../../../../core/reviews/review.models';
import { ToastService } from '../../../../core/toast/toast.service';
import { EmptyState } from '../../../../shared/components/empty-state/empty-state';
import { LoadError } from '../../../../shared/components/load-error/load-error';
import { Rating } from '../../../../shared/components/rating/rating';
import { ReviewStatusBadge } from '../../../../shared/components/review-status/review-status';
import { SelectField } from '../../../../shared/components/select-field/select-field';
import { TextField } from '../../../../shared/components/text-field/text-field';
import { RowAction, RowMenu } from '../../row-menu/row-menu';
import { StatusTab, StatusTabs } from '../../status-tabs/status-tabs';
import { TableFooter } from '../../table-footer/table-footer';
import { RejectReviewDialog } from '../reject-dialog/reject-dialog';
import { PageSkeleton } from '../../../../shared/components/page-skeleton/page-skeleton';

const STARS = [5, 4, 3, 2, 1];
/** What the address says for the reviews of every status. Without a status, it is about those that wait. */
const ALL = 'All';

/** What customers wrote, and whether it is in the store. The choices are in the address. */
@Component({
  selector: 'app-admin-reviews',
  imports: [
    FormsModule,
    ReactiveFormsModule,
    RouterLink,
    ButtonDirective,
    ButtonIcon,
    ButtonLabel,
    Checkbox,
    EmptyState,
    LoadError,
    Rating,
    RejectReviewDialog,
    ReviewStatusBadge,
    RowMenu,
    SelectField,
    StatusTabs,
    TableFooter,
    TextField,
    PageSkeleton,
  ],
  templateUrl: './reviews.html',
  styleUrl: './reviews.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AdminReviews {
  private readonly toast = inject(ToastService);
  private readonly service = inject(AdminReviewService);
  private readonly router = inject(Router);
  private readonly session = inject(SessionService);
  private readonly document = inject(DOCUMENT);
  protected readonly i18n = inject(I18nService);
  protected readonly t = this.i18n.t;

  private readonly heading = viewChild.required<ElementRef<HTMLElement>>('heading');
  private readonly dialog = viewChild.required(RejectReviewDialog);

  // From the query of the address, where people can write anything.
  readonly search = input<string>();
  readonly status = input<string>();
  readonly rating = input<string>();
  readonly page = input<string>();

  /** Null for all. */
  private readonly shownStatus = computed((): ReviewStatus | null =>
    this.status() === ALL
      ? null
      : (REVIEW_STATUSES.find((status) => status === this.status()) ?? 'Pending'),
  );
  private readonly filter = computed(() => ({
    search: this.search(),
    rating: STARS.find((stars) => String(stars) === this.rating()),
  }));
  /** Besides the tab. */
  protected readonly filtered = computed(() => Object.values(this.filter()).some(Boolean));
  private readonly pageNumber = computed(() => Math.max(1, Math.trunc(Number(this.page())) || 1));

  protected readonly form = inject(NonNullableFormBuilder).group({ search: '', rating: '' });
  protected readonly ratingOptions = computed(() => [
    { value: '', label: this.t('rating.any') },
    ...STARS.map((stars) => ({ value: String(stars), label: this.t('rating.of', { stars }) })),
  ]);

  protected readonly reviews = rxResource({
    params: () => ({
      ...this.filter(),
      status: this.shownStatus() ?? undefined,
      page: this.pageNumber(),
    }),
    stream: ({ params }) => this.service.find(params),
  });
  private readonly counts = rxResource({
    params: () => this.filter(),
    stream: ({ params }) => this.service.count(params),
  });
  protected readonly tabs = computed((): StatusTab[] => {
    // The tabs also work without the numbers.
    const counts = this.counts.hasValue() ? this.counts.value() : null;
    return [
      {
        value: null,
        label: 'adminReviews.tab.Pending',
        count: counts && counts.pending,
        hot: true,
      },
      { value: 'Approved', label: 'adminReviews.tab.Approved', count: counts && counts.approved },
      { value: 'Rejected', label: 'adminReviews.tab.Rejected', count: counts && counts.rejected },
      {
        value: ALL,
        label: 'list.all',
        count: counts && counts.pending + counts.approved + counts.rejected,
      },
    ];
  });
  protected readonly shownTab = computed(() => {
    const status = this.shownStatus();
    return status === 'Pending' ? null : (status ?? ALL);
  });
  /** Stays while the list is loaded again after a decision. */
  protected readonly shown = linkedSignal<
    PagedResult<AdminReview> | undefined,
    PagedResult<AdminReview> | undefined
  >({
    source: () => (this.reviews.hasValue() ? this.reviews.value() : undefined),
    computation: (loaded, previous) => loaded ?? previous?.value,
  });

  /**
   * The versions of the chosen reviews on this page. A review that changed meanwhile has another one, so nobody decides
   * about words they haven't read.
   */
  private readonly chosenVersions = linkedSignal<
    PagedResult<AdminReview> | undefined,
    ReadonlySet<string>
  >({
    source: () => this.shown(),
    computation: (list, previous) =>
      new Set(
        list?.items.map(({ version }) => version).filter((version) => previous?.value.has(version)),
      ),
  });
  protected readonly chosen = computed(() =>
    (this.shown()?.items ?? []).filter(({ version }) => this.chosenVersions().has(version)),
  );
  protected readonly toApprove = computed(() =>
    this.chosen().filter(({ status }) => status !== 'Approved'),
  );
  protected readonly toReject = computed(() =>
    this.chosen().filter(({ status }) => status !== 'Rejected'),
  );

  /** What the page says when there are no reviews. */
  protected readonly emptyText = computed(() => {
    if (this.filtered()) {
      return 'adminReviews.none';
    }
    switch (this.shownStatus()) {
      case null:
        return 'adminReviews.empty';
      case 'Pending':
        return 'adminReviews.nothingWaits';
      default:
        return 'adminReviews.noneHere';
    }
  });

  private readonly canSeeOrder = computed(() => this.session.can('orders.read'));

  /** The id of the review, or that it is about the chosen ones. */
  protected readonly busy = signal<string | null>(null);

  constructor() {
    effect(() => {
      // The last reviews of this page may just have gone to another tab.
      if (
        this.reviews.hasValue() &&
        this.reviews.value().items.length === 0 &&
        this.pageNumber() > 1
      ) {
        void this.router.navigate([], {
          queryParams: { page: null },
          queryParamsHandling: 'merge',
        });
      }
    });
    effect(() => {
      const { search = '', rating = '' } = this.filter();
      // Without an event, which would look like a new choice.
      this.form.setValue({ search, rating: String(rating) }, { emitEvent: false });
    });
    this.form.controls.rating.valueChanges.pipe(takeUntilDestroyed()).subscribe(() => this.apply());
  }

  protected apply(): void {
    const { search, rating } = this.form.getRawValue();
    // Without a page, because the old one may not exist in the new list.
    void this.router.navigate([], {
      queryParams: { search: search.trim() || null, rating: rating || null, page: null },
      queryParamsHandling: 'merge',
    });
  }

  protected choose({ version }: AdminReview): void {
    this.chosenVersions.update((versions) => {
      const next = new Set(versions);
      if (!next.delete(version)) {
        next.add(version);
      }
      return next;
    });
  }

  protected chooseAll(all: boolean): void {
    this.chosenVersions.set(
      new Set(all ? this.shown()?.items.map(({ version }) => version) : undefined),
    );
  }

  protected actionsOf(review: AdminReview): readonly RowAction[] {
    const { product, orderId, status } = review;
    return [
      { label: 'adminReviews.openProduct', icon: 'pi-eye', link: ['/products', product.slug] },
      ...(orderId !== null && this.canSeeOrder()
        ? [
            {
              label: 'adminReviews.openOrder',
              icon: 'pi-receipt',
              link: ['/admin/orders', orderId],
            } as const,
          ]
        : []),
      ...(status !== 'Rejected'
        ? [
            {
              label: status === 'Approved' ? 'adminReviews.hide' : 'adminReviews.reject',
              icon: status === 'Approved' ? 'pi-eye-slash' : 'pi-times',
              run: () => void this.reject(review),
              danger: true,
            } as const,
          ]
        : []),
    ];
  }

  protected async approve(review: AdminReview): Promise<void> {
    await this.decide(review.id, async () => {
      await firstValueFrom(this.service.approve(review));
      this.toast.success('adminReviews.approved', { name: review.customerName });
      this.leave(review);
    });
  }

  protected async approveChosen(): Promise<void> {
    await this.decide('chosen', async () => {
      const decided = await firstValueFrom(this.service.approveAll(this.toApprove()));
      this.tell('adminReviews.approvedMany', decided);
    });
  }

  private async reject(review: AdminReview): Promise<void> {
    if (await this.dialog().open([review])) {
      this.toast.success('adminReviews.rejected', { name: review.customerName });
      this.leave(review);
    }
    // Without a decision too: it may have been refused because the customer changed the review.
    this.reload();
  }

  protected async rejectChosen(): Promise<void> {
    const reviews = this.toReject();
    const decided = await this.dialog().open(reviews);
    if (decided && reviews.length === 1) {
      this.toast.success('adminReviews.rejected', { name: reviews[0].customerName });
      this.heading().nativeElement.focus();
    } else if (decided) {
      this.tell('adminReviews.rejectedMany', decided);
    }
    this.reload();
  }

  private async decide(busy: string, run: () => Promise<void>): Promise<void> {
    if (this.busy() !== null) {
      return;
    }
    this.busy.set(busy);
    try {
      await run();
    } catch (failure) {
      this.toast.error(errorKey(failure));
    } finally {
      this.busy.set(null);
    }
    // After a refusal too: the customer may just have changed the review.
    this.reload();
  }

  private tell(
    text: 'adminReviews.approvedMany' | 'adminReviews.rejectedMany',
    { changed, skipped }: ReviewsDecided,
  ): void {
    if (changed > 0) {
      this.toast.success(text, { count: this.i18n.formatNumber(changed) });
    }
    if (skipped > 0) {
      this.toast.error('adminReviews.skipped', { count: this.i18n.formatNumber(skipped) });
    }
    // The buttons that were pressed are gone.
    this.heading().nativeElement.focus();
  }

  /** The button that was pressed is gone. Only in the list of all reviews, the row is still there. */
  private leave({ id }: AdminReview): void {
    const next =
      this.shownStatus() === null
        ? this.document.getElementById(`review-${id}`)
        : this.heading().nativeElement;
    // The page stays where it is, for the next review.
    next?.focus({ preventScroll: true });
  }

  private reload(): void {
    this.reviews.reload();
    this.counts.reload();
  }
}
