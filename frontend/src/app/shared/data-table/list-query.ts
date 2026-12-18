import { computed, effect, inject, Signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { ActivatedRoute, convertToParamMap, ParamMap, Params, Router } from '@angular/router';
import { map } from 'rxjs';
import { LIST_VIEW_SCOPE, ListViews, ViewParams } from './list-views';
import { MAX_PAGE_SIZE, PageQuery } from '../../core/models/paging.model';

/** A list's sort: an API sort field and a direction. */
export interface ListSort {
  field: string;
  direction: 'asc' | 'desc';
}

/**
 * How a filter reads from the URL: a positive whole number (an id), trimmed text, a calendar day
 * (`yyyy-MM-dd`), `true` / `false`, or one of a fixed set of values (a status, a type).
 */
export type FilterKind = 'int' | 'text' | 'date' | 'bool' | readonly string[];

/** A list's filters, by name. */
export type FilterKinds = Record<string, FilterKind>;

/** The values of a list's filters; a filter not set is absent. */
export type FilterValues<F extends FilterKinds> = {
  [K in keyof F]?: F[K] extends 'int'
    ? number
    : F[K] extends 'bool'
      ? boolean
      : F[K] extends readonly (infer V extends string)[]
        ? V
        : string;
};

/** A value given to a filter: its own type, or the text a control or the URL holds. */
export type FilterInput<F extends FilterKinds, K extends keyof F> =
  FilterValues<F>[K] | string | null | undefined;

/** What a list screen declares about its URL state. */
export interface ListQueryConfig<F extends FilterKinds> {
  /** Stable identifier for saved views, unique across the application. */
  viewId?: string;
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
  readonly views?: ListViews;
  /** Optional ordered list of visible wide column ids, independent of the API request. */
  readonly columnKeys: Signal<readonly string[] | null>;
  /** Whether a search term or a filter narrows the list. */
  readonly narrowed: Signal<boolean>;
  readonly pageSizes: readonly number[];
  setPage(page: number, size?: number, options?: ListNavigation): void;
  setSort(sort: ListSort): void;
  setSearch(search: string): void;
  /** Change only the columns in the URL (null restores the default layout). */
  setColumnKeys(keys: readonly string[] | null): void;
}

/** New values for some of a list's filters; empty clears one. */
export type FilterUpdate<F extends FilterKinds> = { [K in keyof F & string]?: FilterInput<F, K> };

/** A list's state, kept in the route's query parameters so a view can be linked, reloaded and gone back to. */
export interface ListQuery<F extends FilterKinds> extends ListQueryControls {
  readonly state: Signal<ListState<F>>;
  /** The API request for the current state. */
  readonly request: Signal<PageQuery & FilterValues<F>>;
  /** Sets one filter (empty clears it) and goes back to the first page. */
  setFilter<K extends keyof F & string>(key: K, value: FilterInput<F, K>): void;
  /** Sets several filters in one step (one history entry, one request); the others stay. */
  setFilters(values: FilterUpdate<F>): void;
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

/** A real calendar day written `yyyy-MM-dd`, or null. */
function parseDay(value: string): string | null {
  const match = /^(\d{4})-(\d{2})-(\d{2})$/.exec(value);
  if (!match) {
    return null;
  }
  const [year, month, day] = match.slice(1).map(Number);
  const date = new Date(year, month - 1, day);
  return date.getFullYear() === year && date.getMonth() === month - 1 && date.getDate() === day
    ? value
    : null;
}

function parseFilter(
  kind: FilterKind,
  value: string | number | boolean | null | undefined,
): number | string | boolean | undefined {
  if (value === null || value === undefined) {
    return undefined;
  }
  if (kind === 'bool') {
    if (typeof value === 'boolean') {
      return value;
    }
    const text = String(value).trim();
    return text === 'true' ? true : text === 'false' ? false : undefined;
  }
  if (typeof value === 'boolean') {
    return undefined;
  }
  if (Array.isArray(kind)) {
    const text = String(value).trim();
    return kind.includes(text) ? text : undefined;
  }
  if (kind === 'date') {
    return parseDay(String(value).trim()) ?? undefined;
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
  const filters: Record<string, number | string | boolean> = {};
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
  const filters = state.filters as Record<string, number | string | boolean | undefined>;
  for (const key of Object.keys(config.filters ?? {})) {
    const value = filters[key];
    params[key] = value === undefined ? null : typeof value === 'boolean' ? String(value) : value;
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
  const scope = inject(LIST_VIEW_SCOPE, { optional: true });
  // Reparse even locally saved values. Only declared query keys can reach the URL or API.
  const validated = (saved: ViewParams): Params => ({
    ...listQueryParams(parseListState(convertToParamMap(saved), config), config),
    columns: saved['columns'] || null,
  });
  const capture = (): ViewParams => {
    const query = { ...listQueryParams(state(), config), columns: columnKeys()?.join(',') };
    return Object.fromEntries(
      Object.entries(query)
        .filter(([, value]) => value != null)
        .map(([key, value]) => [key, String(value)]),
    );
  };
  const apply = (saved: ViewParams, replaceUrl = false) => {
    void router.navigate([], {
      relativeTo: route,
      queryParamsHandling: 'merge',
      queryParams: validated(saved),
      replaceUrl,
    });
  };
  const views =
    config.viewId && scope?.() ? new ListViews(scope, config.viewId, capture, apply) : undefined;
  const initial = route.snapshot.queryParamMap;
  const last =
    views && !initial.keys.length && router.currentNavigation()?.trigger !== 'popstate'
      ? views.last()
      : null;
  // Seed the first request with the restored view, avoiding a fetch of the unfiltered first page.
  const restored = last ? convertToParamMap(last) : null;
  const params = toSignal(
    route.queryParamMap.pipe(
      map((value, i) => (i === 0 && restored && !value.keys.length ? restored : value)),
    ),
    { initialValue: restored ?? initial },
  );

  const state = computed(() => parseListState(params(), config), { equal: sameJson });
  const request = computed(() => toPageRequest(state()), { equal: sameJson });
  const narrowed = computed(() => state().search !== '' || Object.keys(state().filters).length > 0);
  const columnKeys = computed(() => params().get('columns')?.split(',') ?? null, {
    equal: sameJson,
  });

  if (views) {
    effect(() => views.remember());
    if (last && Object.keys(capture()).length) {
      // Let the activating navigation finish before replacing its bare URL.
      queueMicrotask(() => {
        if (params() === restored && views.active()) apply(last, true);
      });
    }
  }

  const navigate = (next: ListState<F>, options: ListNavigation = {}) => {
    void router.navigate([], {
      relativeTo: route,
      queryParams: listQueryParams(next, config),
      queryParamsHandling: 'merge',
      replaceUrl: options.replaceUrl ?? false,
    });
  };

  const setFilters = (values: FilterUpdate<F>) => {
    const filters: Record<string, number | string | boolean | undefined> = { ...state().filters };
    for (const [key, value] of Object.entries(values)) {
      const kind = config.filters?.[key];
      if (!kind) {
        throw new Error(`'${key}' is not a filter of this list.`);
      }
      const parsed = parseFilter(kind, value as string | number | boolean | null | undefined);
      if (parsed === undefined) {
        delete filters[key];
      } else {
        filters[key] = parsed;
      }
    }
    if (!sameJson(filters, state().filters)) {
      navigate({ ...state(), filters: filters as FilterValues<F>, page: 1 });
    }
  };

  return {
    state,
    request,
    narrowed,
    views,
    pageSizes,
    columnKeys,
    setColumnKeys(keys) {
      if (!sameJson(keys, columnKeys())) {
        void router.navigate([], {
          relativeTo: route,
          queryParams: { columns: keys?.join(',') ?? null },
          queryParamsHandling: 'merge',
        });
      }
    },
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
      setFilters({ [key]: value } as FilterUpdate<F>);
    },
    setFilters,
  };
}
