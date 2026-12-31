import { Routes } from '@angular/router';

export const customerRoutes: Routes = [
  {
    path: '',
    title: 'admin.customers',
    loadComponent: () => import('./customers/customers').then((m) => m.Customers),
  },
  {
    path: ':id',
    title: 'orders.customer',
    loadComponent: () =>
      import('./customer-details/customer-details').then((m) => m.CustomerDetails),
  },
];
