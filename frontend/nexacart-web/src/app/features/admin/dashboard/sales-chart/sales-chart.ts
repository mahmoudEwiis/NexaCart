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

/** The revenue of every day as bars, and the same numbers as a table. */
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

  private readonly scale = computed(() => scaleOf(this.days().map((day) => day.revenue)));
  protected readonly ticks = computed(() =>
    this.scale().ticks.map((value) => ({ value, position: this.positionOf(value) })),
  );
  protected readonly bars = computed(() =>
    this.days().map((day) => ({
      day,
      start: this.positionOf(Math.min(0, day.revenue)),
      size: Math.abs(this.positionOf(day.revenue) - this.positionOf(0)),
    })),
  );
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
