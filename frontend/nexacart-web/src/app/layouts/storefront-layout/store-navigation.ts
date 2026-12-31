import { Injectable, computed, inject, signal } from '@angular/core';
import { rxResource, toSignal } from '@angular/core/rxjs-interop';
import { NavigationEnd, Router } from '@angular/router';
import { filter, map } from 'rxjs';
import { StoreCatalogService } from '../../core/catalog/store-catalog.service';
import { TranslationKey } from '../../core/i18n/models/translation.models';

export type StoreSection =
  'home' | 'categories' | 'products' | 'offers' | 'cart' | 'wishlist' | 'orders';

export interface StoreLink {
  readonly section: StoreSection;
  readonly path: string;
  readonly query?: Readonly<Record<string, unknown>>;
  readonly label: TranslationKey;
  readonly icon: string;
}

/** The pages that the menus of the store lead to. */
export const STORE_LINKS = {
  home: { section: 'home', path: '/', label: 'store.home', icon: 'pi-home' },
  categories: {
    section: 'categories',
    path: '/categories',
    label: 'store.categories',
    icon: 'pi-th-large',
  },
  products: { section: 'products', path: '/products', label: 'store.products', icon: 'pi-box' },
  offers: {
    section: 'offers',
    path: '/products',
    query: { onSale: true },
    label: 'home.offers',
    icon: 'pi-tags',
  },
  cart: { section: 'cart', path: '/cart', label: 'store.cart', icon: 'pi-shopping-cart' },
  wishlist: {
    section: 'wishlist',
    path: '/account/wishlist',
    label: 'store.wishlist',
    icon: 'pi-heart',
  },
  orders: {
    section: 'orders',
    path: '/account/orders',
    label: 'account.orders',
    icon: 'pi-receipt',
  },
} as const satisfies Record<StoreSection, StoreLink>;

/** What the menus of the store share. */
@Injectable()
export class StoreNavigation {
  private readonly router = inject(Router);
  private readonly catalog = inject(StoreCatalogService);

  private readonly url = toSignal(
    this.router.events.pipe(
      filter((event) => event instanceof NavigationEnd),
      map(() => this.router.url),
    ),
    { initialValue: this.router.url },
  );

  /** Where the visitor is. The offers are the list of products with a filter. */
  readonly section = computed<StoreSection | null>(() => {
    const { root, queryParams } = this.router.parseUrl(this.url());
    const path = root.children['primary']?.segments.map((segment) => segment.path) ?? [];
    switch (path[0]) {
      case undefined:
        return 'home';
      case 'products':
        return path.length === 1 && queryParams['onSale'] === 'true' ? 'offers' : 'products';
      case 'categories':
      case 'cart':
        return path[0];
      case 'account':
        return path[1] === 'wishlist' || path[1] === 'orders' ? path[1] : null;
      default:
        return null;
    }
  });

  private readonly wanted = signal(false);

  /** Nothing before a menu asks for it. */
  readonly categories = rxResource({
    params: () => this.wanted() || undefined,
    stream: () => this.catalog.categories(),
  });

  loadCategories(): void {
    this.wanted.set(true);
    if (this.categories.error()) {
      this.categories.reload();
    }
  }
}
