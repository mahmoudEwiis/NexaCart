import { Routes } from '@angular/router';

export const orderRoutes: Routes = [
  {
    path: '',
    title: 'admin.orders',
    loadComponent: () => import('./orders/orders').then((m) => m.AdminOrders),
  },
  {
    path: ':id',
    title: 'order.title',
    loadComponent: () => import('./order-details/order-details').then((m) => m.OrderDetails),
  },
];
