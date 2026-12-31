import { Routes } from '@angular/router';
import { permissionGuard, signedInGuard } from '../../core/auth/guards/auth.guards';
import { ADMIN_NAVIGATION } from '../../core/navigation/admin-navigation';
import { AdminLayout } from '../../layouts/admin-layout/admin-layout';
import { comingSoon } from '../../shared/pages/coming-soon/coming-soon.routes';

export const adminRoutes: Routes = [
  {
    path: '',
    canActivate: [signedInGuard],
    runGuardsAndResolvers: 'always',
    children: [
      {
        path: '',
        component: AdminLayout,
        canActivate: [permissionGuard('dashboard.read')],
        children: [
          { path: '', pathMatch: 'full', redirectTo: 'dashboard' },
          ...ADMIN_NAVIGATION.flatMap((group) => group.items).map((item) => ({
            ...comingSoon(item.path, item.label),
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
