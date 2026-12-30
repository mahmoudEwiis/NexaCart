import { NgTemplateOutlet } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { TranslationKey } from '../../core/i18n/models/translation.models';
import { I18nService } from '../../core/i18n/services/i18n.service';
import { NavItem } from '../../core/navigation/nav-item';
import { Brand } from '../../shared/components/brand/brand';
import { LanguageSwitch } from '../../shared/components/language-switch/language-switch';
import { NavDrawer } from '../../shared/components/nav-drawer/nav-drawer';
import { ApiStatus } from './api-status/api-status';

interface NavGroup {
  readonly heading: TranslationKey | null;
  readonly items: readonly NavItem[];
}

@Component({
  selector: 'app-admin-layout',
  imports: [
    NgTemplateOutlet,
    RouterLink,
    RouterLinkActive,
    RouterOutlet,
    ApiStatus,
    Brand,
    LanguageSwitch,
    NavDrawer,
  ],
  templateUrl: './admin-layout.html',
  styleUrl: './admin-layout.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AdminLayout {
  protected readonly t = inject(I18nService).t;

  protected readonly groups: readonly NavGroup[] = [
    {
      heading: null,
      items: [{ path: '/admin/dashboard', label: 'admin.dashboard', icon: 'pi-chart-bar' }],
    },
    {
      heading: 'admin.group.catalog',
      items: [
        { path: '/admin/products', label: 'admin.products', icon: 'pi-box' },
        { path: '/admin/categories', label: 'admin.categories', icon: 'pi-th-large' },
        { path: '/admin/brands', label: 'admin.brands', icon: 'pi-tag' },
        { path: '/admin/inventory', label: 'admin.inventory', icon: 'pi-warehouse' },
      ],
    },
    {
      heading: 'admin.group.sales',
      items: [
        { path: '/admin/orders', label: 'admin.orders', icon: 'pi-receipt' },
        { path: '/admin/customers', label: 'admin.customers', icon: 'pi-users' },
        { path: '/admin/coupons', label: 'admin.coupons', icon: 'pi-ticket' },
        { path: '/admin/reviews', label: 'admin.reviews', icon: 'pi-star' },
      ],
    },
    {
      heading: 'admin.group.management',
      items: [
        { path: '/admin/reports', label: 'admin.reports', icon: 'pi-file' },
        { path: '/admin/users', label: 'admin.employees', icon: 'pi-id-card' },
        { path: '/admin/roles', label: 'admin.roles', icon: 'pi-shield' },
        { path: '/admin/settings', label: 'admin.settings', icon: 'pi-cog' },
      ],
    },
  ];
}
