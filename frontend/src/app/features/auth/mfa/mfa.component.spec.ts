import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, convertToParamMap, provideRouter, Router } from '@angular/router';
import { TranslocoTestingModule } from '@jsverse/transloco';
import { vi } from 'vitest';
import { AuthService, TotpFactor } from '../../../core/services/auth.service';
import { BrandingService } from '../../../core/services/branding.service';
import { CurrentUserService } from '../../../core/services/current-user.service';
import { MfaComponent } from './mfa.component';

describe('MfaComponent', () => {
  let auth: {
    verifyTotp: ReturnType<typeof vi.fn>;
    enrolTotp: ReturnType<typeof vi.fn>;
    signOut: ReturnType<typeof vi.fn>;
  };

  async function setup(factors: TotpFactor[], verifyError: unknown = null, returnUrl = '/quotes') {
    auth = {
      verifyTotp: vi.fn(async () => ({ error: verifyError })),
      enrolTotp: vi.fn(async () => ({
        enrolment: { factorId: 'new', qrCode: 'data:image/svg+xml;utf-8,<svg/>', secret: 'ABC' },
      })),
      signOut: vi.fn(async () => undefined),
    };
    TestBed.configureTestingModule({
      imports: [
        MfaComponent,
        TranslocoTestingModule.forRoot({
          langs: { en: {} },
          translocoConfig: { availableLangs: ['en'], defaultLang: 'en' },
        }),
      ],
      providers: [
        provideRouter([]),
        {
          provide: AuthService,
          useValue: {
            ...auth,
            loading: signal(false),
            whenReady: async () => undefined,
            isAuthenticated: () => true,
            listTotpFactors: async () => factors,
          },
        },
        {
          provide: BrandingService,
          useValue: { logoUrl: () => null, portalTitle: () => 'HVAC ERP' },
        },
        { provide: CurrentUserService, useValue: { clear: vi.fn() } },
        {
          provide: ActivatedRoute,
          useValue: { snapshot: { queryParamMap: convertToParamMap({ returnUrl }) } },
        },
      ],
    });
    const fixture = TestBed.createComponent(MfaComponent);
    const page = fixture.componentInstance as unknown as {
      state: () => string;
      invalidCode: () => boolean;
      code: MfaComponent['code'];
      ngOnInit(): Promise<void>;
      verify(): Promise<void>;
    };
    await page.ngOnInit();
    return page;
  }

  const factor: TotpFactor = { id: 'f1', name: 'Phone', createdAt: '2026-12-01T10:00:00Z' };

  it('asks a person with an authenticator for its code, then goes where they were heading', async () => {
    const page = await setup([factor]);
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);

    expect(page.state()).toBe('verify');
    page.code.setValue('123456');
    await page.verify();

    expect(auth.verifyTotp).toHaveBeenCalledWith('f1', '123456');
    expect(navigate).toHaveBeenCalledWith('/quotes');
  });

  it('keeps the person on the page after a wrong code', async () => {
    const page = await setup([factor], { code: 'mfa_verification_failed' });
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);

    page.code.setValue('000000');
    await page.verify();

    expect(page.invalidCode()).toBe(true);
    expect(navigate).not.toHaveBeenCalled();
  });

  it('does not send a code that is not six digits', async () => {
    const page = await setup([factor]);

    page.code.setValue('12ab');
    await page.verify();

    expect(auth.verifyTotp).not.toHaveBeenCalled();
  });

  it('sets up an authenticator when the person has none', async () => {
    expect((await setup([])).state()).toBe('enrol');
  });

  it.each([
    ['/auth/set-password', '/auth/set-password'],
    ['/auth/login', '/'],
    ['//elsewhere.example', '/'],
    ['https://elsewhere.example', '/'],
  ])('after the code, returnUrl %s leads to %s', async (returnUrl, expected) => {
    const page = await setup([factor], null, returnUrl);
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);

    page.code.setValue('123456');
    await page.verify();

    expect(navigate).toHaveBeenCalledWith(expected);
  });
});
