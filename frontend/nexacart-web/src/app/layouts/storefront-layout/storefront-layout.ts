import { NgTemplateOutlet } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { I18nService } from '../../core/i18n/services/i18n.service';
import { NavItem } from '../../core/navigation/nav-item';
import { AccountMenu } from '../../shared/components/account-menu/account-menu';
import { Brand } from '../../shared/components/brand/brand';
import { EmailReminder } from '../../shared/components/email-reminder/email-reminder';
import { LanguageSwitch } from '../../shared/components/language-switch/language-switch';
import { NavDrawer } from '../../shared/components/nav-drawer/nav-drawer';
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
    EmailReminder,
    LanguageSwitch,
    NavDrawer,
    SearchBox,
  ],
  templateUrl: './storefront-layout.html',
  styleUrl: './storefront-layout.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class StorefrontLayout {
  protected readonly t = inject(I18nService).t;
  protected readonly year = new Date().getFullYear();

  protected readonly links: readonly NavItem[] = [
    { path: '/', label: 'store.home', icon: 'pi-home' },
    { path: '/products', label: 'store.products', icon: 'pi-box' },
    { path: '/categories', label: 'store.categories', icon: 'pi-th-large' },
  ];

  protected readonly actions: readonly NavItem[] = [
    { path: '/account/wishlist', label: 'store.wishlist', icon: 'pi-heart' },
    { path: '/cart', label: 'store.cart', icon: 'pi-shopping-cart' },
  ];
}
