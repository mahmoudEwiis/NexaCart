import { Routes } from '@angular/router';

export const reviewRoutes: Routes = [
  {
    path: '',
    title: 'admin.reviews',
    loadComponent: () => import('./reviews/reviews').then((m) => m.AdminReviews),
  },
];
