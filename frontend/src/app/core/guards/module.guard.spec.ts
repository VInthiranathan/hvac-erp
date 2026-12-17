import { TestBed } from '@angular/core/testing';
import {
  ActivatedRouteSnapshot,
  provideRouter,
  Router,
  RouterStateSnapshot,
  UrlTree,
} from '@angular/router';
import { AppModule } from '../models/app-module';
import { CurrentUserService } from '../services/current-user.service';
import { moduleGuard } from './module.guard';

describe('moduleGuard', () => {
  function run(module: AppModule, on: readonly AppModule[]) {
    TestBed.resetTestingModule();
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        {
          provide: CurrentUserService,
          useValue: {
            ensureLoaded: () => Promise.resolve(null),
            moduleOn: (m: AppModule) => on.includes(m),
          },
        },
      ],
    });
    const router = TestBed.inject(Router);
    const result = TestBed.runInInjectionContext(() =>
      moduleGuard(module)({} as ActivatedRouteSnapshot, {} as RouterStateSnapshot),
    ) as Promise<boolean | UrlTree>;
    return result.then((r) => (r instanceof UrlTree ? router.serializeUrl(r) : r));
  }

  it('opens the screens of a module that is on', async () => {
    expect(await run('Erp', ['Erp', 'FGas'])).toBe(true);
  });

  it('sends an old link into a switched-off module to the dashboard', async () => {
    expect(await run('Erp', ['FGas'])).toBe('/');
  });
});
