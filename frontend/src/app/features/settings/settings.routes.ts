import { Routes } from '@angular/router';
import { adminGuard, platformAdminGuard } from '../../core/guards/admin.guard';

export const SETTINGS_ROUTES: Routes = [
  { path: '', redirectTo: 'branding', pathMatch: 'full' },
  {
    path: 'branding',
    // The branding is shared by every tenant until it becomes a per-tenant setting.
    canActivate: [platformAdminGuard],
    loadComponent: () =>
      import('./branding-settings/branding-settings.component').then((m) => m.BrandingSettingsComponent),
  },
  {
    path: 'pdf-templates',
    canActivate: [adminGuard],
    loadComponent: () =>
      import('./pdf-templates/pdf-templates.component').then((m) => m.PdfTemplatesComponent),
  },
  {
    path: 'company',
    canActivate: [adminGuard],
    loadComponent: () =>
      import('./company/company-settings.component').then((m) => m.CompanySettingsComponent),
  },
  {
    path: 'stores',
    canActivate: [adminGuard],
    loadComponent: () => import('./stores/stores.component').then((m) => m.StoresComponent),
  },
  {
    path: 'members',
    canActivate: [adminGuard],
    loadComponent: () => import('./members/members.component').then((m) => m.MembersComponent),
  },
  {
    path: 'erp-exports',
    canActivate: [adminGuard],
    loadComponent: () => import('./erp-exports/erp-exports.component').then((m) => m.ErpExportsComponent),
  },
  {
    path: 'tenants',
    canActivate: [platformAdminGuard],
    loadComponent: () => import('./tenants/tenants.component').then((m) => m.TenantsComponent),
  },
];
