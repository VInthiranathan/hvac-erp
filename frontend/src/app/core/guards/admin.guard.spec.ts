import { TestBed } from '@angular/core/testing';
import {
  ActivatedRouteSnapshot,
  provideRouter,
  Router,
  RouterStateSnapshot,
  UrlTree,
} from '@angular/router';
import { CurrentUserService } from '../services/current-user.service';
import { memberGuard, settingsGuard } from './admin.guard';

describe('memberGuard', () => {
  function run(url: string, user: { hasAccess: boolean; isPlatformAdmin: boolean }) {
    TestBed.resetTestingModule();
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        {
          provide: CurrentUserService,
          useValue: {
            ensureLoaded: () => Promise.resolve(null),
            hasAccess: () => user.hasAccess,
            isPlatformAdmin: () => user.isPlatformAdmin,
          },
        },
      ],
    });
    const router = TestBed.inject(Router);
    const result = TestBed.runInInjectionContext(() =>
      memberGuard({} as ActivatedRouteSnapshot, { url } as RouterStateSnapshot),
    ) as Promise<boolean | UrlTree>;
    return result.then((r) => (r instanceof UrlTree ? router.serializeUrl(r) : r));
  }

  it('lets a member of a company in', async () => {
    expect(await run('/clients', { hasAccess: true, isPlatformAdmin: false })).toBe(true);
  });

  it('sends someone who belongs to no company to the no-access page', async () => {
    expect(await run('/clients', { hasAccess: false, isPlatformAdmin: false })).toBe('/no-access');
  });

  it('lets a platform administrator outside every company reach the deployment settings', async () => {
    const outside = { hasAccess: false, isPlatformAdmin: true };
    expect(await run('/settings', outside)).toBe(true);
    expect(await run('/settings/deployment/companies', outside)).toBe(true);
    expect(await run('/settings/deployment/look?tab=1', outside)).toBe(true);
  });

  it('sends a platform administrator outside every company to the companies list from anywhere else', async () => {
    const outside = { hasAccess: false, isPlatformAdmin: true };
    expect(await run('/', outside)).toBe('/settings/deployment/companies');
    expect(await run('/settings/company/members', outside)).toBe('/settings/deployment/companies');
    // A company's own look needs a company.
    expect(await run('/settings/company/look', outside)).toBe('/settings/deployment/companies');
    expect(await run('/settings/deploymentX', outside)).toBe('/settings/deployment/companies');
  });
});

describe('settingsGuard', () => {
  function run(user: { isAdmin: boolean; isPlatformAdmin: boolean }) {
    TestBed.resetTestingModule();
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        {
          provide: CurrentUserService,
          useValue: {
            ensureLoaded: () => Promise.resolve(null),
            isAdmin: () => user.isAdmin,
            isPlatformAdmin: () => user.isPlatformAdmin,
          },
        },
      ],
    });
    const router = TestBed.inject(Router);
    const result = TestBed.runInInjectionContext(() =>
      settingsGuard({} as ActivatedRouteSnapshot, { url: '/settings' } as RouterStateSnapshot),
    ) as Promise<boolean | UrlTree>;
    return result.then((r) => (r instanceof UrlTree ? router.serializeUrl(r) : r));
  }

  it('opens the settings to Admins and platform administrators, and sends anyone else home', async () => {
    expect(await run({ isAdmin: true, isPlatformAdmin: false })).toBe(true);
    expect(await run({ isAdmin: false, isPlatformAdmin: true })).toBe(true);
    expect(await run({ isAdmin: false, isPlatformAdmin: false })).toBe('/');
  });
});
