import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { TranslationKey } from '../../../../core/i18n/models/translation.models';
import { I18nService } from '../../../../core/i18n/services/i18n.service';
import { SalesComparison } from '../../../../core/insights/report.models';
import { SalesChart } from '../../dashboard/sales-chart/sales-chart';

interface Figure {
  readonly label: TranslationKey;
  readonly value: string;
  /** Compared with the days before, such as 0.12. Null when there is nothing to compare with. */
  readonly change?: number | null;
  /** In place of a comparison. */
  readonly note?: string;
}

/** What the store earned in a period, compared with as many days before, and every day of it as a line. */
@Component({
  selector: 'app-sales-figures',
  imports: [SalesChart],
  templateUrl: './sales-figures.html',
  styleUrl: './sales-figures.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SalesFigures {
  protected readonly i18n = inject(I18nService);
  protected readonly t = this.i18n.t;

  readonly sales = input.required<SalesComparison>();

  protected readonly figures = computed<readonly Figure[]>(() => {
    const { current, previous } = this.sales();
    return [
      {
        label: 'dashboard.revenue',
        value: this.i18n.formatPrice(current.revenue),
        change: changeOf(current.revenue, previous.revenue),
      },
      {
        label: 'dashboard.placed',
        value: this.i18n.formatNumber(current.orders),
        change: changeOf(current.orders, previous.orders),
      },
      {
        label: 'reports.average',
        value: current.averageOrder === null ? '–' : this.i18n.formatPrice(current.averageOrder),
        change: changeOf(current.averageOrder, previous.averageOrder),
      },
      {
        label: 'dashboard.refunded',
        value: this.i18n.formatPrice(current.refunded),
        note: this.t('dashboard.chart.orders', {
          count: this.i18n.formatNumber(current.refundedOrders),
        }),
      },
    ];
  });

  protected readonly hasMoney = computed(() =>
    this.sales().days.some((day) => day.paid > 0 || day.refunded > 0),
  );
}

/** Rounded like it is shown, so that no change is never an arrow. */
function changeOf(now: number | null, before: number | null): number | null {
  return now !== null && before !== null && before > 0
    ? Math.round(((now - before) / before) * 1000) / 1000
    : null;
}
