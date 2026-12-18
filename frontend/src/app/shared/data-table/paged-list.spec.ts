import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Observable, of, Subject, throwError } from 'rxjs';
import { vi } from 'vitest';
import { PagedResult } from '../../core/models/paging.model';
import { injectPagedList } from './paged-list';

const page = (n: number, items: string[] = [`row ${n}`]): PagedResult<string> => ({
  items,
  total: 60,
  page: n,
  size: 25,
});

describe('injectPagedList', () => {
  function setup(load: (request: { page: number }) => Observable<PagedResult<string>>) {
    const request = signal({ page: 1 });
    const loader = vi.fn(load);
    const list = TestBed.runInInjectionContext(() => injectPagedList(request, loader));
    return { request, loader, list };
  }

  it('captures search, filters and sort without moving the on-screen page for downloads', () => {
    const initial = { page: 3, size: 25, city: 'Test', search: 'name', sort: 'code:desc' };
    const request = signal(initial);
    const load = vi.fn((r: typeof initial) => of(page(r.page)));
    const list = TestBed.runInInjectionContext(() => injectPagedList(request, load));
    TestBed.tick();
    const download = list.exportLoader!();
    request.set({ ...initial, city: 'Other' });
    download(1).subscribe();
    expect(load).toHaveBeenLastCalledWith({ ...initial, page: 1, size: 100 });
    expect(list.result()?.page).toBe(3);
  });

  it('loads the first page, then a page per request change', () => {
    const { request, loader, list } = setup((r) => of(page(r.page)));
    expect(list.loading()).toBe(true);

    TestBed.tick();
    expect(loader).toHaveBeenCalledWith({ page: 1 });
    expect(list.result()).toEqual(page(1));
    expect(list.loading()).toBe(false);

    request.set({ page: 2 });
    TestBed.tick();
    expect(loader).toHaveBeenLastCalledWith({ page: 2 });
    expect(list.result()?.page).toBe(2);
  });

  it('keeps the last page while the next one loads, and drops an answer a newer request overtook', () => {
    const answers = new Map<number, Subject<PagedResult<string>>>();
    const { request, list } = setup((r) => {
      const answer = new Subject<PagedResult<string>>();
      answers.set(r.page, answer);
      return answer;
    });
    TestBed.tick();
    answers.get(1)!.next(page(1));

    request.set({ page: 2 });
    TestBed.tick();
    expect([list.loading(), list.result()?.page]).toEqual([true, 1]);

    request.set({ page: 3 });
    TestBed.tick();
    answers.get(2)!.next(page(2));
    expect([list.loading(), list.result()?.page]).toEqual([true, 1]);

    answers.get(3)!.next(page(3));
    expect([list.loading(), list.result()?.page]).toEqual([false, 3]);
  });

  it('reports a failed load, keeps listening, and loads again on reload', () => {
    let fail = true;
    const { request, loader, list } = setup((r) =>
      fail ? throwError(() => new Error('503')) : of(page(r.page)),
    );
    TestBed.tick();
    expect([list.failed(), list.loading(), list.result()]).toEqual([true, false, undefined]);

    fail = false;
    list.reload();
    expect([list.failed(), list.loading()]).toEqual([false, false]);
    expect(list.result()).toEqual(page(1));

    request.set({ page: 2 });
    TestBed.tick();
    expect(list.result()?.page).toBe(2);
    expect(loader).toHaveBeenCalledTimes(3);
  });

  it('reloads the same request after a change elsewhere', () => {
    const { loader, list } = setup((r) => of(page(r.page)));
    TestBed.tick();

    list.reload();

    expect(loader).toHaveBeenCalledTimes(2);
    expect(loader).toHaveBeenLastCalledWith({ page: 1 });
  });
});
