import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  Injector,
  afterNextRender,
  computed,
  effect,
  inject,
  input,
  linkedSignal,
  untracked,
} from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { ButtonDirective } from 'primeng/button';
import { Select } from 'primeng/select';
import { SelectButton } from 'primeng/selectbutton';
import { Timeline } from 'primeng/timeline';
import { PagedResult } from '../../../../core/api/models/api.models';
import { SessionService } from '../../../../core/auth/services/session.service';
import { I18nService } from '../../../../core/i18n/services/i18n.service';
import {
  InventoryItem,
  STOCK_CHANGE_KINDS,
  StockActivity,
  StockChange,
  StockChangeKind,
} from '../../../../core/inventory/inventory.models';
import { InventoryService } from '../../../../core/inventory/inventory.service';
import { EmptyState } from '../../../../shared/components/empty-state/empty-state';
import { LoadError } from '../../../../shared/components/load-error/load-error';
import { PageSkeleton } from '../../../../shared/components/page-skeleton/page-skeleton';
import { dayOf } from '../../../../shared/forms/days';
import { StockChart } from '../stock-chart/stock-chart';
import { stockDays } from '../stock-chart/stock-days';
import { dayName, shortDay, timeOf } from './moments';

const PAGE_SIZE = 10;
/** With more variants than this, they are in a list that opens. */
const MAX_BUTTONS = 6;
const ICONS: Readonly<Record<StockChangeKind, string>> = {
  Added: 'pi pi-arrow-up',
  Removed: 'pi pi-arrow-down',
  Reserved: 'pi pi-lock',
};

