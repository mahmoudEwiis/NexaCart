import {
  ChangeDetectionStrategy,
  Component,
  computed,
  inject,
  input,
  linkedSignal,
} from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { Params, RouterLink } from '@angular/router';
import { ButtonDirective } from 'primeng/button';
import { TranslationKey } from '../../../../core/i18n/models/translation.models';
import { I18nService } from '../../../../core/i18n/services/i18n.service';
import { DashboardFigures, PERIODS } from '../../../../core/insights/dashboard.models';
import { DashboardService } from '../../../../core/insights/dashboard.service';
import { LoadError } from '../../../../shared/components/load-error/load-error';
import { OrderRows } from '../../orders/order-rows/order-rows';
import { SalesChart } from '../sales-chart/sales-chart';

interface Tile {
  readonly label: TranslationKey;
  readonly value: number;
  /** The page with what was counted. */
  readonly link: string;
  readonly query?: Params;
}

/** How the store is doing. Employees only see what belongs to their work. The period is in the address. */
@Component({
  selector: 'app-dashboard',
  imports: [RouterLink, ButtonDirective, LoadError, OrderRows, SalesChart],
  templateUrl: './dashboard.html',
  styleUrls: [
    '../../../../shared/styles/page.scss',
    '../../inventory/inventory.scss',
    './dashboard.scss',
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Dashboard {
  private readonly service = inject(DashboardService);
  protected readonly i18n = inject(I18nService);
  protected readonly t = this.i18n.t;
  protected readonly periods = PERIODS;

  /** From the query of the address, where people can write anything. */
  readonly days = input<string>();

  protected readonly period = computed(
    () => PERIODS.find((period) => String(period) === this.days()) ?? 30,
  );
  protected readonly figures = rxResource({
    params: () => this.period(),
    stream: ({ params }) => this.service.get(params),
  });
  /** Keeps the old numbers while others are on their way, so the page doesn't jump. */
  protected readonly shown = linkedSignal<DashboardFigures | null, DashboardFigures | null>({
    source: () => (this.figures.hasValue() ? this.figures.value() : null),
    computation: (figures, previous) => figures ?? previous?.value ?? null,
  });

  private readonly tilesOfPeriod = computed<readonly Tile[]>(() => {
    const figures = this.shown();
    if (!figures) {
      return [];
    }
    const { orders, customers, from, to } = figures;
    const ordersWith = (label: TranslationKey, value: number, status?: string): Tile => ({
      label,
      value,
      link: '/admin/orders',
      query: { ...(status && { status }), from, to },
    });
    return [
      ...(orders
        ? [
            ordersWith('dashboard.placed', orders.placed),
            ordersWith('order.status.Delivered', orders.completed, 'Delivered'),
            ordersWith('order.status.Cancelled', orders.cancelled, 'Cancelled'),
            ordersWith('order.status.Returned', orders.returned, 'Returned'),
          ]
        : []),
      ...(customers
        ? [
            {
              label: 'dashboard.newCustomers',
              value: customers.new,
              link: '/admin/customers',
            } as const,
          ]
        : []),
    ];
  });

  private readonly tilesOfNow = computed<readonly Tile[]>(() => {
    const { orders, stock, activeProducts, customers } = this.shown() ?? {};
    const lowStock = { link: '/admin/inventory', query: { view: 'low' } };
    return [
      ...(orders
        ? [
            {
              label: 'dashboard.pending',
              value: orders.pending,
              link: '/admin/orders',
              query: { status: 'Pending' },
            } as const,
          ]
        : []),
      ...(stock
        ? [
            { label: 'inventory.status.LowStock', value: stock.low, ...lowStock } as const,
            { label: 'inventory.status.OutOfStock', value: stock.out, ...lowStock } as const,
          ]
        : []),
      ...(typeof activeProducts === 'number'
        ? [
            {
              label: 'dashboard.products',
              value: activeProducts,
              link: '/admin/products',
            } as const,
          ]
        : []),
      ...(customers
        ? [
            {
              label: 'dashboard.customers',
              value: customers.total,
              link: '/admin/customers',
            } as const,
          ]
        : []),
    ];
  });

  protected readonly groups = computed(() =>
    (
      [
        { id: 'period', heading: 'dashboard.inPeriod', tiles: this.tilesOfPeriod() },
        { id: 'now', heading: 'dashboard.now', tiles: this.tilesOfNow() },
      ] as const
    ).filter(({ tiles }) => tiles.length > 0),
  );

  /** The longest bar belongs to the best product. */
  protected readonly topProducts = computed(() => {
    const products = this.shown()?.topProducts ?? null;
    return products?.map((sold) => ({
      ...sold,
      share: (sold.quantity / products[0].quantity) * 100,
    }));
  });
  /** Whether anything on the page depends on the period. */
  protected readonly hasPeriod = computed(() => {
    const figures = this.shown();
    return !!(figures?.sales ?? figures?.orders ?? figures?.customers ?? figures?.topProducts);
  });
}
