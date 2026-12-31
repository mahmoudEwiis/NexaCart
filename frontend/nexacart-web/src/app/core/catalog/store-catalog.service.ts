import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { PagedResult } from '../api/models/api.models';
import { ApiService } from '../api/services/api.service';
import {
  ProductSort,
  StoreBrand,
  StoreCategory,
  StoreProduct,
  StoreProductSummary,
  StoreQuery,
} from './store.models';

const SORTS: Readonly<Record<ProductSort, string>> = {
  newest: 'Newest',
  'best-selling': 'BestSelling',
  'price-asc': 'PriceAsc',
  'price-desc': 'PriceDesc',
};

/** What everybody can see of the catalog, without signing in. */
@Injectable({ providedIn: 'root' })
export class StoreCatalogService {
  private readonly api = inject(ApiService);

  /** The main categories, in display order. */
  categories(): Observable<readonly StoreCategory[]> {
    return this.api.get(['categories']);
  }

  /** By name. */
  brands(): Observable<readonly StoreBrand[]> {
    return this.api.get(['brands']);
  }

  find({ sort = 'newest', ...query }: StoreQuery): Observable<PagedResult<StoreProductSummary>> {
    return this.api.get(['products'], { ...query, sort: SORTS[sort] });
  }

  get(slug: string): Observable<StoreProduct> {
    return this.api.get(['products', 'slug', slug]);
  }

  /** A few products from the same categories. */
  related(id: number): Observable<readonly StoreProductSummary[]> {
    return this.api.get(['products', id, 'related']);
  }
}

/** From the main category down to the one with this address, or nothing when customers can't see it. */
export function pathTo(
  categories: readonly StoreCategory[],
  slug: string,
): readonly StoreCategory[] {
  for (const category of categories) {
    if (category.slug === slug) {
      return [category];
    }
    const below = pathTo(category.children, slug);
    if (below.length > 0) {
      return [category, ...below];
    }
  }
  return [];
}
