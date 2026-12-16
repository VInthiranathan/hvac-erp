import { visibleNavItems } from './nav-items';

const labels = (user: { isAdmin: boolean; isPlatformAdmin: boolean; hasTenant?: boolean }) =>
  visibleNavItems({ hasTenant: true, ...user }).map((item) => item.labelKey);

describe('visibleNavItems', () => {
  it('hides tenant settings from non-admins and shared settings from everyone but platform administrators', () => {
    const sales = labels({ isAdmin: false, isPlatformAdmin: false });
    expect(sales).toContain('nav.quotes');
    expect(sales).not.toContain('nav.pdfTemplates');
    expect(sales).not.toContain('nav.company');
    expect(sales).not.toContain('nav.erpExports');
    expect(sales).not.toContain('nav.stores');
    expect(sales).not.toContain('nav.members');
    expect(sales).not.toContain('nav.settings');
  });

  it("shows a tenant's Admin their own settings but not the branding shared by every tenant", () => {
    const admin = labels({ isAdmin: true, isPlatformAdmin: false });
    expect(admin).toContain('nav.pdfTemplates');
    expect(admin).toContain('nav.company');
    expect(admin).toContain('nav.erpExports');
    expect(admin).toContain('nav.stores');
    expect(admin).toContain('nav.members');
    expect(admin).not.toContain('nav.settings');
  });

  it('shows a platform administrator the shared branding', () => {
    expect(labels({ isAdmin: true, isPlatformAdmin: true })).toContain('nav.settings');
  });

  it('shows the companies list to platform administrators only', () => {
    expect(labels({ isAdmin: true, isPlatformAdmin: false })).not.toContain('nav.companies');
    expect(labels({ isAdmin: false, isPlatformAdmin: true })).toContain('nav.companies');
  });

  it('leaves a platform administrator outside every company only what needs no company', () => {
    expect(labels({ isAdmin: false, isPlatformAdmin: true, hasTenant: false })).toEqual([
      'nav.settings',
      'nav.companies',
    ]);
  });
});
