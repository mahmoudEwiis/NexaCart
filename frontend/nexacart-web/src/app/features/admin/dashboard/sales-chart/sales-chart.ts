import {
  ChangeDetectionStrategy,
  Component,
  computed,
  inject,
  input,
  linkedSignal,
} from '@angular/core';
import { I18nService } from '../../../../core/i18n/services/i18n.service';
import { DailySales } from '../../../../core/insights/dashboard.models';
import { scaleOf } from './scale';

/** The revenue of every day as a line, and the same numbers as a table. */
@Component({
  selector: 'app-sales-chart',
  templateUrl: './sales-chart.html',
  styleUrls: ['../../../../shared/styles/table.scss', './sales-chart.scss'],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SalesChart {
  protected readonly i18n = inject(I18nService);
  protected readonly t = this.i18n.t;

  /** Every day, the oldest first. */
  readonly days = input.required<readonly DailySales[]>();
  /** Not where the page has such a table anyway. */
  readonly withTable = input(true);

  private readonly scale = computed(() => scaleOf(this.days().map((day) => day.revenue)));
  protected readonly ticks = computed(() =>
    this.scale().ticks.map((value) => ({ value, position: this.positionOf(value) })),
  );
  protected readonly points = computed(() =>
    this.days().map((day, index, days) => ({
      day,
      // In the middle of its part of the width.
      x: ((index + 0.5) / days.length) * 100,
      y: this.positionOf(day.revenue),
    })),
  );
  /** In the box of 100 by 100 that the picture is stretched from. It counts from above. */
  protected readonly line = computed(() =>
    this.points()
      .map(({ x, y }) => `${x},${100 - y}`)
      .join(' '),
  );
  /** Between the line and zero. */
  protected readonly area = computed(() => {
    const points = this.points();
    const zero = 100 - this.positionOf(0);
    return `${points[0].x},${zero} ${this.line()} ${points[points.length - 1].x},${zero}`;
  });
  /** The day that is pointed at. */
  protected readonly shown = linkedSignal<readonly DailySales[], DailySales | null>({
    source: this.days,
    computation: () => null,
  });

  /** In percent of the height, from below. */
  private positionOf(value: number): number {
    const { low, high } = this.scale();
    return ((value - low) / (high - low)) * 100;
  }
}
