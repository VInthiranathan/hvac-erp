import { inject, Signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { BreakpointObserver, MediaMatcher } from '@angular/cdk/layout';
import { map } from 'rxjs';

/**
 * Below this width a list view's full table does not fit (phones, small tablets in portrait):
 * list screens swap their columns for a stacked summary cell and one trailing cell.
 */
export const COMPACT_LIST_QUERY = '(max-width: 719.98px)';

/**
 * True while the viewport is too narrow for full list tables. Seeded synchronously so the first
 * paint already has the right columns. Call it in an injection context (a field initialiser).
 */
export function injectCompactLayout(): Signal<boolean> {
  return toSignal(
    inject(BreakpointObserver)
      .observe(COMPACT_LIST_QUERY)
      .pipe(map((state) => state.matches)),
    { initialValue: inject(MediaMatcher).matchMedia(COMPACT_LIST_QUERY).matches },
  );
}

/** Joins the parts that are present with a middle dot, for a compact row's secondary line. */
export function joinDetails(...parts: (string | null | undefined)[]): string {
  return parts.filter((part) => !!part && part.trim() !== '').join(' · ');
}
