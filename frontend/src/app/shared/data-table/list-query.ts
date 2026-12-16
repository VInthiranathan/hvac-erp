import { computed, inject, Signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { ActivatedRoute, ParamMap, Params, Router } from '@angular/router';
import { MAX_PAGE_SIZE, PageQuery } from '../../core/models/paging.model';

/** A list's sort: an API sort field and a direction. */
export interface ListSort {
  field: string;
  direction: 'asc' | 'desc';
}

/** How a filter reads from the URL: a positive whole number (an id) or trimmed text. */
export type FilterKind = 'int' | 'text';

/** A list's filters, by name. */
export type FilterKinds = Record<string, FilterKind>;

/** The values of a list's filters; a filter not set is absent. */
export type FilterValues<F extends FilterKinds> = {
  [K in keyof F]?: F[K] extends 'int' ? number : string;
};

/** What a list screen declares about its URL state. */
export interface ListQueryConfig<F extends FilterKinds> {
  /** The order when the URL names none: `field`, `field:asc` or `field:desc`. */
  sort: string;
  /** The API sort fields this list allows; a URL naming another falls back to {@link sort}. */
  sortable: readonly string[];
  /** The list's own filters, beside paging, sort and search. */
  filters?: F;
  /** The page sizes offered; the first is the default. */
  pageSizes?: readonly number[];
}

/** Where a list is: page (from 1), page size, sort, search term and filters. */
export interface ListState<F extends FilterKinds = FilterKinds> {
  page: number;
  size: number;
  sort: ListSort;
  search: string;
  filters: FilterValues<F>;
}

/** Options for a change of list state. */
export interface ListNavigation {
  /** Replace the browser history entry instead of adding one (typing, corrections). */
  replaceUrl?: boolean;
}

/** The part of a list query the shared data table drives: paging, sort and search. */
export interface ListQueryControls {
  readonly state: Signal<ListState>;
  /** Whether a search term or a filter narrows the list. */
  readonly narrowed: Signal<boolean>;
  readonly pageSizes: readonly number[];
  setPage(page: number, size?: number, options?: ListNavigation): void;
  setSort(sort: ListSort): void;
  setSearch(search: string): void;
}

/** A list's state, kept in the route's query parameters so a view can be linked, reloaded and gone back to. */
export interface ListQuery<F extends FilterKinds> extends ListQueryControls {
  readonly state: Signal<ListState<F>>;
  /** The API request for the current state. */
  readonly request: Signal<PageQuery & FilterValues<F>>;
  /** Sets one filter (empty clears it) and goes back to the first page. */
  setFilter<K extends keyof F & string>(
    key: K,
    value: FilterValues<F>[K] | string | null | undefined,
  ): void;
}

/** The page sizes a list offers unless it says otherwise. */
export const DEFAULT_PAGE_SIZES: readonly number[] = [25, 50, 100];

/** Reads `field`, `field:asc` or `field:desc`; null when malformed or not allowed. */
export function parseSort(
  value: string | null | undefined,
  sortable: readonly string[],
): ListSort | null {
  if (!value) {
    return null;
  }
  const [field, direction = 'asc', ...rest] = value.split(':');
  if (
    rest.length > 0 ||
    !sortable.includes(field) ||
    (direction !== 'asc' && direction !== 'desc')
  ) {
    return null;
  }
  return { field, direction };
}

/** The sort as the API and the URL write it. */
export function formatSort(sort: ListSort): string {
  return `${sort.field}:${sort.direction}`;
}

function parsePositiveInt(value: string | null): number | null {
  if (value === null || !/^\d+$/.test(value)) {
    return null;
  }
  const number = Number(value);
  return number >= 1 && Number.isSafeInteger(number) ? number : null;
}

function parseFilter(
  kind: FilterKind,
  value: string | number | null | undefined,
): number | string | undefined {
  if (value === null || value === undefined) {
    return undefined;
  }
  if (kind === 'int') {
    return typeof value === 'number'
      ? Number.isSafeInteger(value) && value >= 1
        ? value
        : undefined
      : (parsePositiveInt(value.trim()) ?? undefined);
  }
  const text = String(value).trim();
  return text === '' ? undefined : text;
}

function defaults<F extends FilterKinds>(config: ListQueryConfig<F>) {
  const sortable = config.sortable;
  const sort = parseSort(config.sort, sortable);
  if (!sort) {
    throw new Error(`The default sort '${config.sort}' is not one of the sortable fields.`);
  }
  const pageSizes = config.pageSizes ?? DEFAULT_PAGE_SIZES;
  return { sort, pageSizes, size: pageSizes[0] };
}

/** The list state the URL describes; anything malformed or not allowed falls back to the default. */
export function parseListState<F extends FilterKinds>(
  params: ParamMap,
  config: ListQueryConfig<F>,
): ListState<F> {
  const fallback = defaults(config);
  const size = parsePositiveInt(params.get('size'));
  const filters: Record<string, number | string> = {};
  for (const [key, kind] of Object.entries(config.filters ?? {})) {
    const value = parseFilter(kind, params.get(key));
    if (value !== undefined) {
      filters[key] = value;
    }
  }
  return {
    page: parsePositiveInt(params.get('page')) ?? 1,
    size: size !== null && size <= MAX_PAGE_SIZE ? size : fallback.size,
    sort: parseSort(params.get('sort'), config.sortable) ?? fallback.sort,
    search: (params.get('search') ?? '').trim(),
    filters: filters as FilterValues<F>,
  };
}

/**
 * The query parameters for a state, to merge into the URL: a value at its default is null, so the
 * address only carries what differs (`?page=2&sort=code:desc&sourceId=3`).
 */
export function listQueryParams<F extends FilterKinds>(
  state: ListState<F>,
  config: ListQueryConfig<F>,
): Params {
  const fallback = defaults(config);
  const isDefaultSort =
    state.sort.field === fallback.sort.field && state.sort.direction === fallback.sort.direction;
  const params: Params = {
    page: state.page > 1 ? state.page : null,
    size: state.size !== fallback.size ? state.size : null,
    sort: isDefaultSort ? null : formatSort(state.sort),
    search: state.search !== '' ? state.search : null,
  };
  const filters = state.filters as Record<string, number | string | undefined>;
  for (const key of Object.keys(config.filters ?? {})) {
    params[key] = filters[key] ?? null;
  }
  return params;
}

/** The API request for a state: every filter that is set, the sort as `field:direction`. */
export function toPageRequest<F extends FilterKinds>(
  state: ListState<F>,
): PageQuery & FilterValues<F> {
  return {
    ...state.filters,
    page: state.page,
    size: state.size,
    sort: formatSort(state.sort),
    ...(state.search !== '' ? { search: state.search } : {}),
  };
}

function sameJson(a: unknown, b: unknown): boolean {
  return JSON.stringify(a) === JSON.stringify(b);
}

/**
 * A list screen's state, read from and written to the routed component's query parameters. Call it in
 * an injection context (a field initialiser) of the component the route loads.
 */
export function injectListQuery<F extends FilterKinds = Record<never, FilterKind>>(
  config: ListQueryConfig<F>,
): ListQuery<F> {
  const router = inject(Router);
  const route = inject(ActivatedRoute);
  const { pageSizes } = defaults(config);
  const params = toSignal(route.queryParamMap, { initialValue: route.snapshot.queryParamMap });

  const state = computed(() => parseListState(params(), config), { equal: sameJson });
  const request = computed(() => toPageRequest(state()), { equal: sameJson });
  const narrowed = computed(() => state().search !== '' || Object.keys(state().filters).length > 0);

  const navigate = (next: ListState<F>, options: ListNavigation = {}) => {
    void router.navigate([], {
      relativeTo: route,
      queryParams: listQueryParams(next, config),
      queryParamsHandling: 'merge',
      replaceUrl: options.replaceUrl ?? false,
    });
  };

  return {
    state,
    request,
    narrowed,
    pageSizes,
    setPage(page, size, options) {
      navigate({ ...state(), page: Math.max(1, page), size: size ?? state().size }, options);
    },
    setSort(sort) {
      navigate({ ...state(), sort, page: 1 });
    },
    setSearch(search) {
      const term = search.trim();
      if (term !== state().search) {
        navigate({ ...state(), search: term, page: 1 }, { replaceUrl: true });
      }
    },
    setFilter(key, value) {
      const kind = config.filters?.[key];
      if (!kind) {
        throw new Error(`'${key}' is not a filter of this list.`);
      }
      const filters: Record<string, number | string | undefined> = { ...state().filters };
      filters[key] = parseFilter(kind, value);
      if (filters[key] === undefined) {
        delete filters[key];
      }
      if (!sameJson(filters, state().filters)) {
        navigate({ ...state(), filters: filters as FilterValues<F>, page: 1 });
      }
    },
  };
}
