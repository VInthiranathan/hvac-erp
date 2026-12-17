import { Routes } from '@angular/router';

/** The signed-in person's own settings, open to every role. */
export const ACCOUNT_ROUTES: Routes = [
  {
    path: 'security',
    loadComponent: () => import('./security/security.component').then((m) => m.SecurityComponent),
  },
  { path: '', redirectTo: 'security', pathMatch: 'full' },
];
