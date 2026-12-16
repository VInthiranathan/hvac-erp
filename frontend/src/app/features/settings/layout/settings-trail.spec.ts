import { TestBed } from '@angular/core/testing';
import { Component } from '@angular/core';
import { provideRouter, Router } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { buildSettingsTrail } from './settings-trail';

@Component({ template: '' })
class BlankComponent {}

describe('buildSettingsTrail', () => {
  async function trailAt(url: string, detail: string | null = null) {
    TestBed.configureTestingModule({
      providers: [
        provideRouter([
          {
            path: 'settings',
            data: { crumb: 'root' },
            children: [
              { path: '', component: BlankComponent },
              {
                path: 'company',
                data: { crumb: 'company' },
                children: [
                  { path: '', component: BlankComponent, data: { level: 'company' } },
                  {
                    path: 'stores',
                    data: { crumb: 'stores' },
                    children: [
                      { path: '', component: BlankComponent },
                      {
                        path: ':storeId',
                        component: BlankComponent,
                        data: { crumb: 'store', crumbDetail: true },
                      },
                    ],
                  },
                ],
              },
            ],
          },
        ]),
      ],
    });
    const harness = await RouterTestingHarness.create();
    await harness.navigateByUrl(url);
    return buildSettingsTrail(TestBed.inject(Router).routerState.snapshot.root, detail);
  }

  it('adds one step per level, without repeating an empty-path child that inherits its data', async () => {
    const trail = await trailAt('/settings/company');
    expect(trail.map((c) => [c.labelKey, c.url])).toEqual([
      ['root', '/settings'],
      ['company', '/settings/company'],
    ]);
  });

  it("names a store's step after the store once its screen knows it", async () => {
    const trail = await trailAt('/settings/company/stores/3', 'Milan');
    expect(trail.map((c) => c.url)).toEqual([
      '/settings',
      '/settings/company',
      '/settings/company/stores',
      '/settings/company/stores/3',
    ]);
    expect(trail.at(-1)).toEqual({
      labelKey: 'store',
      label: 'Milan',
      url: '/settings/company/stores/3',
    });
    expect(trail[2].label).toBeNull();
  });
});
