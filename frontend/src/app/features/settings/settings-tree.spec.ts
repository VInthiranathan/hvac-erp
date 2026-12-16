import { SETTINGS_LEVELS, storeSettingsLink, visibleSettingsLevels } from './settings-tree';

describe('settings tree', () => {
  const keys = (user: { isAdmin: boolean; isPlatformAdmin: boolean }) =>
    visibleSettingsLevels(user).map((level) => level.key);

  it('shows the deployment to platform administrators and the company to its Admins', () => {
    expect(keys({ isAdmin: false, isPlatformAdmin: false })).toEqual([]);
    expect(keys({ isAdmin: true, isPlatformAdmin: false })).toEqual(['company']);
    expect(keys({ isAdmin: false, isPlatformAdmin: true })).toEqual(['deployment']);
    expect(keys({ isAdmin: true, isPlatformAdmin: true })).toEqual(['deployment', 'company']);
  });

  it('lists the levels top-down, each section once', () => {
    expect(SETTINGS_LEVELS.map((level) => level.key)).toEqual(['deployment', 'company']);
    for (const level of SETTINGS_LEVELS) {
      const paths = level.groups.flatMap((group) => group.sections.map((section) => section.path));
      expect(new Set(paths).size).toBe(paths.length);
    }
  });

  it('drills down from the company to a store', () => {
    expect(storeSettingsLink(7)).toBe('/settings/company/stores/7');
  });
});
