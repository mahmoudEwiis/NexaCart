import { Routes } from '@angular/router';

export const reportRoutes: Routes = [
  {
    path: '',
    title: 'admin.reports',
    loadComponent: () => import('./reports/reports').then((m) => m.Reports),
  },
];
