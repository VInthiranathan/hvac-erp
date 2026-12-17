import {
  SETTINGS_LEVELS,
  STORE_INHERITS,
  sectionsOn,
  storeSettingsLink,
  visibleSettingsLevels,
} from './settings-tree';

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

  it('drops the ERP screens, and their group, while the ERP module is switched off', () => {
    const company = (moduleOn?: (module: 'Erp' | 'FGas') => boolean) =>
      visibleSettingsLevels({ isAdmin: true, isPlatformAdmin: false, moduleOn })[0];
    expect(company().groups.map((group) => group.key)).toContain('erp');

    const erpOff = company((module) => module !== 'Erp');
    expect(erpOff.groups.map((group) => group.key)).not.toContain('erp');
    expect(erpOff.groups.flatMap((g) => g.sections.map((s) => s.path))).not.toContain(
      'erp-exports',
    );
    expect(sectionsOn(STORE_INHERITS, (module) => module !== 'Erp').map((s) => s.path)).toEqual([
      'look',
      'pdf-templates',
    ]);
  });

  it('drills down from the company to a store', () => {
    expect(storeSettingsLink(7)).toBe('/settings/company/stores/7');
  });
});
