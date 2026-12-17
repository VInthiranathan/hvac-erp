import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import {
  ActivatedRouteSnapshot,
  provideRouter,
  Router,
  RouterStateSnapshot,
  UrlTree,
} from '@angular/router';
import { AuthService } from '../services/auth.service';
import { authGuard } from './auth.guard';

describe('authGuard', () => {
  function run(signedIn: boolean, owesFactor: boolean) {
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        {
          provide: AuthService,
          useValue: {
            loading: signal(false),
            isAuthenticated: () => signedIn,
            needsSecondFactor: async () => owesFactor,
          },
        },
      ],
    });
    return TestBed.runInInjectionContext(() =>
      authGuard({} as ActivatedRouteSnapshot, { url: '/quotes' } as RouterStateSnapshot),
    ) as Promise<boolean | UrlTree>;
  }

  const url = (result: boolean | UrlTree) => TestBed.inject(Router).serializeUrl(result as UrlTree);

  it('sends a signed-out visitor to the login page', async () => {
    expect(url(await run(false, false))).toBe('/auth/login?returnUrl=%2Fquotes');
  });

  it('sends a password-only session that owes a code to the authenticator page', async () => {
    expect(url(await run(true, true))).toBe('/auth/mfa?returnUrl=%2Fquotes');
  });

  it('lets a fully signed-in session through', async () => {
    expect(await run(true, false)).toBe(true);
  });
});
