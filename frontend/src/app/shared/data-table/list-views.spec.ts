import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, convertToParamMap, Params, Router } from '@angular/router';
import { BehaviorSubject } from 'rxjs';
import { vi } from 'vitest';
import { injectListQuery } from './list-query';
import { LIST_VIEW_SCOPE, ListViews } from './list-views';

describe('list views', () => {
  const owner = signal<string | null>('user:1:2');
  const navigate = vi.fn();
  const config = {
    viewId: 'repairs',
    sort: 'insertedAt:desc',
    sortable: ['insertedAt', 'total'],
    filters: { urgent: 'bool', status: ['Open', 'Closed'] },
  } as const;

  beforeEach(() => {
    owner.set('user:1:2');
    navigate.mockClear();
    localStorage.clear();
    sessionStorage.clear();
  });
  afterEach(() => {
    vi.restoreAllMocks();
    localStorage.clear();
    sessionStorage.clear();
  });

  function setup(initial: Params, trigger = 'imperative') {
    const params = new BehaviorSubject(convertToParamMap(initial));
    TestBed.configureTestingModule({
      providers: [
        { provide: LIST_VIEW_SCOPE, useValue: owner },
        { provide: Router, useValue: { navigate, currentNavigation: () => ({ trigger }) } },
        {
          provide: ActivatedRoute,
          useValue: { queryParamMap: params, snapshot: { queryParamMap: params.value } },
        },
      ],
    });
    const query = TestBed.runInInjectionContext(() => injectListQuery(config));
    TestBed.tick();
    return { query, params };
  }

  it('saves only declared parameters, then applies the entire view in one navigation', () => {
    const { query, params } = setup({
      search: ' test ',
      urgent: 'false',
      page: '3',
      size: '50',
      sort: 'total',
      columns: 'total,client',
      token: 'unrelated',
    });
    const views = query.views!;
    expect(views.save('  Team  ')).toBe(true);
    expect(views.save('team')).toBe(false);
    expect(views.save(' ')).toBe(false);
    expect(views.names()).toEqual(['Team']);
    expect(localStorage.getItem(localStorage.key(0)!)).not.toContain('unrelated');
    params.next(convertToParamMap({ status: 'Closed' }));
    views.apply('Team');
    expect(navigate).toHaveBeenCalledOnce();
    expect(navigate.mock.calls[0][1].queryParams).toEqual({
      search: 'test',
      urgent: 'false',
      status: null,
      page: 3,
      size: 50,
      sort: 'total:asc',
      columns: 'total,client',
    });
    views.apply();
    expect(Object.values(navigate.mock.calls[1][1].queryParams).every((v) => v === null)).toBe(
      true,
    );
    views.remove('Team');
    expect(views.names()).toEqual([]);
    expect(localStorage.length).toBe(0);
  });

  it('keeps named and recent views isolated by member, company, store and list', () => {
    const make = (list = 'clients') => new ListViews(owner, list, () => ({ page: '4' }), navigate);
    const first = make();
    first.save('Mine');
    first.remember();
    expect(make().names()).toEqual(['Mine']);
    expect(make('quotes').names()).toEqual([]);
    for (const id of ['other:1:2', 'user:2:2', 'user:1:3']) {
      owner.set(id);
      expect(make().names()).toEqual([]);
      expect(make().last()).toBeNull();
      first.apply('Mine');
      expect(first.save('New')).toBe(false);
      expect(navigate).not.toHaveBeenCalled();
    }
  });

  it('uses the last view on first load, revalidates it and replaces the bare URL', async () => {
    new ListViews(
      owner,
      'repairs',
      () => ({
        page: '3',
        status: 'Bogus',
        sort: 'other',
        urgent: 'false',
        columns: 'total',
        extra: 'bad',
      }),
      navigate,
    ).remember();
    const { query, params } = setup({});
    const first = query.request();
    expect(first).toEqual({ page: 3, size: 25, sort: 'insertedAt:desc', urgent: false });
    expect(query.columnKeys()).toEqual(['total']);
    await Promise.resolve();
    expect(navigate.mock.calls[0][1]).toMatchObject({
      replaceUrl: true,
      queryParams: { page: 3, status: null, sort: null, urgent: 'false', columns: 'total' },
    });
    expect(navigate.mock.calls[0][1].queryParams).not.toHaveProperty('extra');
    params.next(convertToParamMap({ page: '3', urgent: 'false', columns: 'total' }));
    expect(query.request()).toBe(first);
    params.next(convertToParamMap({}));
    TestBed.tick();
    expect(query.state().page).toBe(1);
    expect(sessionStorage.length).toBe(0);
  });

  it('respects explicit links and Back even when a previous view is remembered', () => {
    new ListViews(owner, 'repairs', () => ({ page: '4' }), navigate).remember();
    expect(setup({ status: 'Open' }).query.request()).toMatchObject({ page: 1, status: 'Open' });
    TestBed.resetTestingModule();
    expect(setup({}, 'popstate').query.request().page).toBe(1);
    expect(navigate).not.toHaveBeenCalled();
  });

  it('ignores malformed data and keeps the UI honest when storage is unavailable', () => {
    const views = new ListViews(owner, 'clients', () => ({}), navigate);
    views.save('First');
    localStorage.setItem(localStorage.key(0)!, '[{"name":"bad","params":{"page":[]}}]');
    const clean = new ListViews(owner, 'clients', () => ({}), navigate);
    expect(clean.names()).toEqual([]);
    vi.spyOn(Storage.prototype, 'setItem').mockImplementation(() => {
      throw new Error('quota');
    });
    expect(clean.save('Second')).toBe(false);
    expect(clean.error()).toBe('table.viewsUnavailable');
    expect(clean.names()).toEqual([]);
  });

  it('does not remember views without a resolved membership', () => {
    owner.set(null);
    expect(setup({ search: 'test' }).query.views).toBeUndefined();
    expect(sessionStorage.length).toBe(0);
  });
});
