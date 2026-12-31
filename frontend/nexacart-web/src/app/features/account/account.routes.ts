import { Routes } from '@angular/router';

export const accountRoutes: Routes = [
  {
    path: '',
    loadComponent: () => import('./account-layout/account-layout').then((m) => m.AccountLayout),
    children: [
      { path: '', pathMatch: 'full', redirectTo: 'profile' },
      {
        path: 'profile',
        title: 'account.profile',
        loadComponent: () => import('./profile/profile').then((m) => m.Profile),
      },
      {
        path: 'orders',
        title: 'account.orders',
        loadComponent: () => import('./orders/orders').then((m) => m.Orders),
      },
      {
        path: 'orders/:id',
        title: 'order.title',
        loadComponent: () => import('./order-page/order-page').then((m) => m.OrderPage),
      },
      {
        path: 'orders/:id/return',
        title: 'return.new',
        loadComponent: () => import('./return-page/return-page').then((m) => m.ReturnPage),
      },
      {
        path: 'notifications',
        title: 'account.notifications',
        loadComponent: () => import('./notifications/notifications').then((m) => m.Notifications),
      },
      {
        path: 'wishlist',
        title: 'store.wishlist',
        loadComponent: () => import('./wishlist/wishlist').then((m) => m.Wishlist),
      },
      {
        path: 'security',
        title: 'account.security',
        loadComponent: () => import('./security/security').then((m) => m.Security),
      },
      {
        path: 'addresses',
        title: 'account.addresses',
        loadComponent: () => import('./addresses/addresses').then((m) => m.Addresses),
      },
      {
        path: 'addresses/new',
        title: 'address.add',
        loadComponent: () => import('./address-editor/address-editor').then((m) => m.AddressEditor),
      },
      {
        path: 'addresses/:id',
        title: 'address.edit',
        loadComponent: () => import('./address-editor/address-editor').then((m) => m.AddressEditor),
      },
    ],
  },
];
