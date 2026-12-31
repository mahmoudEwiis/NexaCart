import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  afterRenderEffect,
  computed,
  inject,
  input,
  linkedSignal,
  signal,
  viewChild,
} from '@angular/core';
import { rxResource, toSignal } from '@angular/core/rxjs-interop';
import { ActivatedRoute } from '@angular/router';
import { ButtonDirective } from 'primeng/button';
import { firstValueFrom } from 'rxjs';
import { errorKey } from '../../../core/api/models/api-error';
import { StoreProduct } from '../../../core/catalog/store.models';
import { TranslationKey } from '../../../core/i18n/models/translation.models';
import { I18nService } from '../../../core/i18n/services/i18n.service';
import { Review } from '../../../core/reviews/review.models';
import { ReviewService } from '../../../core/reviews/review.service';
import { LoadError } from '../../../shared/components/load-error/load-error';
import { Rating } from '../../../shared/components/rating/rating';
import { OwnReviewBox } from './own-review';

/** What customers think of a product. */
@Component({
  selector: 'app-product-reviews',
  imports: [ButtonDirective, LoadError, OwnReviewBox, Rating],
  template: `
    <h2 #heading tabindex="-1">{{ t('reviews.title') }}</h2>
    <app-own-review [productId]="productId()" (changed)="first.reload()" />
    @if (first.error(); as loadError) {
      <app-load-error [error]="loadError" (retry)="first.reload()" />
    } @else if (first.hasValue()) {
      @if (shown().length > 0) {
        <ul>
          @for (review of shown(); track review.id) {
            <li>
              <div class="by">
                <bdi class="name">{{ review.authorName }}</bdi>
                <app-rating [value]="review.rating" />
                <time class="soft" [attr.datetime]="review.createdAt">{{
                  i18n.formatDay(review.createdAt)
                }}</time>
              </div>
              @if (review.comment) {
                <p class="comment" dir="auto">{{ review.comment }}</p>
              }
            </li>
          }
        </ul>
        @if (error(); as text) {
          <p class="alert" role="alert">{{ t(text) }}</p>
        }
        @if (lastPage() < first.value().totalPages) {
          <button
            pButton
            type="button"
            severity="secondary"
            loadingIcon="pi pi-spin pi-spinner"
            [loading]="busy()"
            (click)="loadMore()"
          >
            {{ t('reviews.more') }}
          </button>
        }
      } @else {
        <p>{{ t('reviews.none') }}</p>
      }
    }
  `,
  styleUrls: ['../../../shared/styles/page.scss', './product-reviews.scss'],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ProductReviews {
  private readonly reviews = inject(ReviewService);
  protected readonly i18n = inject(I18nService);
  protected readonly t = this.i18n.t;
  private readonly own = viewChild.required(OwnReviewBox);
  private readonly heading = viewChild.required<ElementRef<HTMLElement>>('heading');

  readonly product = input.required<StoreProduct>();
  protected readonly productId = computed(() => this.product().id);

  protected readonly first = rxResource({
    params: () => ({ id: this.productId() }),
    stream: ({ params }) => this.reviews.find(params.id, 1),
  });
  private readonly firstPage = computed(() =>
    this.first.hasValue() ? this.first.value() : undefined,
  );
  /** From the next pages. Starts again whenever the first page is loaded. */
  private readonly older = linkedSignal<unknown, readonly Review[]>({
    source: this.firstPage,
    computation: () => [],
  });
  protected readonly lastPage = linkedSignal({ source: this.firstPage, computation: () => 1 });
  protected readonly shown = computed(() => {
    const all = [...(this.firstPage()?.items ?? []), ...this.older()];
    // A new review moves the others to the next page, so one can arrive twice.
    return [...new Map(all.map((review) => [review.id, review])).values()];
  });
  protected readonly busy = signal(false);
  protected readonly error = linkedSignal<unknown, TranslationKey | null>({
    source: this.firstPage,
    computation: () => null,
  });

  constructor() {
    const fragment = toSignal(inject(ActivatedRoute).fragment);
    // Other pages link here. The browser can't go here itself, because the page is too short until all is loaded.
    const asked = linkedSignal(() => fragment() === 'reviews');
    afterRenderEffect(() => {
      if (asked() && this.own().settled() && !this.first.isLoading()) {
        asked.set(false);
        this.show();
      }
    });
  }

  show(): void {
    const heading = this.heading().nativeElement;
    heading.focus({ preventScroll: true });
    heading.scrollIntoView();
  }

  protected async loadMore(): Promise<void> {
    if (this.busy()) {
      return;
    }
    this.busy.set(true);
    this.error.set(null);
    const from = this.firstPage();
    const page = this.lastPage() + 1;
    try {
      const { items } = await firstValueFrom(this.reviews.find(this.productId(), page));
      if (from === this.firstPage()) {
        this.older.update((older) => [...older, ...items]);
        this.lastPage.set(page);
      }
    } catch (failure) {
      this.error.set(errorKey(failure));
    } finally {
      this.busy.set(false);
    }
  }
}
