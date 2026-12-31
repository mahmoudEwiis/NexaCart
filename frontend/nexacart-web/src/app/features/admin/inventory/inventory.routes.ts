import { Routes } from '@angular/router';

export const inventoryRoutes: Routes = [
  {
    path: '',
    title: 'admin.inventory',
    loadComponent: () => import('./inventory/inventory').then((m) => m.Inventory),
  },
  {
    path: 'history',
    title: 'inventory.history',
    loadComponent: () => import('./history/history').then((m) => m.StockHistory),
  },
];
