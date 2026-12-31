import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { RouterLink } from '@angular/router';
import { Badge } from 'primeng/badge';
import { CartService } from '../../../core/cart/cart.service';
import { I18nService } from '../../../core/i18n/services/i18n.service';
import { WishlistService } from '../../../core/wishlist/wishlist.service';
import { AccountMenu } from '../../../shared/components/account-menu/account-menu';
import { CountPipe } from '../../../shared/pipes/count.pipe';
import { STORE_LINKS, StoreLink, StoreNavigation } from '../store-navigation';

/** The main places of the store, within reach of the thumb on phones. */
@Component({
  selector: 'app-bottom-bar',
  imports: [AccountMenu, Badge, CountPipe, RouterLink],
  templateUrl: './bottom-bar.html',
  styleUrl: './bottom-bar.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class BottomBar {
  private readonly cartCount = inject(CartService).itemCount;
  private readonly wishlistCount = inject(WishlistService).count;
  protected readonly t = inject(I18nService).t;
  protected readonly section = inject(StoreNavigation).section;

  protected readonly links = computed(() => {
    const cart = this.cartCount();
    const wishlist = this.wishlistCount();
    const links: readonly (StoreLink & { count?: number; name?: string })[] = [
      STORE_LINKS.home,
      STORE_LINKS.categories,
      {
        ...STORE_LINKS.cart,
        label: 'store.cart.short',
        count: cart,
        name: cart ? this.t('cart.withCount', { count: cart }) : this.t('store.cart'),
      },
      {
        ...STORE_LINKS.wishlist,
        count: wishlist,
        name: wishlist
          ? this.t('wishlist.withCount', { count: wishlist })
          : this.t('store.wishlist'),
      },
    ];
    return links;
  });
}
