import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { StoreCatalogService } from '../../../core/catalog/store-catalog.service';
import { I18nService } from '../../../core/i18n/services/i18n.service';
import { LoadError } from '../../../shared/components/load-error/load-error';
import { restoreScroll } from '../../../shared/routing/restore-scroll';
import { CategoryGrid } from './category-grid';

@Component({
  selector: 'app-categories',
  imports: [CategoryGrid, LoadError],
  template: `
    <h1>{{ t('store.categories') }}</h1>
    @if (categories.error(); as error) {
      <app-load-error [error]="error" (retry)="categories.reload()" />
    } @else if (categories.hasValue()) {
      @if (categories.value().length > 0) {
        <app-category-grid [categories]="categories.value()" [detailed]="true" />
      } @else {
        <p>{{ t('list.noCategories') }}</p>
      }
    }
  `,
  styleUrl: '../../../shared/styles/page.scss',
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
