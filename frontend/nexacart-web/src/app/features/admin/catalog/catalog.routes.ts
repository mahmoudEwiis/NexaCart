import { Routes } from '@angular/router';

export const categoryRoutes: Routes = [
  {
    path: '',
    title: 'admin.categories',
    loadComponent: () => import('./categories/categories').then((m) => m.Categories),
  },
  {
    path: 'new',
    title: 'category.add',
    loadComponent: () => import('./category-editor/category-editor').then((m) => m.CategoryEditor),
  },
  {
    path: ':id',
    title: 'category.edit',
    loadComponent: () => import('./category-editor/category-editor').then((m) => m.CategoryEditor),
  },
];

export const brandRoutes: Routes = [
  {
    path: '',
    title: 'admin.brands',
    loadComponent: () => import('./brands/brands').then((m) => m.Brands),
  },
  {
    path: 'new',
    title: 'brand.add',
    loadComponent: () => import('./brand-editor/brand-editor').then((m) => m.BrandEditor),
  },
  {
    path: ':id',
    title: 'brand.edit',
    loadComponent: () => import('./brand-editor/brand-editor').then((m) => m.BrandEditor),
  },
];
