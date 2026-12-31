import { Routes } from '@angular/router';
import { unsavedChangesGuard } from '../../../shared/forms/unsaved-changes.guard';

export const roleRoutes: Routes = [
  {
    path: '',
    title: 'admin.roles',
    loadComponent: () => import('./roles/roles').then((m) => m.Roles),
  },
  {
    path: 'new',
    title: 'roles.add',
    canDeactivate: [unsavedChangesGuard],
    loadComponent: () => import('./role-editor/role-editor').then((m) => m.RoleEditor),
  },
  {
    path: ':id',
    title: 'roles.edit',
    canDeactivate: [unsavedChangesGuard],
    loadComponent: () => import('./role-editor/role-editor').then((m) => m.RoleEditor),
  },
];
