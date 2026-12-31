import { Routes } from '@angular/router';
import { permissionGuard, signedInGuard } from '../../core/auth/guards/auth.guards';
import { ADMIN_NAVIGATION } from '../../core/navigation/admin-navigation';
import { AdminLayout } from '../../layouts/admin-layout/admin-layout';
import { comingSoon } from '../../shared/pages/coming-soon/coming-soon.routes';
import { brandRoutes, categoryRoutes, productRoutes } from './catalog/catalog.routes';
import { couponRoutes } from './coupons/coupons.routes';
import { customerRoutes } from './customers/customers.routes';
import { dashboardRoutes } from './dashboard/dashboard.routes';
import { employeeRoutes } from './employees/employees.routes';
import { inventoryRoutes } from './inventory/inventory.routes';
import { orderRoutes } from './orders/orders.routes';
import { returnRoutes } from './returns/returns.routes';
import { reviewRoutes } from './reviews/reviews.routes';
import { roleRoutes } from './roles/roles.routes';
import { settingsRoutes } from './settings/settings.routes';

/** The pages that are built, by their path in the menu. */
const PAGES: Readonly<Record<string, Routes>> = {
  dashboard: dashboardRoutes,
  products: productRoutes,
  categories: categoryRoutes,
  brands: brandRoutes,
  inventory: inventoryRoutes,
  orders: orderRoutes,
  returns: returnRoutes,
  customers: customerRoutes,
  coupons: couponRoutes,
  reviews: reviewRoutes,
  users: employeeRoutes,
  roles: roleRoutes,
  settings: settingsRoutes,
};

export const adminRoutes: Routes = [
  {
    path: '',
    canActivate: [signedInGuard],
    runGuardsAndResolvers: 'always',
    children: [
      {
        // Without the menus, for the printer.
        path: 'orders/:id/invoice',
        title: 'invoice.title',
        canActivate: [permissionGuard('orders.read')],
        data: { forEmployees: true },
        loadComponent: () => import('../invoice/invoice').then((m) => m.Invoice),
      },
      {
        path: '',
        component: AdminLayout,
        canActivate: [permissionGuard('dashboard.read')],
        children: [
          { path: '', pathMatch: 'full', redirectTo: 'dashboard' },
          ...ADMIN_NAVIGATION.flatMap((group) => group.items).map((item) => ({
            ...(item.path in PAGES
              ? { path: item.path, children: PAGES[item.path] }
              : comingSoon(item.path, item.label)),
            canActivate: [permissionGuard(...item.permissions)],
          })),
          {
            path: '**',
            title: 'notFound.title',
            loadComponent: () =>
              import('../../shared/pages/not-found/not-found').then((m) => m.NotFound),
          },
        ],
      },
    ],
  },
];