/** Everything that happened to the stock of a product, the newest first. The filters are in the address. */
@Component({
  selector: 'app-stock-movements',
  imports: [
    FormsModule,
    RouterLink,
    ButtonDirective,
    EmptyState,
    LoadError,
    PageSkeleton,
    Select,
    SelectButton,
    StockChart,
    Timeline,
  ],
  templateUrl: './stock-movements.html',
  styleUrl: './stock-movements.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class StockMovements {
  private readonly service = inject(InventoryService);
  private readonly session = inject(SessionService);
  private readonly router = inject(Router);
  private readonly injector = inject(Injector);
  private readonly element = inject<ElementRef<HTMLElement>>(ElementRef);
  protected readonly i18n = inject(I18nService);
  protected readonly t = this.i18n.t;

  readonly productId = input.required<string>();
  /** The stock of every variant, as it is now. */
  readonly items = input.required<readonly InventoryItem[]>();
  /** Missing until it is there. */
  readonly activity = input<StockActivity>();
  // From the query of the address, where people can write anything.
  readonly kind = input<string>();
  readonly variantId = input<string>();

  protected readonly canSeeOrders = computed(() => this.session.can('orders.read'));

  protected readonly chosenKind = computed(
    () => STOCK_CHANGE_KINDS.find((kind) => kind === this.kind()) ?? '',
  );
  protected readonly chosenVariant = computed(
    () => this.items().find((item) => item.variantId === this.variantId())?.variantId ?? '',
  );
  protected readonly kindOptions = computed(() => [
    { value: '', label: this.t('inventory.anyChange') },
    ...STOCK_CHANGE_KINDS.map((kind) => ({
      value: kind as string,
      label: this.t(`movement.kind.${kind}`),
    })),
  ]);
  private readonly variantNames = computed(
    () => new Map(this.items().map((item) => [item.variantId, this.nameOf(item)])),
  );
  protected readonly variantOptions = computed(() => [
    { value: '', label: this.t('movement.allVariants') },
    ...[...this.variantNames()].map(([value, label]) => ({ value, label })),
  ]);
  protected readonly fewVariants = computed(() => this.items().length <= MAX_BUTTONS);

  protected readonly days = computed(() => {
    const activity = this.activity();
    return activity && stockDays(activity, this.items(), this.chosenVariant());
  });

  private readonly filter = computed(() => ({
    productId: this.productId(),
    variantId: this.chosenVariant() || undefined,
    kind: this.chosenKind() || undefined,
  }));
  /** Another filter starts at the newest again. */
  private readonly page = linkedSignal({ source: this.filter, computation: () => 1 });
  protected readonly changes = rxResource({
    params: () => ({ ...this.filter(), page: this.page(), pageSize: PAGE_SIZE }),
    stream: ({ params }) => this.service.history(params),
  });
  /** What was there stays until the next ones have arrived. */
  private readonly loaded = linkedSignal<
    PagedResult<StockChange> | undefined,
    PagedResult<StockChange> | undefined
  >({
    source: () => (this.changes.hasValue() ? this.changes.value() : undefined),
    computation: (next, previous) => {
      const before = previous?.value;
      if (!next || !before || next.page === 1) {
        return next ?? before;
      }
      // A change that just happened moves the others to the next page, so some arrive twice.
      const known = new Set(before.items.map(({ id }) => id));
      return {
        ...next,
        items: [...before.items, ...next.items.filter(({ id }) => !known.has(id))],
      };
    },
  });
  protected readonly hasOlder = computed(() => {
    const loaded = this.loaded();
    return !!loaded && loaded.page < loaded.totalPages;
  });

  protected readonly rows = computed(() => {
    const locale = this.i18n.locale();
    return this.loaded()?.items.map((change, index, all) => {
      const { createdAt, onHandChange, reservedChange, onHandAfter, reservedAfter } = change;
      const kind = onHandChange > 0 ? 'Added' : onHandChange < 0 ? 'Removed' : 'Reserved';
      const available = onHandAfter - reservedAfter;
      return {
        ...change,
        kind,
        icon: ICONS[kind],
        label: `inventory.type.${change.type}` as const,
        variant: this.items().length > 1 ? this.variantNames().get(change.variantId) : undefined,
        day: shortDay(createdAt, locale),
        dayName: dayName(createdAt, locale),
        time: timeOf(createdAt, locale),
        startsDay: index === 0 || dayOf(createdAt) !== dayOf(all[index - 1].createdAt),
        // What is only reserved is still there, but nobody else can buy it.
        amount: onHandChange ? this.signed(onHandChange) : String(Math.abs(reservedChange)),
        text: this.t(onHandChange ? 'movement.onHand' : 'movement.available', {
          from: this.i18n.formatNumber(
            onHandChange ? onHandAfter - onHandChange : available + reservedChange,
          ),
          to: this.i18n.formatNumber(onHandChange ? onHandAfter : available),
        }),
      };
    });
  });

  /** PrimeNG draws plain boxes, which screen readers would not count. */
  protected readonly attributes = { event: { role: 'listitem' } };
  /** PrimeNG has no input for the name of the one that gets the focus. */
  protected readonly selectAttributes = { dropdown: { 'aria-hidden': true } };

  /** The one to go on reading from, when older ones were asked for. */
  private firstOlder: number | null = null;

  constructor() {
    effect(() => {
      const loaded = this.loaded();
      untracked(() => {
        if (this.firstOlder === null || !loaded || loaded.items.length <= this.firstOlder) {
          return;
        }
        const { id } = loaded.items[this.firstOlder];
        this.firstOlder = null;
        afterNextRender(
          () => this.element.nativeElement.querySelector<HTMLElement>(`#movement-${id}`)?.focus(),
          { injector: this.injector },
        );
      });
    });
  }

  /** After the stock was changed on this page. */
  reload(): void {
    this.page.set(1);
    this.changes.reload();
  }

  protected older(): void {
    const loaded = this.loaded();
    if (loaded && !this.changes.isLoading()) {
      this.firstOlder = loaded.items.length;
      this.page.set(loaded.page + 1);
    }
  }

  protected choose(filter: { kind?: string; variantId?: string }): void {
    const queryParams = Object.fromEntries(
      Object.entries(filter).map(([name, value]) => [name, value || null]),
    );
    void this.router.navigate([], {
      queryParams,
      queryParamsHandling: 'merge',
      // Going back leads to the list of products, and the page stays where it is.
      replaceUrl: true,
      scroll: 'manual',
    });
  }

  private nameOf({ attributes, sku }: InventoryItem): string {
    return (
      attributes.map(({ value, valueAr }) => this.i18n.textOf(value, valueAr)).join(' / ') || sku
    );
  }

  private signed(value: number): string {
    return `${value > 0 ? '+' : '−'}${this.i18n.formatNumber(Math.abs(value))}`;
  }
}
