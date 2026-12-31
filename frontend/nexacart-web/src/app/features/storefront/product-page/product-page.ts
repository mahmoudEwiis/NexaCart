import {
  ChangeDetectionStrategy,
  Component,
  computed,
  inject,
  input,
  linkedSignal,
} from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { ButtonDirective } from 'primeng/button';
import { ApiError } from '../../../core/api/models/api-error';
import { StoreCatalogService } from '../../../core/catalog/store-catalog.service';
import { I18nService } from '../../../core/i18n/services/i18n.service';
import { TranslatedTitleStrategy } from '../../../core/i18n/services/translated-title-strategy';
import { Breadcrumbs } from '../../../shared/components/breadcrumbs/breadcrumbs';
import { LoadError } from '../../../shared/components/load-error/load-error';
import { Price } from '../../../shared/components/price/price';
import { ProductGrid } from '../../../shared/components/product-grid/product-grid';
import { Rating } from '../../../shared/components/rating/rating';
import { SaveButton } from '../../../shared/components/save-button/save-button';
import { restoreScroll } from '../../../shared/routing/restore-scroll';
import { AddToCart } from '../add-to-cart/add-to-cart';
import { ProductGallery } from '../product-gallery/product-gallery';
import { ProductReviews } from '../product-reviews/product-reviews';
import { VariantPicker } from '../variant-picker/variant-picker';

@Component({
  selector: 'app-product-page',
  imports: [
    RouterLink,
    ButtonDirective,
    AddToCart,
    Breadcrumbs,
    LoadError,
    Price,
    ProductGallery,
    ProductGrid,
    ProductReviews,
    Rating,
    SaveButton,
    VariantPicker,
  ],
  templateUrl: './product-page.html',
  styleUrls: ['../../../shared/styles/page.scss', './product-page.scss'],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ProductPage {
  private readonly catalog = inject(StoreCatalogService);
  protected readonly i18n = inject(I18nService);
  protected readonly t = this.i18n.t;

  /** From the address. */
  readonly slug = input.required<string>();

  protected readonly product = rxResource({
    params: () => this.slug(),
    stream: ({ params }) => this.catalog.get(params),
  });
  private readonly loaded = computed(() =>
    this.product.hasValue() ? this.product.value() : undefined,
  );
  /** Customers can't tell a hidden product from one that never existed. */
  protected readonly gone = computed(() => {
    const error = this.product.error();
    return error instanceof ApiError && error.status === 404;
  });

  private readonly relatedProducts = rxResource({
    params: () => this.loaded()?.id,
    stream: ({ params }) => this.catalog.related(params),
  });
  /** An extra, so the page doesn't mention it when they can't be loaded. */
  protected readonly related = computed(() =>
    this.relatedProducts.hasValue() ? this.relatedProducts.value() : [],
  );

  protected readonly variant = linkedSignal(() => {
    const variants = this.loaded()?.variants;
    return variants?.find(({ stock }) => stock !== 'OutOfStock') ?? variants?.[0];
  });
  protected readonly description = computed(() => {
    const product = this.loaded();
    return product ? this.i18n.textOf(product.description, product.descriptionAr) : null;
  });
  protected readonly breadcrumbs = computed(() => {
    const product = this.loaded();
    if (!product) {
      return [];
    }
    const category = product.categories[0];
    return [
      category
        ? { label: this.i18n.nameOf(category), path: `/categories/${category.slug}` }
        : { label: this.t('store.products'), path: '/products' },
      { label: this.i18n.nameOf(product), path: `/products/${product.slug}` },
    ];
  });

  constructor() {
    inject(TranslatedTitleStrategy).describePage(
      () => {
        const product = this.loaded();
        // Search engines read the English page.
        const own = this.i18n.language() === 'en' ? product?.metaTitle : null;
        return own || (product ? this.i18n.nameOf(product) : null);
      },
      () => this.loaded()?.metaDescription || null,
    );
    restoreScroll(() => this.product.hasValue());
  }
}
