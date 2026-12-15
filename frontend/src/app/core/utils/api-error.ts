import { HttpErrorResponse } from '@angular/common/http';

/**
 * The message to show for a failed API call: the server's own explanation for a refused request
 * (400 / 404 / 409 carry it in the problem's `detail`, e.g. "A company needs at least one Admin"),
 * otherwise the translated fallback. Null for a 403, which `forbiddenInterceptor` already reports.
 */
export function apiErrorMessage(error: unknown, fallback: string): string | null {
  if (error instanceof HttpErrorResponse) {
    if (error.status === 403) {
      return null;
    }
    const detail = (error.error as { detail?: unknown } | null)?.detail;
    if ([400, 404, 409].includes(error.status) && typeof detail === 'string' && detail.trim()) {
      return detail;
    }
  }
  return fallback;
}
