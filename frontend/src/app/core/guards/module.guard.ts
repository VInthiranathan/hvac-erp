import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { AppModule } from '../models/app-module';
import { CurrentUserService } from '../services/current-user.service';

/** Keeps the screens of a switched-off module closed (an old link or bookmark): back to the dashboard. Use after `authGuard`. */
export function moduleGuard(module: AppModule): CanActivateFn {
  return async () => {
    const currentUser = inject(CurrentUserService);
    const router = inject(Router);

    await currentUser.ensureLoaded();
    return currentUser.moduleOn(module) ? true : router.createUrlTree(['/']);
  };
}
