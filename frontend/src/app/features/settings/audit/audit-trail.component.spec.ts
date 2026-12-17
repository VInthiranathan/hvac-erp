import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, convertToParamMap, Params, provideRouter, Router } from '@angular/router';
import { TranslocoTestingModule } from '@jsverse/transloco';
import { BehaviorSubject, of, throwError } from 'rxjs';
import { vi } from 'vitest';
import { AuditEntry } from '../../../core/models/audit.model';
import { AuditService } from '../../../core/services/audit.service';
import { TenantAdminService } from '../../../core/services/tenant-admin.service';
import { localDayStart } from '../../../core/utils/date.util';
import { AuditTrailComponent, auditRecordLink, auditValueText } from './audit-trail.component';

const entry = (id: number, extra: Partial<AuditEntry> = {}): AuditEntry => ({
  id,
  at: '2026-12-17T09:30:00Z',
  userId: '00000000-0000-0000-0000-000000000001',
  userName: 'admin@example.com',
  entityType: 'Quote',
  entityId: '12',
  action: 'Updated',
  changes: [],
  ...extra,
});

describe('AuditTrailComponent', () => {
  let list: ReturnType<typeof vi.fn>;
  let navigate: ReturnType<typeof vi.spyOn>;

  function setup(params: Params = {}, members$ = of([member('Bianca'), member('Aldo')])) {
    list = vi.fn(() =>
      of({
        items: [
          entry(3, {
            changes: [
              { field: 'discountPercent', recorded: true, old: 5, new: 10 },
              { field: 'installationAddress', recorded: false, old: null, new: null },
              { field: 'isPaid', recorded: true, old: false, new: true },
            ],
          }),
          entry(2, {
            action: 'Created',
            entityType: 'Client',
            entityId: '7',
            userId: null,
            userName: null,
            changes: ['code', 'sourceId', 'fullName', 'email'].map((field) => ({
              field,
              recorded: field !== 'fullName' && field !== 'email',
              old: null,
              new: field === 'code' ? 'C7' : field === 'sourceId' ? 2 : null,
            })),
          }),
          entry(1, { action: 'Exported', entityType: 'Client', entityId: '7' }),
        ],
        total: 3,
        page: 1,
        size: 25,
      }),
    );
    const queryParamMap = new BehaviorSubject(convertToParamMap(params));
    TestBed.configureTestingModule({
      imports: [
        AuditTrailComponent,
        TranslocoTestingModule.forRoot({
          langs: { en: {} },
          translocoConfig: { availableLangs: ['en'], defaultLang: 'en' },
        }),
      ],
      providers: [
        provideRouter([]),
        { provide: AuditService, useValue: { list } },
        { provide: TenantAdminService, useValue: { getMembers: () => members$ } },
        {
          provide: ActivatedRoute,
          useValue: { queryParamMap, snapshot: { queryParamMap: queryParamMap.value } },
        },
      ],
    });
    navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    const fixture = TestBed.createComponent(AuditTrailComponent);
    fixture.detectChanges();
    TestBed.tick();
    fixture.detectChanges();
    const component = fixture.componentInstance as unknown as {
      people(): { userId: string; name: string }[];
      setEntityType(type: string | null): void;
      setDay(key: 'from' | 'to', day: Date | null): void;
    };
    return { fixture, el: fixture.nativeElement as HTMLElement, component };
  }

  function member(name: string) {
    return {
      id: name.length,
      userId: `user-${name}`,
      email: `${name.toLowerCase()}@example.com`,
      displayName: name,
      role: 'Admin' as const,
      allStores: true,
      storeIds: [],
      installerId: null,
      isActive: true,
      isYou: false,
    };
  }

  const navigatedTo = () =>
    (navigate.mock.calls.at(-1) as [unknown[], { queryParams: Params }])[1].queryParams;
  const rows = (el: HTMLElement) => [...el.querySelectorAll('tr.mat-mdc-row')] as HTMLElement[];
  const cells = (row: HTMLElement) =>
    [...row.querySelectorAll('td')].map((td) => td.textContent!.replace(/\s+/g, ' ').trim());
  /** Each change line as its parts (field, values, notes), whatever the spacing between them. */
  const changes = (row: HTMLElement) =>
    [...row.querySelectorAll('.audit__changes li')].map((li) =>
      [...li.children].map((part) => part.textContent!.trim()).join('|'),
    );

  it('opens newest first, with who, which record, the action and what changed', () => {
    const { el } = setup();

    expect(list).toHaveBeenCalledWith({ page: 1, size: 25, sort: 'at:desc' });
    const [updated, created, exported] = rows(el).map(cells);
    expect(updated[1]).toBe('admin@example.com');
    expect(updated[2]).toMatch(/^audit\.entities\.Quote 12\s*open_in_new$/);
    expect(rows(el)[0].querySelector('a.audit__open')?.getAttribute('href')).toBe('/quotes/12');
    expect(updated[3]).toBe('audit.actions.Updated');
    expect(changes(rows(el)[0])).toEqual([
      'discountPercent|5|→|audit.becomes|10',
      'installationAddress|audit.notRecorded',
      'isPaid|audit.no|→|audit.becomes|audit.yes',
    ]);
    // No caller behind it; a client has no screen of its own to open.
    expect(created.slice(1, 3)).toEqual(['audit.system', 'audit.entities.Client 7']);
    expect(exported[4]).toBe('audit.exportedNote');
  });

  it('shows a few changes of a long entry, and all of them on request without leaving the list', () => {
    const { el, fixture } = setup();
    const created = rows(el)[1];
    expect(created.querySelectorAll('.audit__changes li')).toHaveLength(3);

    (created.querySelector('.audit__more') as HTMLButtonElement).click();
    fixture.detectChanges();

    expect(created.querySelectorAll('.audit__changes li')).toHaveLength(4);
    expect(cells(created)[4]).toContain('C7');
    expect(navigate).not.toHaveBeenCalled();
  });

  it('narrows the list to one record when an entry is clicked', () => {
    const { el } = setup({ page: '2' });
    expect(el.querySelector('.audit__record')).toBeNull();

    rows(el)[0].click();
    expect(navigatedTo()).toMatchObject({ entityType: 'Quote', entityId: '12', page: null });
  });

  it("shows one record's history, and every record again", () => {
    const { el } = setup({ entityType: 'Quote', entityId: '12' });

    expect(list).toHaveBeenCalledWith({
      entityType: 'Quote',
      entityId: '12',
      page: 1,
      size: 25,
      sort: 'at:desc',
    });
    (el.querySelector('.audit__record') as HTMLButtonElement).click();
    expect(navigatedTo()).toMatchObject({ entityType: 'Quote', entityId: null });
  });

  it('drops the narrowing to one record when another kind is picked', () => {
    const { component } = setup({ entityType: 'Quote', entityId: '12' });

    component.setEntityType('Repair');
    expect(navigatedTo()).toMatchObject({ entityType: 'Repair', entityId: null });
  });

  it('asks for the picked days as local midnights, the last day included', () => {
    const { component } = setup({ from: '2026-12-01', to: '2026-12-31', action: 'Deleted' });

    expect(list).toHaveBeenCalledWith({
      action: 'Deleted',
      from: localDayStart('2026-12-01'),
      to: localDayStart('2027-01-01'),
      page: 1,
      size: 25,
      sort: 'at:desc',
    });

    component.setDay('to', new Date(2026, 11, 20, 0, 30));
    expect(navigatedTo()).toMatchObject({ to: '2026-12-20', from: '2026-12-01' });
  });

  it('offers the members as people to filter by, and still works without them', () => {
    expect(setup().component.people().map((p) => p.name)).toEqual(['Aldo', 'Bianca']);

    TestBed.resetTestingModule();
    const { component } = setup({}, throwError(() => new Error('offline')));
    expect(component.people()).toEqual([]);
    expect(list).toHaveBeenCalled();
  });
});

