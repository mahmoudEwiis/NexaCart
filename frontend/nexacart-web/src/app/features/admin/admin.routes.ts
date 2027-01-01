import { inject } from '@angular/core';
import { CanActivateFn, Routes } from '@angular/router';
import { permissionGuard, signedInGuard } from '../../core/auth/guards/auth.guards';
import { I18nService } from '../../core/i18n/services/i18n.service';
import { ADMIN_NAVIGATION } from '../../core/navigation/admin-navigation';
import { AdminLayout } from '../../layouts/admin-layout/admin-layout';
import { brandRoutes, categoryRoutes, productRoutes } from './catalog/catalog.routes';
import { couponRoutes } from './coupons/coupons.routes';
import { customerRoutes } from './customers/customers.routes';
import { dashboardRoutes } from './dashboard/dashboard.routes';
import { employeeRoutes } from './employees/employees.routes';
import { inventoryRoutes } from './inventory/inventory.routes';
import { orderRoutes } from './orders/orders.routes';
import { reportRoutes } from './reports/reports.routes';
import { returnRoutes } from './returns/returns.routes';
import { reviewRoutes } from './reviews/reviews.routes';
import { roleRoutes } from './roles/roles.routes';
import { settingsRoutes } from './settings/settings.routes';

/** The pages of the menu, by their path. */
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
  reports: reportRoutes,
  users: employeeRoutes,
  roles: roleRoutes,
  settings: settingsRoutes,
};

/** Customers don't download the texts of these pages. */
const adminTextsGuard: CanActivateFn = async () => {
  await inject(I18nService).loadAdminTexts();
  return true;
};

export const adminRoutes: Routes = [
  {
    path: '',
    canActivate: [signedInGuard, adminTextsGuard],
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
            path: item.path,
            children: PAGES[item.path],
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
