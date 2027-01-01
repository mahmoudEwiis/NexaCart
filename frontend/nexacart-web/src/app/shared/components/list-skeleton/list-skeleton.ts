import { ChangeDetectionStrategy, Component, afterNextRender, inject, signal } from '@angular/core';
import { Skeleton } from 'primeng/skeleton';
import { I18nService } from '../../../core/i18n/services/i18n.service';

/** Takes the place of a list of cards while it is loading. */
@Component({
  selector: 'app-list-skeleton',
  imports: [Skeleton],
  templateUrl: './list-skeleton.html',
  styleUrl: './list-skeleton.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ListSkeleton {
  protected readonly t = inject(I18nService).t;

  /** Screen readers only read text that changes after it is there. */
  protected readonly announced = signal(false);

  constructor() {
    afterNextRender(() => this.announced.set(true));
  }
}
