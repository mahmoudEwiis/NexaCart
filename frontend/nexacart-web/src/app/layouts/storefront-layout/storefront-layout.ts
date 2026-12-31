import { NgTemplateOutlet } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { SessionService } from '../../core/auth/services/session.service';
import { CartService } from '../../core/cart/cart.service';
import { I18nService } from '../../core/i18n/services/i18n.service';
import { NavItem } from '../../core/navigation/nav-item';
import { AccountMenu } from '../../shared/components/account-menu/account-menu';
import { Brand } from '../../shared/components/brand/brand';
import { CartChanges } from '../../shared/components/cart-changes/cart-changes';
import { EmailReminder } from '../../shared/components/email-reminder/email-reminder';
import { LanguageSwitch } from '../../shared/components/language-switch/language-switch';
import { NavDrawer } from '../../shared/components/nav-drawer/nav-drawer';
import { NotificationBell } from '../../shared/components/notification-bell/notification-bell';
import { SearchBox } from '../../shared/components/search-box/search-box';

@Component({
  selector: 'app-storefront-layout',
  imports: [
    NgTemplateOutlet,
    RouterLink,
    RouterLinkActive,
    RouterOutlet,
    AccountMenu,
    Brand,
    CartChanges,
    EmailReminder,
    LanguageSwitch,
    NavDrawer,
    NotificationBell,
    SearchBox,
  ],
  templateUrl: './storefront-layout.html',
  styleUrl: './storefront-layout.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class StorefrontLayout {
  protected readonly t = inject(I18nService).t;
  protected readonly user = inject(SessionService).user;
  protected readonly cartCount = inject(CartService).itemCount;
  protected readonly year = new Date().getFullYear();

  protected readonly links: readonly NavItem[] = [
    { path: '/', label: 'store.home', icon: 'pi-home' },
    { path: '/products', label: 'store.products', icon: 'pi-box' },
    { path: '/categories', label: 'store.categories', icon: 'pi-th-large' },
  ];
}
