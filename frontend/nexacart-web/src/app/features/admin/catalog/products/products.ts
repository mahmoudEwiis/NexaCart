import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  computed,
  effect,
  inject,
  input,
  signal,
  viewChild,
} from '@angular/core';
import { rxResource, takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { NonNullableFormBuilder, ReactiveFormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { ButtonDirective } from 'primeng/button';
import { TableModule } from 'primeng/table';
import { Tag } from 'primeng/tag';
import { firstValueFrom, merge } from 'rxjs';
import { errorKey } from '../../../../core/api/models/api-error';
import { SessionService } from '../../../../core/auth/services/session.service';
import { BrandAdminService } from '../../../../core/catalog/brand-admin.service';
import { CategoryAdminService } from '../../../../core/catalog/category-admin.service';
import { flattenTree, toCategoryTree } from '../../../../core/catalog/category-tree';
import { ProductAdminService } from '../../../../core/catalog/product-admin.service';
import {
  PRODUCT_STATUSES,
  ProductStatus,
  ProductSummary,
  statusOf,
} from '../../../../core/catalog/product.models';
import { TranslationKey } from '../../../../core/i18n/models/translation.models';
import { I18nService } from '../../../../core/i18n/services/i18n.service';
import { ToastService } from '../../../../core/toast/toast.service';
import { ConfirmDialog } from '../../../../shared/components/confirm-dialog/confirm-dialog';
import { EmptyState } from '../../../../shared/components/empty-state/empty-state';
import { LoadError } from '../../../../shared/components/load-error/load-error';
import { SelectField } from '../../../../shared/components/select-field/select-field';
import { TextField } from '../../../../shared/components/text-field/text-field';
import { TableFooter } from '../../table-footer/table-footer';
import { PageSkeleton } from '../../../../shared/components/page-skeleton/page-skeleton';

/** Finds products. The filters are in the address, so going back from a product returns to the same list. */
@Component({
  selector: 'app-products',
  imports: [
    ReactiveFormsModule,
    RouterLink,
    ButtonDirective,
    ConfirmDialog,
    EmptyState,
    LoadError,
    SelectField,
    TableFooter,
    TableModule,
    Tag,
    TextField,
    PageSkeleton,
  ],
  templateUrl: './products.html',
  styleUrl: './products.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Products {
  private readonly toast = inject(ToastService);
  private readonly service = inject(ProductAdminService);
  private readonly brandService = inject(BrandAdminService);
  private readonly categoryService = inject(CategoryAdminService);
  private readonly router = inject(Router);
  private readonly session = inject(SessionService);
  protected readonly i18n = inject(I18nService);
  protected readonly t = this.i18n.t;

  private readonly heading = viewChild.required<ElementRef<HTMLElement>>('heading');
  private readonly confirmation = viewChild.required(ConfirmDialog);

  // From the query of the address.
  readonly search = input<string>();
  readonly categoryId = input<string>();
  readonly brandId = input<string>();
  readonly status = input<string>();
  readonly page = input<string>();

  private readonly filter = computed(() => ({
    search: this.search(),
    categoryId: this.categoryId(),
    brandId: this.brandId(),
    status: PRODUCT_STATUSES.find((status) => status === this.status()),
  }));
  protected readonly filtered = computed(() => Object.values(this.filter()).some(Boolean));

  protected readonly form = inject(NonNullableFormBuilder).group({
    search: '',
    categoryId: '',
    brandId: '',
    status: '',
  });

  protected readonly products = rxResource({
    params: () => ({ ...this.filter(), page: Math.max(1, Math.trunc(Number(this.page())) || 1) }),
    stream: ({ params }) => this.service.find(params),
  });
  private readonly categories = rxResource({ stream: () => this.categoryService.getAll() });
  private readonly brands = rxResource({ stream: () => this.brandService.getAll() });

  protected readonly categoryOptions = computed(() => [
    { value: '', label: this.t('product.anyCategory') },
    ...flattenTree(toCategoryTree(this.categories.hasValue() ? this.categories.value() : [])).map(
      ({ category, path }) => ({
        value: category.id,
        label: path.map((step) => this.i18n.nameOf(step)).join(' › '),
      }),
    ),
  ]);
  protected readonly brandOptions = computed(() => [
    { value: '', label: this.t('product.anyBrand') },
    ...(this.brands.hasValue() ? this.brands.value() : []).map((brand) => ({
      value: brand.id,
      label: this.i18n.nameOf(brand),
    })),
  ]);
  protected readonly statusOptions = computed(() => [
    { value: '', label: this.t('product.anyStatus') },
    ...PRODUCT_STATUSES.map((status: ProductStatus) => ({
      value: status,
      label: this.t(`product.status.${status}`),
    })),
  ]);

  protected readonly canAdd = computed(() => this.session.can('products.create'));
  protected readonly canEdit = computed(() => this.session.can('products.update'));
  protected readonly canDelete = computed(() => this.session.can('products.delete'));

  protected readonly busy = signal(false);
  protected readonly toDelete = signal<ProductSummary | null>(null);

  constructor() {
    effect(() => {
      const { search = '', categoryId = '', brandId = '', status = '' } = this.filter();
      // Without an event, which would look like a new choice.
      this.form.setValue({ search, categoryId, brandId, status }, { emitEvent: false });
    });

    const { categoryId, brandId, status } = this.form.controls;
    merge(categoryId.valueChanges, brandId.valueChanges, status.valueChanges)
      .pipe(takeUntilDestroyed())
      .subscribe(() => this.apply());
  }

  protected apply(): void {
    const values = Object.entries(this.form.getRawValue()).map(([name, value]) => [
      name,
      value.trim() || null,
    ]);
    // Without a page, because the old one may not exist in the new list.
    void this.router.navigate([], { queryParams: Object.fromEntries(values) });
  }

  protected statusKey(product: ProductSummary): TranslationKey {
    return `product.status.${statusOf(product)}`;
  }

  protected severityOf(product: ProductSummary) {
    return ({ draft: 'secondary', published: 'success', archived: 'secondary' } as const)[
      statusOf(product)
    ];
  }

  protected stockKey({ stockStatus }: ProductSummary): TranslationKey {
    return `inventory.status.${stockStatus}`;
  }

  /** A row that changes keeps its elements, and the focus in them. */
  protected readonly byId = (_: number, { id }: ProductSummary): string => id;

  /** PrimeNG wants an array that it could change. */
  protected rowsOf(products: readonly ProductSummary[]): ProductSummary[] {
    return products as ProductSummary[];
  }

  protected priceOf({ minPrice, maxPrice }: ProductSummary): string {
    const from = this.i18n.formatPrice(minPrice);
    return minPrice === maxPrice ? from : `${from} – ${this.i18n.formatPrice(maxPrice)}`;
  }

  /** Hides a product from the store, or shows it. Nothing is asked, because it can be taken back. */
  protected async setPublished(
    product: ProductSummary,
    isPublished: boolean,
    button: HTMLElement,
  ): Promise<void> {
    if (this.busy()) {
      return;
    }

    this.busy.set(true);
    try {
      const { isActive, isPublished: now } = await firstValueFrom(
        this.service.setPublished(product.id, isPublished),
      );
      // The row stays where it is, even when the list is only of the others, so a mistake is easy to see.
      this.products.update(
        (list) =>
          list && {
            ...list,
            items: list.items.map((item) =>
              item.id === product.id ? { ...item, isActive, isPublished: now } : item,
            ),
          },
      );
      this.toast.success(
        now ? 'product.shown' : 'product.hidden',
        { name: this.i18n.nameOf(product) },
        {
          label: 'form.undo',
          run: () => {
            // The message goes away together with its button.
            button.focus();
            void this.setPublished(product, !now, button);
          },
        },
      );
    } catch (error) {
      this.toast.error(errorKey(error));
      this.products.reload();
    } finally {
      this.busy.set(false);
    }
  }

  protected async delete(product: ProductSummary): Promise<void> {
    this.toDelete.set(product);
    if (!(await this.confirmation().ask())) {
      return;
    }

    this.busy.set(true);
    try {
      await firstValueFrom(this.service.delete(product.id));
      this.toast.success('form.deleted');
      // The button that was pressed is about to disappear.
      this.heading().nativeElement.focus();
    } catch (error) {
      this.toast.error(errorKey(error));
    } finally {
      this.busy.set(false);
      this.products.reload();
    }
  }
}
