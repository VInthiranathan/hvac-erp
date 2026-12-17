import { inject } from '@angular/core';
import { HttpContextToken, HttpInterceptorFn } from '@angular/common/http';
import { environment } from '../../../environments/environment';
import { TenantSelectionService } from '../services/tenant-selection.service';

/**
 * Set on a request that must see every store the user may work in, whichever store is selected:
 * `X-Store-Id` is left out for it (e.g. a client's data export, which covers every store).
 */
export const EVERY_STORE = new HttpContextToken<boolean>(() => false);

/** Tells the API which tenant and store this session works in (`X-Tenant-Id` / `X-Store-Id`). */
export const tenantInterceptor: HttpInterceptorFn = (req, next) => {
  if (!req.url.startsWith(environment.apiUrl)) {
    return next(req);
  }

  const selection = inject(TenantSelectionService);
  const headers: Record<string, string> = {};
  const tenantId = selection.tenantId();
  const storeId = req.context.get(EVERY_STORE) ? null : selection.storeId();
  if (tenantId !== null) {
    headers['X-Tenant-Id'] = String(tenantId);
  }
  if (storeId !== null) {
    headers['X-Store-Id'] = String(storeId);
  }

  return Object.keys(headers).length ? next(req.clone({ setHeaders: headers })) : next(req);
};
