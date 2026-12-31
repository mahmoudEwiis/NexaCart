import { Routes } from '@angular/router';
import { guestGuard } from '../../core/auth/guards/auth.guards';

export const authRoutes: Routes = [
  {
    path: 'login',
    title: 'auth.login.title',
    canActivate: [guestGuard],
    loadComponent: () => import('./login/login').then((m) => m.Login),
  },
  {
    path: 'register',
    title: 'auth.register.title',
    canActivate: [guestGuard],
    loadComponent: () => import('./register/register').then((m) => m.Register),
  },
  {
    path: 'forgot-password',
    title: 'auth.forgot.title',
    loadComponent: () => import('./forgot-password/forgot-password').then((m) => m.ForgotPassword),
  },
  // The emails link to these two.
  {
    path: 'reset-password',
    title: 'auth.reset.title',
    loadComponent: () => import('./reset-password/reset-password').then((m) => m.ResetPassword),
  },
  {
    path: 'verify-email',
    title: 'auth.verify.title',
    loadComponent: () => import('./verify-email/verify-email').then((m) => m.VerifyEmail),
  },
];
