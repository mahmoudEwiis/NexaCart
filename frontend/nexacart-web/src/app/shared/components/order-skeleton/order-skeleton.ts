import { ChangeDetectionStrategy, Component, afterNextRender, inject, signal } from '@angular/core';
import { Skeleton } from 'primeng/skeleton';
import { I18nService } from '../../../core/i18n/services/i18n.service';

/** Takes the place of the cart and the checkout while they are loading. */
@Component({
  selector: 'app-order-skeleton',
  imports: [Skeleton],
  templateUrl: './order-skeleton.html',
  styleUrls: ['../../styles/with-summary.scss', './order-skeleton.scss'],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class OrderSkeleton {
  protected readonly t = inject(I18nService).t;

  /** Screen readers only read text that changes after it is there. */
  protected readonly announced = signal(false);

  constructor() {
    afterNextRender(() => this.announced.set(true));
  }
}
