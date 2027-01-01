import { Permission } from '../auth/models/auth.models';
import { TranslationKey } from '../i18n/models/translation.models';
import { NavItem } from './nav-item';

/** Pages where something can wait for the staff. */
export type AdminQueue = 'inventory' | 'orders' | 'returns' | 'reviews';

export interface AdminNavItem extends NavItem {
  /** One of these is enough to open the page. */
  readonly permissions: readonly Permission[];
  /** Shows how many wait on this page. */
  readonly queue?: AdminQueue;
}

export interface AdminNavGroup {
  readonly heading: TranslationKey | null;
  readonly items: readonly AdminNavItem[];
}

/** The pages of the admin area, relative to /admin. The menu and the guards both use this list. */
export const ADMIN_NAVIGATION: readonly AdminNavGroup[] = [
  {
    heading: null,
    items: [
      {
        path: 'dashboard',
        label: 'admin.dashboard',
        icon: 'pi-chart-bar',
        permissions: ['dashboard.read'],
      },
    ],
  },
  {
    heading: 'admin.group.catalog',
    items: [
      { path: 'products', label: 'admin.products', icon: 'pi-box', permissions: ['products.read'] },
      {
        path: 'categories',
        label: 'admin.categories',
        icon: 'pi-th-large',
        permissions: ['categories.manage'],
      },
      { path: 'brands', label: 'admin.brands', icon: 'pi-tag', permissions: ['brands.manage'] },
      {
        path: 'inventory',
        label: 'admin.inventory',
        icon: 'pi-warehouse',
        permissions: ['inventory.read'],
        queue: 'inventory',
      },
    ],
  },
  {
    heading: 'admin.group.sales',
    items: [
      {
        path: 'orders',
        label: 'admin.orders',
        icon: 'pi-receipt',
        permissions: ['orders.read'],
        queue: 'orders',
      },
      {
        path: 'returns',
        label: 'admin.returns',
        icon: 'pi-replay',
        permissions: ['returns.manage'],
        queue: 'returns',
      },
      {
        path: 'customers',
        label: 'admin.customers',
        icon: 'pi-users',
        permissions: ['customers.read'],
      },
      {
        path: 'coupons',
        label: 'admin.coupons',
        icon: 'pi-ticket',
        permissions: ['coupons.manage'],
      },
      {
        path: 'reviews',
        label: 'admin.reviews',
        icon: 'pi-star',
        permissions: ['reviews.manage'],
        queue: 'reviews',
      },
    ],
  },
  {
    heading: 'admin.group.management',
    items: [
      {
        path: 'reports',
        label: 'admin.reports',
        icon: 'pi-file',
        permissions: ['reports.sales', 'reports.products', 'reports.inventory'],
      },
      { path: 'users', label: 'admin.employees', icon: 'pi-id-card', permissions: ['users.read'] },
      { path: 'roles', label: 'admin.roles', icon: 'pi-shield', permissions: ['roles.manage'] },
      {
        path: 'settings',
        label: 'admin.settings',
        icon: 'pi-cog',
        permissions: ['settings.manage'],
      },
    ],
  },
];
