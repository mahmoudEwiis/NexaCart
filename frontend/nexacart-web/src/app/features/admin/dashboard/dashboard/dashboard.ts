import { NgTemplateOutlet } from '@angular/common';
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
import { TranslationKey } from '../../../../core/i18n/models/translation.models';
import { I18nService } from '../../../../core/i18n/services/i18n.service';
import { DashboardFigures, PERIODS } from '../../../../core/insights/dashboard.models';
import { DashboardService } from '../../../../core/insights/dashboard.service';
import { LoadError } from '../../../../shared/components/load-error/load-error';
import { OrderTable } from '../../orders/order-table/order-table';
import { SalesChart } from '../sales-chart/sales-chart';
import { PageSkeleton } from '../../../../shared/components/page-skeleton/page-skeleton';

interface Tile {
  readonly label: TranslationKey;
  readonly value: number;
  readonly icon: string;
  readonly tone: 'brand' | 'accent' | 'success' | 'warning';
  /** The page with what was counted. */
  readonly link: string;
  readonly query?: Params;
}

/** How the store is doing. Employees only see what belongs to their work. The period is in the address. */
@Component({
  selector: 'app-dashboard',
  imports: [NgTemplateOutlet, RouterLink, LoadError, OrderTable, SalesChart, PageSkeleton],
  templateUrl: './dashboard.html',
  styleUrls: ['../../../../shared/styles/page.scss', './dashboard.scss'],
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

  protected readonly tilesOfPeriod = computed<readonly Tile[]>(() => {
    const figures = this.shown();
    if (!figures) {
      return [];
    }
    const { orders, customers, from, to } = figures;
    return [
      ...(orders
        ? [
            {
              label: 'dashboard.placed',
              value: orders.placed,
              icon: 'pi-receipt',
              tone: 'accent',
              link: '/admin/orders',
              query: { from, to },
            } as const,
          ]
        : []),
      ...(customers
        ? [
            {
              label: 'dashboard.newCustomers',
              value: customers.new,
              icon: 'pi-users',
              tone: 'success',
              link: '/admin/customers',
            } as const,
          ]
        : []),
    ];
  });

  protected readonly tilesOfNow = computed<readonly Tile[]>(() => {
    const { orders, stock, activeProducts, customers } = this.shown() ?? {};
    const lowStock = { tone: 'accent', link: '/admin/inventory', query: { view: 'low' } } as const;
    return [
      ...(orders
        ? [
            {
              label: 'dashboard.pending',
              value: orders.pending,
              icon: 'pi-clock',
              tone: 'warning',
              link: '/admin/orders',
              query: { status: 'Pending' },
            } as const,
          ]
        : []),
      ...(stock
        ? [
            {
              label: 'inventory.status.LowStock',
              value: stock.low,
              icon: 'pi-exclamation-triangle',
              ...lowStock,
            } as const,
            {
              label: 'inventory.status.OutOfStock',
              value: stock.out,
              icon: 'pi-ban',
              ...lowStock,
            } as const,
          ]
        : []),
      ...(typeof activeProducts === 'number'
        ? [
            {
              label: 'dashboard.products',
              value: activeProducts,
              icon: 'pi-box',
              tone: 'brand',
              link: '/admin/products',
            } as const,
          ]
        : []),
      ...(customers
        ? [
            {
              label: 'dashboard.customers',
              value: customers.total,
              icon: 'pi-users',
              tone: 'success',
              link: '/admin/customers',
            } as const,
          ]
        : []),
    ];
  });

  /** How much more the store earned than in the days before, or less. Unknown when that was nothing. */
  protected readonly change = computed(() => {
    const sales = this.shown()?.sales;
    return sales && sales.previousRevenue > 0
      ? (sales.revenue - sales.previousRevenue) / sales.previousRevenue
      : null;
  });

  /** What became of the orders of the period. Each bar is their share of all orders. */
  protected readonly outcomes = computed(() => {
    const { orders, from, to } = this.shown() ?? {};
    if (!orders) {
      return null;
    }
    const { placed, completed, cancelled, returned } = orders;
    const outcome = (label: TranslationKey, value: number, tone: string, status?: string) => ({
      label,
      value,
      tone,
      share: placed > 0 ? (value / placed) * 100 : 0,
      query: status ? { status, from, to } : null,
    });
    return [
      outcome('order.status.Delivered', completed, 'delivered', 'Delivered'),
      outcome('dashboard.open', placed - completed - cancelled - returned, 'open'),
      outcome('order.status.Cancelled', cancelled, 'cancelled', 'Cancelled'),
      outcome('order.status.Returned', returned, 'returned', 'Returned'),
    ];
  });

  /** The longest bar belongs to the best product. */
  protected readonly topProducts = computed(() => {
    const products = this.shown()?.topProducts ?? null;
    return products?.map((sold) => ({
      ...sold,
      share: (sold.quantity / products[0].quantity) * 100,
    }));
  });
  /** Templates don't know the type of what they are given. */
  protected asTiles(tiles: unknown): readonly Tile[] {
    return tiles as readonly Tile[];
  }

  /** Whether anything on the page depends on the period. */
  protected readonly hasPeriod = computed(() => {
    const figures = this.shown();
    return !!(figures?.sales ?? figures?.orders ?? figures?.customers ?? figures?.topProducts);
  });
}
