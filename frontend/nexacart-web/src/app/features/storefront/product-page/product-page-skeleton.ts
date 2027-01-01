import { ChangeDetectionStrategy, Component, afterNextRender, inject, signal } from '@angular/core';
import { Skeleton } from 'primeng/skeleton';
import { I18nService } from '../../../core/i18n/services/i18n.service';

/** Takes the place of a product that is still loading. */
@Component({
  selector: 'app-product-page-skeleton',
  imports: [Skeleton],
  templateUrl: './product-page-skeleton.html',
  styleUrls: ['./columns.scss', './product-page-skeleton.scss'],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ProductPageSkeleton {
  protected readonly t = inject(I18nService).t;

  /** Screen readers only read text that changes after it is there. */
  protected readonly announced = signal(false);

  constructor() {
    afterNextRender(() => this.announced.set(true));
  }
}
