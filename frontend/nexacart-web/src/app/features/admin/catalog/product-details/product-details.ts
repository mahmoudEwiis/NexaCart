import {
  ChangeDetectionStrategy,
  Component,
  computed,
  inject,
  input,
  viewChild,
} from '@angular/core';
import { rxResource, takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { ButtonDirective } from 'primeng/button';
import { Tag } from 'primeng/tag';
import { SessionService } from '../../../../core/auth/services/session.service';
import { MAX_VARIANTS } from '../../../../core/catalog/product.models';
import { ProductAdminService } from '../../../../core/catalog/product-admin.service';
import { I18nService } from '../../../../core/i18n/services/i18n.service';
import { InventoryItem } from '../../../../core/inventory/inventory.models';
import { InventoryService } from '../../../../core/inventory/inventory.service';
import { ToastService } from '../../../../core/toast/toast.service';
import { LoadError } from '../../../../shared/components/load-error/load-error';
import { PageSkeleton } from '../../../../shared/components/page-skeleton/page-skeleton';
import { Rating } from '../../../../shared/components/rating/rating';
import { AdjustmentDialog } from '../../inventory/adjustment-dialog/adjustment-dialog';
import { ProductVisibility, severityOf, statusKeyOf } from '../product-visibility';
import { StockMovements } from '../stock-movements/stock-movements';

/** One product: what it is, how much there is of it, and everything that changed its stock. */
@Component({
  selector: 'app-product-details',
  imports: [
    RouterLink,
    ButtonDirective,
    AdjustmentDialog,
    LoadError,
    PageSkeleton,
    Rating,
    StockMovements,
    Tag,
  ],
  templateUrl: './product-details.html',
  styleUrl: './product-details.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ProductDetails {
  private readonly toast = inject(ToastService);
  private readonly service = inject(ProductAdminService);
  private readonly inventory = inject(InventoryService);
  private readonly session = inject(SessionService);
  protected readonly visibility = inject(ProductVisibility);
  protected readonly i18n = inject(I18nService);
  protected readonly t = this.i18n.t;

  private readonly dialog = viewChild.required(AdjustmentDialog);
  private readonly movements = viewChild(StockMovements);

  /** From the route. */
  readonly id = input.required<string>();
  // Of the movements. From the query of the address.
  readonly kind = input<string>();
  readonly variantId = input<string>();

  protected readonly canEdit = computed(() => this.session.can('products.update'));
  protected readonly canSeeStock = computed(() => this.session.can('inventory.read'));
  protected readonly canAdjust = computed(() => this.session.can('inventory.adjust'));

  protected readonly details = rxResource({
    params: () => this.id(),
    stream: ({ params }) => this.service.get(params),
  });
  private readonly stockOf = computed(() => (this.canSeeStock() ? this.id() : undefined));
  protected readonly stock = rxResource({
    params: () => this.stockOf(),
    stream: ({ params }) =>
      this.inventory.find({ productId: params, page: 1, pageSize: MAX_VARIANTS }),
  });
  protected readonly activity = rxResource({
    params: () => this.stockOf(),
    stream: ({ params }) => this.inventory.activity(params),
  });

  protected readonly picture = computed(() => {
    const images = this.details.hasValue() ? this.details.value().images : [];
    return (images.find((image) => image.isPrimary) ?? images[0])?.image;
  });
  protected readonly price = computed(() => {
    const prices = this.details.hasValue() ? this.details.value().variants.map((v) => v.price) : [];
    const [lowest, highest] = [Math.min(...prices), Math.max(...prices)];
    const from = this.i18n.formatPrice(lowest);
    return lowest === highest ? from : `${from} – ${this.i18n.formatPrice(highest)}`;
  });
  protected readonly variants = computed(() => {
    const items = this.stock.hasValue() ? this.stock.value().items : [];
    return (this.details.hasValue() ? this.details.value().variants : []).map((variant) => ({
      ...variant,
      name: variant.attributes
        .map(({ value, valueAr }) => this.i18n.textOf(value, valueAr))
        .join(' / '),
      stock: items.find((item) => item.variantId === variant.id),
    }));
  });
  protected readonly tiles = computed(() => {
    if (!this.stock.hasValue()) {
      return [];
    }
    const { items } = this.stock.value();
    const sum = (numbers: number[]) => numbers.reduce((total, number) => total + number, 0);
    return [
      {
        label: 'inventory.available',
        // Like in the list, what isn't sold any more doesn't count.
        value: sum(this.variants().map((v) => (v.isActive && v.stock?.available) || 0)),
        hint: 'movement.ofAll',
      },
      {
        label: 'inventory.onHand',
        value: sum(items.map((item) => item.onHand)),
        hint: 'movement.inStore',
      },
      {
        label: 'inventory.reserved',
        value: sum(items.map((item) => item.reserved)),
        hint: 'movement.forOrders',
      },
      ...(this.activity.hasValue()
        ? [
            {
              label: 'movement.shipped' as const,
              value: sum(this.activity.value().changes.map((day) => day.shipped)),
              hint: 'movement.last30' as const,
            },
          ]
        : []),
    ] as const;
  });

  protected readonly statusKeyOf = statusKeyOf;
  protected readonly severityOf = severityOf;

  constructor() {
    this.visibility.changes.pipe(takeUntilDestroyed()).subscribe((changed) => {
      if (!changed) {
        this.details.reload();
      } else if (changed.id === this.id()) {
        this.details.set(changed);
      }
    });
  }

  protected stockKey({ status }: InventoryItem) {
    return `inventory.status.${status}` as const;
  }

  protected async adjust(item: InventoryItem): Promise<void> {
    const saved = await this.dialog().open(item);
    if (!saved) {
      return;
    }
    this.toast.success('inventory.saved', { sku: saved.sku, quantity: saved.available });
    this.stock.reload();
    this.activity.reload();
    this.movements()?.reload();
  }
}
