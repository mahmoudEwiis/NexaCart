import { ChangeDetectionStrategy, Component, afterNextRender, inject, signal } from '@angular/core';
import { Skeleton } from 'primeng/skeleton';
import { I18nService } from '../../../core/i18n/services/i18n.service';

/** Takes the place of categories that are still loading. */
@Component({
  selector: 'app-category-grid-skeleton',
  imports: [Skeleton],
  templateUrl: './category-grid-skeleton.html',
  styleUrls: ['./detailed-grid.scss', './category-grid-skeleton.scss'],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class CategoryGridSkeleton {
  protected readonly t = inject(I18nService).t;
  protected readonly places = [0, 1, 2, 3, 4, 5];

  /** Screen readers only read text that changes after it is there. */
  protected readonly announced = signal(false);

  constructor() {
    afterNextRender(() => this.announced.set(true));
  }
}
