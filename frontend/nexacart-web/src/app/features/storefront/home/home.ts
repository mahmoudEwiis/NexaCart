import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { forkJoin } from 'rxjs';
import { StoreCatalogService } from '../../../core/catalog/store-catalog.service';
import { I18nService } from '../../../core/i18n/services/i18n.service';
import { LoadError } from '../../../shared/components/load-error/load-error';
import { ProductGrid } from '../../../shared/components/product-grid/product-grid';
import { restoreScroll } from '../../../shared/routing/restore-scroll';
import { CategoryGrid } from '../categories/category-grid';

const PRODUCTS_PER_SECTION = 8;

@Component({
  selector: 'app-home',
  imports: [RouterLink, CategoryGrid, LoadError, ProductGrid],
  templateUrl: './home.html',
  styleUrl: './home.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Home {
  private readonly catalog = inject(StoreCatalogService);
  protected readonly t = inject(I18nService).t;

  protected readonly content = rxResource({
    stream: () =>
      forkJoin({
        categories: this.catalog.categories(),
        newest: this.catalog.find({ pageSize: PRODUCTS_PER_SECTION }),
        offers: this.catalog.find({ onSale: true, pageSize: PRODUCTS_PER_SECTION }),
      }),
  });

  constructor() {
    restoreScroll(() => this.content.hasValue());
  }
}
