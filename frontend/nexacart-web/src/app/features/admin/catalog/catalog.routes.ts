import { Routes } from '@angular/router';
import { permissionGuard } from '../../../core/auth/guards/auth.guards';
import { unsavedChangesGuard } from '../../../shared/forms/unsaved-changes.guard';

export const productRoutes: Routes = [
  {
    path: '',
    title: 'admin.products',
    loadComponent: () => import('./products/products').then((m) => m.Products),
  },
  {
    path: 'new',
    title: 'product.add',
    canActivate: [permissionGuard('products.create')],
    canDeactivate: [unsavedChangesGuard],
    loadComponent: () => import('./product-editor/product-editor').then((m) => m.ProductEditor),
  },
  {
    path: 'attributes',
    title: 'attribute.title',
    canActivate: [permissionGuard('products.update')],
    loadComponent: () => import('./attributes/attributes').then((m) => m.Attributes),
  },
  {
    path: ':id',
    title: 'product.one',
    loadComponent: () => import('./product-details/product-details').then((m) => m.ProductDetails),
  },
  {
    path: ':id/edit',
    title: 'product.edit',
    canActivate: [permissionGuard('products.update')],
    canDeactivate: [unsavedChangesGuard],
    loadComponent: () => import('./product-editor/product-editor').then((m) => m.ProductEditor),
  },
];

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
