import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  computed,
  inject,
  input,
  linkedSignal,
  signal,
  viewChild,
} from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { Router, RouterLink } from '@angular/router';
import { ButtonDirective } from 'primeng/button';
import { PagedResult } from '../../../core/api/models/api.models';
import { StoreCatalogService, pathTo } from '../../../core/catalog/store-catalog.service';
import {
  PRODUCT_SORTS,
  ProductFilters,
  RATING_CHOICES,
  StoreProductSummary,
} from '../../../core/catalog/store.models';
import { I18nService } from '../../../core/i18n/services/i18n.service';
import { TranslatedTitleStrategy } from '../../../core/i18n/services/translated-title-strategy';
import { Breadcrumbs } from '../../../shared/components/breadcrumbs/breadcrumbs';
import { LoadError } from '../../../shared/components/load-error/load-error';
import { Pager } from '../../../shared/components/pager/pager';
import { ProductGrid } from '../../../shared/components/product-grid/product-grid';
import { ProductGridSkeleton } from '../../../shared/components/product-grid-skeleton/product-grid-skeleton';
import { NotFound } from '../../../shared/pages/not-found/not-found';
import { restoreScroll } from '../../../shared/routing/restore-scroll';
import { ProductFiltersForm } from '../product-filters/product-filters';

/**
 * All products, those of a category, or the results of a search. Every choice is in the address, so lists can be shared
 * and going back from a product returns to the same list.
 */
@Component({
  selector: 'app-product-list',
  imports: [
    RouterLink,
    ButtonDirective,
    Breadcrumbs,
    LoadError,
    NotFound,
    Pager,
    ProductFiltersForm,
    ProductGrid,
    ProductGridSkeleton,
  ],
  templateUrl: './product-list.html',
  styleUrls: ['../../../shared/styles/page.scss', './product-list.scss'],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ProductList {
  private readonly catalog = inject(StoreCatalogService);
  private readonly router = inject(Router);
  protected readonly i18n = inject(I18nService);
  protected readonly t = this.i18n.t;
  protected readonly sorts = PRODUCT_SORTS;

  private readonly heading = viewChild.required<ElementRef<HTMLElement>>('heading');

  /** Of the category, from the path. */
  readonly slug = input<string>();
  // From the query of the address, where people can write anything.
  readonly search = input<string>();
  readonly brandIds = input<string | readonly string[]>();
  readonly minPrice = input<string>();
  readonly maxPrice = input<string>();
  readonly onSale = input<string>();
  readonly inStock = input<string>();
  readonly minRating = input<string>();
  readonly sort = input<string>();
  readonly page = input<string>();

  protected readonly filters = computed<ProductFilters>(() => {
    const [min, max] = [toAmount(this.minPrice()), toAmount(this.maxPrice())];
    const reversed = min !== null && max !== null && min > max;
    return {
      brandIds: [this.brandIds() ?? []]
        .flat()
        .map(Number)
        .filter((id) => Number.isInteger(id) && id > 0),
      minPrice: reversed ? max : min,
      maxPrice: reversed ? min : max,
      onSale: this.onSale() === 'true',
      inStock: this.inStock() === 'true',
      minRating: RATING_CHOICES.find((stars) => String(stars) === this.minRating()) ?? null,
    };
  });
  protected readonly filtered = computed(() => {
    const { brandIds, minPrice, maxPrice, onSale, inStock, minRating } = this.filters();
    return (
      brandIds.length > 0 ||
      minPrice !== null ||
      maxPrice !== null ||
      minRating !== null ||
      onSale ||
      inStock
    );
  });
  protected readonly currentSort = computed(
    () => PRODUCT_SORTS.find((sort) => sort === this.sort()) ?? 'newest',
  );

  protected readonly categories = rxResource({ stream: () => this.catalog.categories() });
  private readonly brandList = rxResource({ stream: () => this.catalog.brands() });
  /** The list is still useful without this filter. */
  protected readonly brands = computed(() =>
    this.brandList.hasValue() ? this.brandList.value() : [],
  );

  /** From the main category down to this one. Empty on the page of all products. */
  private readonly path = computed(() => {
    const slug = this.slug();
    return slug && this.categories.hasValue() ? pathTo(this.categories.value(), slug) : [];
  });
  protected readonly category = computed(() => this.path().at(-1));
  protected readonly unknownCategory = computed(
    () => !!this.slug() && this.categories.hasValue() && !this.category(),
  );
  /** Leads further down, or to the main categories. */
  protected readonly narrower = computed(
    () =>
      this.category()?.children ??
      (!this.slug() && this.categories.hasValue() ? this.categories.value() : []),
  );
  protected readonly breadcrumbs = computed(() => [
    { label: this.t('store.categories'), path: '/categories' },
    ...this.path().map((step) => ({
      label: this.i18n.nameOf(step),
      path: `/categories/${step.slug}`,
    })),
  ]);
  protected readonly title = computed(() => {
    const category = this.category();
    if (category) {
      return this.i18n.nameOf(category);
    }
    const search = this.search();
    return search ? this.t('search.results', { text: search }) : this.t('store.products');
  });
  protected readonly description = computed(() => {
    const category = this.category();
    return category ? this.i18n.textOf(category.description, category.descriptionAr) : null;
  });

  protected readonly products = rxResource({
    params: () => {
      const categoryId = this.category()?.id;
      // Which category it is has to be known first.
      if (this.slug() && categoryId === undefined) {
        return undefined;
      }
      return {
        ...this.filters(),
        search: this.search(),
        categoryId,
        sort: this.currentSort(),
        page: Math.max(1, Math.trunc(Number(this.page())) || 1),
      };
    },
    stream: ({ params }) => this.catalog.find(params),
  });
  /** Keeps the last list while the next one is loading, so the page doesn't jump. */
  protected readonly shown = linkedSignal<
    PagedResult<StoreProductSummary> | undefined,
    PagedResult<StoreProductSummary> | undefined
  >({
    source: () => (this.products.hasValue() ? this.products.value() : undefined),
    computation: (loaded, previous) => loaded ?? previous?.value,
  });
  protected readonly loadError = computed(() =>
    this.slug() ? (this.categories.error() ?? this.products.error()) : this.products.error(),
  );

  /** Only matters on narrow screens. Wide ones always show the filters. */
  protected readonly filtersOpen = signal(false);

  constructor() {
    inject(TranslatedTitleStrategy).describePage(
      () => (this.slug() && !this.category() ? null : this.title()),
      () => this.description(),
    );
    restoreScroll(() => this.products.hasValue());
  }

  protected retry(): void {
    if (this.categories.error()) {
      this.categories.reload();
    }
    if (this.products.error()) {
      this.products.reload();
    }
  }

  protected apply({
    brandIds,
    minPrice,
    maxPrice,
    onSale,
    inStock,
    minRating,
  }: ProductFilters): void {
    this.filtersOpen.set(false);
    // On narrow screens, the button that was pressed is gone now.
    this.focusHeading();
    void this.router.navigate([], {
      queryParams: {
        brandIds,
        minPrice,
        maxPrice,
        onSale: onSale || null,
        inStock: inStock || null,
        minRating,
        page: null,
      },
      queryParamsHandling: 'merge',
    });
  }

  protected focusHeading(): void {
    this.heading().nativeElement.focus();
  }
}

/** Ignores what isn't a price, the same way as the field. */
const toAmount = (value: string | undefined): number | null =>
  value && /^\d{1,7}(\.\d{1,2})?$/.test(value) ? Number(value) : null;
