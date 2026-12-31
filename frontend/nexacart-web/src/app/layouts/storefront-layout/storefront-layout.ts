import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { RouterLink, RouterOutlet } from '@angular/router';
import { Badge } from 'primeng/badge';
import { SessionService } from '../../core/auth/services/session.service';
import { CartService } from '../../core/cart/cart.service';
import { I18nService } from '../../core/i18n/services/i18n.service';
import { WishlistService } from '../../core/wishlist/wishlist.service';
import { AccountMenu } from '../../shared/components/account-menu/account-menu';
import { Brand } from '../../shared/components/brand/brand';
import { CartChanges } from '../../shared/components/cart-changes/cart-changes';
import { EmailReminder } from '../../shared/components/email-reminder/email-reminder';
import { LanguageSwitch } from '../../shared/components/language-switch/language-switch';
import { NavDrawer } from '../../shared/components/nav-drawer/nav-drawer';
import { NotificationBell } from '../../shared/components/notification-bell/notification-bell';
import { SearchBox } from '../../shared/components/search-box/search-box';
import { CountPipe } from '../../shared/pipes/count.pipe';
import { BottomBar } from './bottom-bar/bottom-bar';
import { CategoryMenu } from './category-menu/category-menu';
import { StoreFooter } from './store-footer/store-footer';
import { STORE_LINKS, StoreLink, StoreNavigation } from './store-navigation';
import { TopBar } from './top-bar/top-bar';

@Component({
  selector: 'app-storefront-layout',
  imports: [
    RouterLink,
    RouterOutlet,
    AccountMenu,
    Badge,
    BottomBar,
    Brand,
    CartChanges,
    CategoryMenu,
    CountPipe,
    EmailReminder,
    LanguageSwitch,
    NavDrawer,
    NotificationBell,
    SearchBox,
    StoreFooter,
    TopBar,
  ],
  templateUrl: './storefront-layout.html',
  styleUrl: './storefront-layout.scss',
  providers: [StoreNavigation],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class StorefrontLayout {
  protected readonly i18n = inject(I18nService);
  protected readonly t = this.i18n.t;
  protected readonly user = inject(SessionService).user;
  protected readonly cartCount = inject(CartService).itemCount;
  protected readonly wishlistCount = inject(WishlistService).count;
  protected readonly navigation = inject(StoreNavigation);

  protected readonly headerLinks: readonly StoreLink[] = [STORE_LINKS.products, STORE_LINKS.offers];
  protected readonly drawerLinks: readonly StoreLink[] = [
    STORE_LINKS.home,
    STORE_LINKS.products,
    STORE_LINKS.offers,
    STORE_LINKS.categories,
  ];
}
