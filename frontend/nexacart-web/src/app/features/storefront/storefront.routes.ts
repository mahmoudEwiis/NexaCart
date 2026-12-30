import { Routes } from '@angular/router';
import { StorefrontLayout } from '../../layouts/storefront-layout/storefront-layout';
import { comingSoon } from '../../shared/pages/coming-soon/coming-soon.routes';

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
      comingSoon('products', 'store.products'),
      comingSoon('categories', 'store.categories'),
      comingSoon('cart', 'store.cart'),
      comingSoon('account/profile', 'store.account'),
      comingSoon('account/wishlist', 'store.wishlist'),
      {
        path: '**',
        title: 'notFound.title',
        loadComponent: () =>
          import('../../shared/pages/not-found/not-found').then((m) => m.NotFound),
      },
    ],
  },
];
