import {
  ChangeDetectionStrategy,
  Component,
  afterNextRender,
  computed,
  inject,
  input,
  signal,
} from '@angular/core';
import { Skeleton } from 'primeng/skeleton';
import { I18nService } from '../../../core/i18n/services/i18n.service';

/** Takes the place of products that are still loading. */
@Component({
  selector: 'app-product-grid-skeleton',
  imports: [Skeleton],
  templateUrl: './product-grid-skeleton.html',
  styleUrls: ['../product-grid/grid.scss', './product-grid-skeleton.scss'],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ProductGridSkeleton {
  protected readonly t = inject(I18nService).t;

  readonly count = input(8);
  protected readonly places = computed(() => Array.from({ length: this.count() }, (_, i) => i));

  /** Screen readers only read text that changes after it is there. */
  protected readonly announced = signal(false);

  constructor() {
    afterNextRender(() => this.announced.set(true));
  }
}
