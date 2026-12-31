import { Routes } from '@angular/router';
import { unsavedChangesGuard } from '../../../shared/forms/unsaved-changes.guard';

export const couponRoutes: Routes = [
  {
    path: '',
    title: 'admin.coupons',
    loadComponent: () => import('./coupons/coupons').then((m) => m.Coupons),
  },
  {
    path: 'new',
    title: 'coupon.add',
    canDeactivate: [unsavedChangesGuard],
    loadComponent: () => import('./coupon-editor/coupon-editor').then((m) => m.CouponEditor),
  },
  {
    path: ':id',
    title: 'coupon.edit',
    canDeactivate: [unsavedChangesGuard],
    loadComponent: () => import('./coupon-editor/coupon-editor').then((m) => m.CouponEditor),
  },
  {
    path: ':id/usages',
    title: 'coupon.usages',
    loadComponent: () => import('./coupon-usages/coupon-usages').then((m) => m.CouponUsages),
  },
];
