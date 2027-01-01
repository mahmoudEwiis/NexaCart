import { Routes } from '@angular/router';
import { permissionGuard } from '../../../core/auth/guards/auth.guards';
import { unsavedChangesGuard } from '../../../shared/forms/unsaved-changes.guard';

export const employeeRoutes: Routes = [
  {
    path: '',
    title: 'admin.employees',
    loadComponent: () => import('./employees/employees').then((m) => m.Employees),
  },
  {
    path: 'new',
    title: 'employees.add',
    canActivate: [permissionGuard('users.manage')],
    canDeactivate: [unsavedChangesGuard],
    loadComponent: () => import('./employee-editor/employee-editor').then((m) => m.EmployeeEditor),
  },
  {
    path: ':id/activity',
    title: 'employees.activity',
    canActivate: [permissionGuard('audit.read')],
    loadComponent: () =>
      import('./employee-activity/employee-activity').then((m) => m.EmployeeActivity),
  },
  {
    path: ':id',
    title: 'employees.one',
    loadComponent: () =>
      import('./employee-details/employee-details').then((m) => m.EmployeeDetails),
  },
];
