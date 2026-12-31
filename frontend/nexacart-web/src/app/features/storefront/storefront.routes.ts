import { Routes } from '@angular/router';
import { signedInGuard } from '../../core/auth/guards/auth.guards';
import { StorefrontLayout } from '../../layouts/storefront-layout/storefront-layout';
import { comingSoon } from '../../shared/pages/coming-soon/coming-soon.routes';
import { accountRoutes } from '../account/account.routes';
import { authRoutes } from '../auth/auth.routes';

export const storefrontRoutes: Routes = [
  {
    path: '',
    component: StorefrontLayout,
    children: [
      {
        path: '',
        pathMatch: 'full',
        loadComponent: () => import('./home/home').then((m) => m.Home),
      },
      ...authRoutes,
      comingSoon('products', 'store.products'),
      comingSoon('categories', 'store.categories'),
      comingSoon('cart', 'store.cart'),
      {
        path: 'account',
        canActivate: [signedInGuard],
        runGuardsAndResolvers: 'always',
        children: [comingSoon('wishlist', 'store.wishlist'), ...accountRoutes],
      },
      {
        // Shown by permissionGuard in place of the page that was asked for.
        path: 'forbidden',
        title: 'forbidden.title',
        loadComponent: () =>
          import('../../shared/pages/forbidden/forbidden').then((m) => m.Forbidden),
      },
      {
        path: '**',
        title: 'notFound.title',
        loadComponent: () =>
          import('../../shared/pages/not-found/not-found').then((m) => m.NotFound),
      },
    ],
  },
];
