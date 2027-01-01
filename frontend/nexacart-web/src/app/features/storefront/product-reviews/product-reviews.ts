import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  Injector,
  afterNextRender,
  afterRenderEffect,
  computed,
  inject,
  input,
  linkedSignal,
  output,
  signal,
  viewChild,
} from '@angular/core';
import { rxResource, toSignal } from '@angular/core/rxjs-interop';
import { ActivatedRoute } from '@angular/router';
import { Avatar } from 'primeng/avatar';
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
  imports: [Avatar, ButtonDirective, LoadError, OwnReviewBox, Rating],
  templateUrl: './product-reviews.html',
  styleUrls: ['../../../shared/styles/page.scss', './product-reviews.scss'],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ProductReviews {
  private readonly reviews = inject(ReviewService);
  protected readonly i18n = inject(I18nService);
  protected readonly t = this.i18n.t;
  private readonly injector = inject(Injector);
  private readonly own = viewChild.required(OwnReviewBox);
  private readonly heading = viewChild.required<ElementRef<HTMLElement>>('heading');

  readonly product = input.required<StoreProduct>();
  /** The page has to make room for them. */
  readonly opened = output();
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
    this.opened.emit();
    afterNextRender(
      {
        read: () => {
          const heading = this.heading().nativeElement;
          heading.focus({ preventScroll: true });
          heading.scrollIntoView();
        },
      },
      { injector: this.injector },
    );
  }

  /** The first letter of a name, for the circle next to it. */
  protected initial(name: string): string {
    return [...name.trim()][0]?.toLocaleUpperCase(this.i18n.locale()) ?? '';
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
