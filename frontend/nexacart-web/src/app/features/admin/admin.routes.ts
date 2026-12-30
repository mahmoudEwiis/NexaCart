import { Routes } from '@angular/router';
import { AdminLayout } from '../../layouts/admin-layout/admin-layout';
import { comingSoon } from '../../shared/pages/coming-soon/coming-soon.routes';

export const adminRoutes: Routes = [
  {
    path: '',
    component: AdminLayout,
    children: [
      { path: '', pathMatch: 'full', redirectTo: 'dashboard' },
      comingSoon('dashboard', 'admin.dashboard'),
      comingSoon('products', 'admin.products'),
      comingSoon('categories', 'admin.categories'),
      comingSoon('brands', 'admin.brands'),
      comingSoon('inventory', 'admin.inventory'),
      comingSoon('orders', 'admin.orders'),
      comingSoon('customers', 'admin.customers'),
      comingSoon('coupons', 'admin.coupons'),
      comingSoon('reviews', 'admin.reviews'),
      comingSoon('reports', 'admin.reports'),
      comingSoon('users', 'admin.employees'),
      comingSoon('roles', 'admin.roles'),
      comingSoon('settings', 'admin.settings'),
      {
        path: '**',
        title: 'notFound.title',
        loadComponent: () =>
          import('../../shared/pages/not-found/not-found').then((m) => m.NotFound),
      },
    ],
  },
];