describe('auditRecordLink', () => {
  it('opens the records the app has a screen for', () => {
    expect(auditRecordLink(entry(1))).toBe('/quotes/12');
    expect(auditRecordLink(entry(1, { entityType: 'Repair', entityId: '4' }))).toBe('/repairs/4');
    expect(auditRecordLink(entry(1, { entityType: 'ScheduledInstallation', entityId: '5' }))).toBe(
      '/installations/5',
    );
    expect(auditRecordLink(entry(1, { entityType: 'Store', entityId: '2' }))).toBe(
      '/settings/company/stores/2',
    );
  });

  it('offers nothing for other kinds or composite keys', () => {
    expect(auditRecordLink(entry(1, { entityType: 'Client', entityId: '7' }))).toBeNull();
    expect(auditRecordLink(entry(1, { entityType: 'Quote', entityId: '3:4' }))).toBeNull();
  });
});

describe('auditValueText', () => {
  it('writes empty values as a dash and structured ones as JSON', () => {
    expect(auditValueText(null)).toBe('—');
    expect(auditValueText('')).toBe('—');
    expect(auditValueText(12.5)).toBe('12.5');
    expect(auditValueText('Morning')).toBe('Morning');
    expect(auditValueText({ a: [1] })).toBe('{"a":[1]}');
  });
});
