import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, convertToParamMap, ParamMap, Params, Router } from '@angular/router';
import { BehaviorSubject } from 'rxjs';
import { vi } from 'vitest';
import {
  injectListQuery,
  ListQueryConfig,
  listQueryParams,
  parseListState,
  parseSort,
  toPageRequest,
} from './list-query';

const filters = { sourceId: 'int', city: 'text' } as const;
const config: ListQueryConfig<typeof filters> = {
  sort: 'fullName',
  sortable: ['fullName', 'code', 'city'],
  filters,
};

const parse = (params: Params) => parseListState(convertToParamMap(params), config);

const dayFilters = {
  from: 'date',
  to: 'date',
  hasReport: 'bool',
  status: ['Open', 'Closed'],
} as const;
const dayConfig: ListQueryConfig<typeof dayFilters> = {
  sort: 'date:desc',
  sortable: ['date'],
  filters: dayFilters,
};

describe('parseSort', () => {
  it('reads a field with an optional direction', () => {
    expect(parseSort('code', ['code'])).toEqual({ field: 'code', direction: 'asc' });
    expect(parseSort('code:desc', ['code'])).toEqual({ field: 'code', direction: 'desc' });
  });

  it('refuses fields the list does not allow and malformed directions', () => {
    expect(parseSort('taxCode', ['code'])).toBeNull();
    expect(parseSort('code:sideways', ['code'])).toBeNull();
    expect(parseSort('code:asc:x', ['code'])).toBeNull();
    expect(parseSort('', ['code'])).toBeNull();
  });
});

describe('parseListState', () => {
  it('starts on the first page, default size and sort, with nothing narrowing it', () => {
    expect(parse({})).toEqual({
      page: 1,
      size: 25,
      sort: { field: 'fullName', direction: 'asc' },
      search: '',
      filters: {},
    });
  });

  it('reads page, size, sort, search and filters from the URL', () => {
    expect(
      parse({
        page: '3',
        size: '50',
        sort: 'code:desc',
        search: ' rossi ',
        sourceId: '7',
        city: ' Milano ',
      }),
    ).toEqual({
      page: 3,
      size: 50,
      sort: { field: 'code', direction: 'desc' },
      search: 'rossi',
      filters: { sourceId: 7, city: 'Milano' },
    });
  });

  it('falls back to the default for anything malformed or out of range', () => {
    expect(parse({ page: '0', size: '101', sort: 'taxCode', sourceId: 'x', city: '   ' })).toEqual(
      parse({}),
    );
    expect(parse({ page: '-2', size: '2.5', sourceId: '0' })).toEqual(parse({}));
    expect(parse({ page: '99999999999999999999' }).page).toBe(1);
  });

  it('ignores query parameters that are not the list’s', () => {
    expect(parse({ tab: 'x', status: 'Confirmed' })).toEqual(parse({}));
  });

  it('refuses a default sort the list does not allow', () => {
    expect(() => parseListState(convertToParamMap({}), { ...config, sort: 'taxCode' })).toThrow(
      /not one of the sortable/,
    );
  });
});

describe('date and true/false filters', () => {
  const read = (params: Params) => parseListState(convertToParamMap(params), dayConfig).filters;

  it('reads real calendar days and true or false', () => {
    expect(read({ from: '2026-12-01', to: ' 2027-02-28 ', hasReport: 'false' })).toEqual({
      from: '2026-12-01',
      to: '2027-02-28',
      hasReport: false,
    });
    expect(read({ hasReport: 'true' })).toEqual({ hasReport: true });
  });

  it('drops days that do not exist and anything that is not true or false', () => {
    expect(read({ from: '2026-02-30', to: '01/12/2026', hasReport: 'yes' })).toEqual({});
  });

  it('reads a value set filter only when the value is one of the set', () => {
    expect(read({ status: 'Closed' })).toEqual({ status: 'Closed' });
    expect(read({ status: 'closed' })).toEqual({});
  });

  it('writes false to the URL and to the request, not only true', () => {
    const state = parseListState(convertToParamMap({ hasReport: 'false' }), dayConfig);

    expect(listQueryParams(state, dayConfig)).toMatchObject({ hasReport: 'false', from: null });
    expect(toPageRequest(state)).toMatchObject({ hasReport: false });
  });
});

describe('listQueryParams', () => {
  it('leaves defaults out of the URL (null removes them on merge)', () => {
    expect(listQueryParams(parse({}), config)).toEqual({
      page: null,
      size: null,
      sort: null,
      search: null,
      sourceId: null,
      city: null,
    });
  });

  it('writes what differs from the defaults, round-tripping through the parser', () => {
    const state = parse({
      page: '2',
      size: '100',
      sort: 'fullName:desc',
      search: 'pg',
      sourceId: '3',
      city: 'Milano',
    });
    const params = listQueryParams(state, config);

    expect(params).toEqual({
      page: 2,
      size: 100,
      sort: 'fullName:desc',
      search: 'pg',
      sourceId: 3,
      city: 'Milano',
    });
    expect(
      parse(Object.fromEntries(Object.entries(params).map(([k, v]) => [k, String(v)]))),
    ).toEqual(state);
  });
});

