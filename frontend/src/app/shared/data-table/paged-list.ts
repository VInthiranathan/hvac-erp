import { DestroyRef, inject, Signal, signal } from '@angular/core';
import { takeUntilDestroyed, toObservable } from '@angular/core/rxjs-interop';
import {
  BehaviorSubject,
  catchError,
  combineLatest,
  EMPTY,
  Observable,
  switchMap,
  tap,
} from 'rxjs';
import { MAX_PAGE_SIZE, PagedResult } from '../../core/models/paging.model';

/** One page of a list as the screen sees it: the last page loaded, whether a load runs, whether it failed. */
export interface PagedList<T> {
  /** The last page loaded; kept while the next one loads, so the table does not blink. */
  readonly result: Signal<PagedResult<T> | undefined>;
  readonly loading: Signal<boolean>;
  /** Whether the last load failed (the table offers to retry). */
  readonly failed: Signal<boolean>;
  /** Loads the current page again, e.g. after a row was added or changed. */
  reload(): void;
  /** Freeze the current filters and sort for an independent sequence of full-size pages. */
  exportLoader?(): (page: number) => Observable<PagedResult<T>>;
}

/**
 * Loads a page whenever the request changes, or on {@link PagedList.reload}. A newer request cancels the
 * one in flight, so a slow answer never overwrites a newer page. Call it in an injection context.
 */
export function injectPagedList<R, T>(
  request: Signal<R>,
  load: (request: R) => Observable<PagedResult<T>>,
): PagedList<T> {
  const result = signal<PagedResult<T> | undefined>(undefined);
  const loading = signal(true);
  const failed = signal(false);
  const reloads = new BehaviorSubject<void>(undefined);

  combineLatest([toObservable(request), reloads])
    .pipe(
      tap(() => {
        loading.set(true);
        failed.set(false);
      }),
      switchMap(([current]) =>
        load(current).pipe(
          catchError(() => {
            failed.set(true);
            loading.set(false);
            return EMPTY;
          }),
        ),
      ),
      takeUntilDestroyed(inject(DestroyRef)),
    )
    .subscribe((page) => {
      result.set(page);
      loading.set(false);
    });

  return {
    result: result.asReadonly(),
    loading: loading.asReadonly(),
    failed: failed.asReadonly(),
    reload: () => reloads.next(),
    exportLoader: () => {
      const snapshot = request();
      return (page) => load({ ...snapshot, page, size: MAX_PAGE_SIZE });
    },
  };
}
