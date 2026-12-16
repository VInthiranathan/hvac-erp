import { TestBed } from '@angular/core/testing';
import {
  ActivatedRouteSnapshot,
  provideRouter,
  Router,
  RouterStateSnapshot,
  UrlTree,
} from '@angular/router';
import { CurrentUserService } from '../services/current-user.service';
import { memberGuard } from './admin.guard';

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

  it('lets a platform administrator outside every company reach the screens that need none', async () => {
    const outside = { hasAccess: false, isPlatformAdmin: true };
    expect(await run('/settings/tenants', outside)).toBe(true);
    expect(await run('/settings/portal-branding?tab=1', outside)).toBe(true);
  });

  it('sends a platform administrator outside every company to the companies list from anywhere else', async () => {
    const outside = { hasAccess: false, isPlatformAdmin: true };
    expect(await run('/', outside)).toBe('/settings/tenants');
    expect(await run('/settings/members', outside)).toBe('/settings/tenants');
    // A company's own look needs a company.
    expect(await run('/settings/branding', outside)).toBe('/settings/tenants');
    expect(await run('/settings/tenantsX', outside)).toBe('/settings/tenants');
  });
});
