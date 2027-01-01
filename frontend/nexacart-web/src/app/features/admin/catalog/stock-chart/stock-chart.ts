import {
  ChangeDetectionStrategy,
  Component,
  computed,
  inject,
  input,
  linkedSignal,
} from '@angular/core';
import { I18nService } from '../../../../core/i18n/services/i18n.service';
import { scaleOf } from '../../dashboard/sales-chart/scale';
import { StockLevel } from './stock-days';

/** What was on hand at the end of every day as steps, and the same numbers as a table. */
@Component({
  selector: 'app-stock-chart',
  templateUrl: './stock-chart.html',
  styleUrls: [
    '../../../../shared/styles/table.scss',
    '../../dashboard/sales-chart/sales-chart.scss',
    './stock-chart.scss',
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class StockChart {
  protected readonly i18n = inject(I18nService);
  protected readonly t = this.i18n.t;

  /** Every day, the oldest first. */
  readonly days = input.required<readonly StockLevel[]>();

  private readonly scale = computed(() =>
    scaleOf(
      this.days().map((day) => day.onHand),
      1,
    ),
  );
  protected readonly ticks = computed(() =>
    this.scale().ticks.map((value) => ({ value, position: this.positionOf(value) })),
  );
  protected readonly points = computed(() =>
    this.days().map((day) => ({
      day,
      y: this.positionOf(day.onHand),
      net: Math.sign(day.added - day.removed),
    })),
  );
  /** In the box of 100 by 100 that the picture is stretched from. It counts from above. */
  protected readonly line = computed(() => {
    const width = 100 / this.points().length;
    return this.points()
      .map(({ y }, index) => `${index * width},${100 - y} ${(index + 1) * width},${100 - y}`)
      .join(' ');
  });
  protected readonly area = computed(() => `0,100 ${this.line()} 100,100`);
  /** The day that is pointed at. Without one, it is today. */
  protected readonly shown = linkedSignal<readonly StockLevel[], StockLevel | null>({
    source: this.days,
    computation: () => null,
  });
  protected readonly today = computed(() => this.days()[this.days().length - 1]);

  /** In percent of the height, from below. */
  private positionOf(value: number): number {
    return (value / this.scale().high) * 100;
  }
}
