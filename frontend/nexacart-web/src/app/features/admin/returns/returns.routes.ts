import { Routes } from '@angular/router';

export const returnRoutes: Routes = [
  {
    path: '',
    title: 'admin.returns',
    loadComponent: () => import('./returns/returns').then((m) => m.AdminReturns),
  },
  {
    path: ':id',
    title: 'returns.one',
    loadComponent: () => import('./return-details/return-details').then((m) => m.ReturnDetails),
  },
];
