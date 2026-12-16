import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, convertToParamMap, Params, Router } from '@angular/router';
import { TranslocoTestingModule } from '@jsverse/transloco';
import { BehaviorSubject, of } from 'rxjs';
import { vi } from 'vitest';
import { RepairListItem } from '../../../core/models/repair.model';
import { RepairsService } from '../../../core/services/repairs.service';
import { RepairsListComponent } from './repairs-list.component';

const repair = (id: number, extra: Partial<RepairListItem> = {}): RepairListItem => ({
  id,
  type: 'Repair',
  status: 'New',
  clientId: 1,
  clientName: 'Bianchi',
  description: 'Leak',
  urgent: false,
  insertedAt: '2026-12-01T10:00:00Z',
  total: 80,
  ...extra,
});

describe('RepairsListComponent', () => {
  let list: ReturnType<typeof vi.fn>;
  let navigate: ReturnType<typeof vi.fn>;

  function setup(params: Params = {}) {
    list = vi.fn(() =>
      of({
        items: [repair(7, { urgent: true, brand: 'Daikin', status: 'Closed' }), repair(6)],
        total: 2,
        page: 1,
        size: 25,
      }),
    );
    navigate = vi.fn(() => Promise.resolve(true));
    const queryParamMap = new BehaviorSubject(convertToParamMap(params));
    TestBed.configureTestingModule({
      imports: [
        RepairsListComponent,
        TranslocoTestingModule.forRoot({
          langs: { en: {} },
          translocoConfig: { availableLangs: ['en'], defaultLang: 'en' },
        }),
      ],
      providers: [
        { provide: RepairsService, useValue: { list } },
        {
          provide: ActivatedRoute,
          useValue: { queryParamMap, snapshot: { queryParamMap: queryParamMap.value } },
        },
        { provide: Router, useValue: { navigate } },
      ],
    });
    const fixture = TestBed.createComponent(RepairsListComponent);
    fixture.detectChanges();
    TestBed.tick();
    fixture.detectChanges();
    const component = fixture.componentInstance as unknown as {
      query: { setFilter(key: string, value: unknown): void };
    };
    return { el: fixture.nativeElement as HTMLElement, component };
  }

  const navigatedTo = () =>
    (navigate.mock.calls.at(-1) as [unknown[], { queryParams: Params }])[1].queryParams;

  it('opens newest first, flagging urgent ones and showing the brand or a dash', () => {
    const { el } = setup();

    expect(list).toHaveBeenCalledWith({ page: 1, size: 25, sort: 'insertedAt:desc' });
    const rows = [...el.querySelectorAll('tr.mat-mdc-row')];
    expect(rows[0].querySelector('.repairs__urgent-icon')).not.toBeNull();
    expect(rows[1].querySelector('.repairs__urgent-icon')).toBeNull();
    expect(rows.map((r) => r.querySelectorAll('td')[2].textContent!.trim())).toEqual([
      'Daikin',
      '-',
    ]);
    expect(rows[0].querySelector('mat-chip')!.className).toContain('status-chip--closed');
  });

  it('asks for the status, type and urgency the URL describes', () => {
    setup({ status: 'InProgress', type: 'Revision', urgent: 'false', sort: 'total:desc' });

    expect(list).toHaveBeenCalledWith({
      status: 'InProgress',
      type: 'Revision',
      urgent: false,
      page: 1,
      size: 25,
      sort: 'total:desc',
    });
  });

  it('filters through the URL from the first page, and opens a repair', () => {
    const { el, component } = setup({ page: '3' });

    component.query.setFilter('urgent', true);
    expect(navigatedTo()).toMatchObject({ page: null, urgent: 'true' });

    component.query.setFilter('type', 'Revision');
    expect(navigatedTo()).toMatchObject({ page: null, type: 'Revision' });

    (el.querySelector('tr.mat-mdc-row') as HTMLElement).click();
    expect(navigate).toHaveBeenLastCalledWith(['/repairs', 7]);
  });
});
