import { Routes } from '@angular/router';
import { signedInGuard } from '../../core/auth/guards/auth.guards';
import { StorefrontLayout } from '../../layouts/storefront-layout/storefront-layout';
import { accountRoutes } from '../account/account.routes';
import { authRoutes } from '../auth/auth.routes';

export const storefrontRoutes: Routes = [
  {
    // Without the menus, for the printer.
    path: 'account/orders/:id/invoice',
    title: 'invoice.title',
    canActivate: [signedInGuard],
    runGuardsAndResolvers: 'always',
    loadComponent: () => import('../invoice/invoice').then((m) => m.Invoice),
  },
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
      {
        path: 'products',
        title: 'store.products',
        loadComponent: () => import('./product-list/product-list').then((m) => m.ProductList),
      },
      {
        path: 'products/:slug',
        title: 'store.products',
        loadComponent: () => import('./product-page/product-page').then((m) => m.ProductPage),
      },
      {
        path: 'categories',
        title: 'store.categories',
        loadComponent: () => import('./categories/categories').then((m) => m.Categories),
      },
      {
        path: 'categories/:slug',
        title: 'store.categories',
        loadComponent: () => import('./product-list/product-list').then((m) => m.ProductList),
      },
      {
        path: 'cart',
        title: 'store.cart',
        loadComponent: () => import('../cart/cart-page/cart-page').then((m) => m.CartPage),
      },
      {
        path: 'checkout',
        canActivate: [signedInGuard],
        runGuardsAndResolvers: 'always',
        children: [
          {
            path: '',
            title: 'cart.checkout',
            loadComponent: () =>
              import('../checkout/checkout-page/checkout-page').then((m) => m.CheckoutPage),
          },
          {
            // Where the payment provider sends customers back to. PaymentLinks in the API knows this path.
            path: 'payment/:id',
            title: 'order.price',
            loadComponent: () =>
              import('../checkout/payment-page/payment-page').then((m) => m.PaymentPage),
          },
          {
            path: 'done/:id',
            title: 'placed.title',
            loadComponent: () =>
              import('../checkout/order-placed/order-placed').then((m) => m.OrderPlaced),
          },
        ],
      },
      {
        path: 'account',
        canActivate: [signedInGuard],
        runGuardsAndResolvers: 'always',
        children: accountRoutes,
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
