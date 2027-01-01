import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { StoreCatalogService } from '../../../core/catalog/store-catalog.service';
import { I18nService } from '../../../core/i18n/services/i18n.service';
import { EmptyState } from '../../../shared/components/empty-state/empty-state';
import { LoadError } from '../../../shared/components/load-error/load-error';
import { restoreScroll } from '../../../shared/routing/restore-scroll';
import { CategoryGrid } from './category-grid';
import { CategoryGridSkeleton } from './category-grid-skeleton';

/** The main categories, each with what is below it. */
@Component({
  selector: 'app-categories',
  imports: [CategoryGrid, CategoryGridSkeleton, EmptyState, LoadError],
  templateUrl: './categories.html',
  styleUrls: ['../../../shared/styles/page.scss', './categories.scss'],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Categories {
  private readonly catalog = inject(StoreCatalogService);
  protected readonly t = inject(I18nService).t;

  protected readonly categories = rxResource({ stream: () => this.catalog.categories() });

  constructor() {
    restoreScroll(() => this.categories.hasValue());
  }
}
