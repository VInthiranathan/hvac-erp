export interface NavItem {
  labelKey: string;
  icon: string;
  route?: string; // undefined until the module's phase ships
  adminOnly?: boolean; // hidden unless the signed-in user is an Admin of the current tenant
  platformAdminOnly?: boolean; // hidden unless the signed-in user is a platform administrator
  /** Works without a company: open to a platform administrator who is a member of none. */
  withoutTenant?: boolean;
}

export const NAV_ITEMS: NavItem[] = [
  { labelKey: 'nav.dashboard', icon: 'dashboard', route: '/' },
  { labelKey: 'nav.clients', icon: 'people', route: '/clients' },
  { labelKey: 'nav.quotes', icon: 'description', route: '/quotes' },
  { labelKey: 'nav.repairs', icon: 'build', route: '/repairs' },
  { labelKey: 'nav.installations', icon: 'event', route: '/installations' },
  { labelKey: 'nav.fgas', icon: 'eco' },
  { labelKey: 'nav.erpExports', icon: 'cloud_sync', route: '/settings/erp-exports', adminOnly: true },
  { labelKey: 'nav.erpConnection', icon: 'settings_ethernet', route: '/settings/erp-connection', adminOnly: true },
  { labelKey: 'nav.branding', icon: 'palette', route: '/settings/branding', adminOnly: true },
  { labelKey: 'nav.pdfTemplates', icon: 'picture_as_pdf', route: '/settings/pdf-templates', adminOnly: true },
  { labelKey: 'nav.company', icon: 'business', route: '/settings/company', adminOnly: true },
  { labelKey: 'nav.stores', icon: 'storefront', route: '/settings/stores', adminOnly: true },
  { labelKey: 'nav.members', icon: 'group', route: '/settings/members', adminOnly: true },
  // The deployment's look: the login page's, and every company's without its own.
  {
    labelKey: 'nav.portalBranding',
    icon: 'format_paint',
    route: '/settings/portal-branding',
    platformAdminOnly: true,
    withoutTenant: true,
  },
  { labelKey: 'nav.companies', icon: 'domain', route: '/settings/tenants', platformAdminOnly: true, withoutTenant: true },
];

/**
 * The entries a user may open: one rule for the side navigation and the dashboard shortcuts.
 * `hasTenant` is false for a platform administrator who belongs to no company: only the entries
 * that need none are left.
 */
export function visibleNavItems(user: { isAdmin: boolean; isPlatformAdmin: boolean; hasTenant: boolean }): NavItem[] {
  return NAV_ITEMS.filter(
    (item) =>
      (!item.adminOnly || user.isAdmin) &&
      (!item.platformAdminOnly || user.isPlatformAdmin) &&
      (user.hasTenant || item.withoutTenant),
  );
}

/** The routes a platform administrator outside every company may open. */
export const ROUTES_WITHOUT_TENANT: string[] = NAV_ITEMS.flatMap((item) =>
  item.withoutTenant && item.route ? [item.route] : [],
);

/** Where a platform administrator outside every company lands: the companies list. */
export const LANDING_WITHOUT_TENANT = '/settings/tenants';
