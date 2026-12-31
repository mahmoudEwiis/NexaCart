import { Routes } from '@angular/router';
import { unsavedChangesGuard } from '../../../shared/forms/unsaved-changes.guard';

export const settingsRoutes: Routes = [
  {
    path: '',
    loadComponent: () => import('./settings-layout/settings-layout').then((m) => m.SettingsLayout),
    children: [
      {
        path: '',
        title: 'admin.settings',
        canDeactivate: [unsavedChangesGuard],
        loadComponent: () => import('./general/general').then((m) => m.GeneralSettings),
      },
      {
        path: 'shipping',
        title: 'settings.shipping',
        canDeactivate: [unsavedChangesGuard],
        loadComponent: () =>
          import('./shipping-prices/shipping-prices').then((m) => m.ShippingPrices),
      },
    ],
  },
];
