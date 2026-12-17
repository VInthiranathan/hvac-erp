import { inject } from '@angular/core';
import { HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { TranslocoService } from '@jsverse/transloco';
import { Router } from '@angular/router';
import { catchError, throwError } from 'rxjs';
import { environment } from '../../../environments/environment';
import { MFA_PATH } from '../services/auth.service';
import { SnackbarService } from '../services/snackbar.service';

/**
 * Surfaces a role-based refusal (HTTP 403 from the API's per-action policies) as a single,
 * consistent snackbar, so a feature whose button a role cannot use never fails silently. The
 * error is still re-thrown for callers that want to reset their own spinner state.
 *
 * A 403 that names a second factor (`{ mfa: 'verify' | 'enrol' }`) is not about the role: the
 * session signed in with the password only, so it goes to the authenticator page instead.
 */
export const forbiddenInterceptor: HttpInterceptorFn = (req, next) => {
  if (!req.url.startsWith(environment.apiUrl)) {
    return next(req);
  }

  const snackbar = inject(SnackbarService);
  const transloco = inject(TranslocoService);
  const router = inject(Router);

  return next(req).pipe(
    catchError((error: unknown) => {
      if (error instanceof HttpErrorResponse && error.status === 403) {
        const mfa = (error.error as { mfa?: string } | null)?.mfa;
        if (mfa) {
          if (!router.url.startsWith(MFA_PATH)) {
            void router.navigate([MFA_PATH], { queryParams: { returnUrl: router.url } });
          }
        } else {
          snackbar.error(transloco.translate('common.forbidden'));
        }
      }
      return throwError(() => error);
    }),
  );
};