describe('toPageRequest', () => {
  it('asks the API for the page with the sort as field:direction and every filter set', () => {
    expect(toPageRequest(parse({ page: '2', search: 'pg', city: 'Milano' }))).toEqual({
      page: 2,
      size: 25,
      sort: 'fullName:asc',
      search: 'pg',
      city: 'Milano',
    });
  });

  it('leaves an empty search out', () => {
    expect(toPageRequest(parse({}))).not.toHaveProperty('search');
  });
});

describe('injectListQuery', () => {
  let params: BehaviorSubject<ParamMap>;
  let navigate: ReturnType<typeof vi.fn>;

  function setup(initial: Params = {}) {
    params = new BehaviorSubject(convertToParamMap(initial));
    navigate = vi.fn(() => Promise.resolve(true));
    const route = { queryParamMap: params, snapshot: { queryParamMap: params.value } };
    TestBed.configureTestingModule({
      providers: [
        { provide: ActivatedRoute, useValue: route },
        { provide: Router, useValue: { navigate } },
      ],
    });
    return { route, query: TestBed.runInInjectionContext(() => injectListQuery(config)) };
  }

  const lastNavigation = () => navigate.mock.calls.at(-1) as [unknown[], Record<string, unknown>];

  it('follows the URL: back, forward and links change the state and the request', () => {
    const { query } = setup({ page: '2' });
    expect(query.request()).toMatchObject({ page: 2, sort: 'fullName:asc' });
    expect(query.narrowed()).toBe(false);

    params.next(convertToParamMap({ search: 'rossi', sourceId: '4' }));

    expect(query.state().page).toBe(1);
    expect(query.request()).toMatchObject({ search: 'rossi', sourceId: 4 });
    expect(query.narrowed()).toBe(true);
  });

  it('keeps the same request object when an unrelated query parameter changes', () => {
    const { query } = setup({ page: '2' });
    const before = query.request();

    params.next(convertToParamMap({ page: '2', tab: 'other' }));

    expect(query.request()).toBe(before);
  });

  it('reads and writes column order separately from paging, sort, search and filters', () => {
    const { route, query } = setup({ page: '2', columns: 'code,fullName', sourceId: '4' });
    const request = query.request();
    expect(query.columnKeys()).toEqual(['code', 'fullName']);
    expect(request).not.toHaveProperty('columns');

    query.setColumnKeys(['fullName']);
    expect(lastNavigation()[1]).toMatchObject({
      relativeTo: route,
      queryParams: { columns: 'fullName' },
      queryParamsHandling: 'merge',
    });

    params.next(convertToParamMap({ page: '2', sourceId: '4', columns: 'fullName' }));
    expect(query.columnKeys()).toEqual(['fullName']);
    expect(query.request()).toBe(request);
    query.setColumnKeys(null);
    expect(lastNavigation()[1]['queryParams']).toEqual({ columns: null });

    params.next(convertToParamMap({ page: '2', sourceId: '4' }));
    expect(query.columnKeys()).toBeNull();
    expect(query.request()).toBe(request);
  });

  it('pages in a new history entry, merged into the route’s query parameters', () => {
    const { route, query } = setup({ search: 'pg' });

    query.setPage(3, 50);

    const [commands, extras] = lastNavigation();
    expect(commands).toEqual([]);
    expect(extras).toEqual({
      relativeTo: route,
      queryParams: { page: 3, size: 50, sort: null, search: 'pg', sourceId: null, city: null },
      queryParamsHandling: 'merge',
      replaceUrl: false,
    });
  });

  it('goes back to the first page on a new sort, search or filter', () => {
    const { query } = setup({ page: '4' });

    query.setSort({ field: 'code', direction: 'desc' });
    expect(lastNavigation()[1]['queryParams']).toMatchObject({ page: null, sort: 'code:desc' });

    query.setSearch('  rossi ');
    expect(lastNavigation()[1]).toMatchObject({
      queryParams: { page: null, search: 'rossi' },
      replaceUrl: true,
    });

    query.setFilter('sourceId', 9);
    expect(lastNavigation()[1]['queryParams']).toMatchObject({ page: null, sourceId: 9 });
  });

  it('clears a filter set to empty, and does not navigate when nothing changes', () => {
    const { query } = setup({ city: 'Milano', search: 'pg' });

    query.setFilter('city', '  ');
    expect(lastNavigation()[1]['queryParams']).toMatchObject({ city: null, search: 'pg' });

    navigate.mockClear();
    query.setFilter('city', ' Milano ');
    query.setSearch('pg ');
    expect(navigate).not.toHaveBeenCalled();
  });

  it('reads an id filter given as text, as a select or a link would', () => {
    const { query } = setup();

    query.setFilter('sourceId', '12');
    expect(lastNavigation()[1]['queryParams']).toMatchObject({ sourceId: 12 });

    query.setFilter('sourceId', 'twelve');
    expect(navigate).toHaveBeenCalledTimes(1);
  });

  it('sets several filters in one navigation, leaving the others', () => {
    const { query } = setup({ city: 'Milano', page: '2' });

    query.setFilters({ sourceId: '5', city: undefined });

    expect(navigate).toHaveBeenCalledTimes(1);
    expect(lastNavigation()[1]['queryParams']).toMatchObject({
      page: null,
      sourceId: 5,
      city: null,
    });
  });

  it('refuses a filter the list does not declare', () => {
    const { query } = setup();

    expect(() => (query.setFilter as (key: string, value: string) => void)('status', 'x')).toThrow(
      /not a filter/,
    );
  });
});
