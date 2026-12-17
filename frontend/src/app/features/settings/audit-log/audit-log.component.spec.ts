import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, convertToParamMap, Params, Router } from '@angular/router';
import { TranslocoTestingModule } from '@jsverse/transloco';
import { BehaviorSubject, of } from 'rxjs';
import { vi } from 'vitest';
import { AuditEntry } from '../../../core/models/audit.model';
import { AuditLogService } from '../../../core/services/audit-log.service';
import { AuditLogComponent } from './audit-log.component';

const entry = (id: number, extra: Partial<AuditEntry> = {}): AuditEntry => ({
  id,
  at: '2026-12-17T09:30:00Z',
  userName: 'admin@example.test',
  entity: 'Product',
  entityKey: String(id),
  action: 'Updated',
  changes: {},
  ...extra,
});

describe('AuditLogComponent', () => {
  let list: ReturnType<typeof vi.fn>;
  let navigate: ReturnType<typeof vi.fn>;

  function setup(params: Params = {}, items: AuditEntry[] = [entry(1)]) {
    list = vi.fn(() => of({ items, total: items.length, page: 1, size: 25 }));
    navigate = vi.fn(() => Promise.resolve(true));
    const queryParamMap = new BehaviorSubject(convertToParamMap(params));
    TestBed.configureTestingModule({
      imports: [
        AuditLogComponent,
        TranslocoTestingModule.forRoot({
          langs: { en: { auditLog: { changed: 'changed', more: '+{{count}} more' } } },
          translocoConfig: { availableLangs: ['en'], defaultLang: 'en' },
        }),
      ],
      providers: [
        { provide: AuditLogService, useValue: { list } },
        {
          provide: ActivatedRoute,
          useValue: { queryParamMap, snapshot: { queryParamMap: queryParamMap.value } },
        },
        { provide: Router, useValue: { navigate } },
      ],
    });
    const fixture = TestBed.createComponent(AuditLogComponent);
    fixture.detectChanges();
    TestBed.tick();
    fixture.detectChanges();
    const component = fixture.componentInstance as unknown as {
      setEntity(entity: string | null): void;
      setAction(action: string | null): void;
      setKey(event: Event): void;
    };
    return { fixture, component, el: fixture.nativeElement as HTMLElement };
  }

  const navigatedTo = () =>
    (navigate.mock.calls.at(-1) as [unknown[], { queryParams: Params }])[1].queryParams;

  it('opens newest first when the URL says nothing', () => {
    setup();

    expect(list).toHaveBeenCalledWith({ page: 1, size: 25, sort: 'at:desc' });
  });

  it('asks for the entity, action and key the URL names, ignoring unknown ones', () => {
    setup({ entity: 'Client', action: 'Deleted', entityKey: '42', search: 'mario' });
    expect(list).toHaveBeenLastCalledWith({
      entity: 'Client',
      action: 'Deleted',
      entityKey: '42',
      search: 'mario',
      page: 1,
      size: 25,
      sort: 'at:desc',
    });

    TestBed.resetTestingModule();
    setup({ entity: 'Nope', action: 'Exploded' });
    expect(list).toHaveBeenLastCalledWith({ page: 1, size: 25, sort: 'at:desc' });
  });

  it('filters through the URL, from the first page', () => {
    const { component } = setup({ page: '3' });

    component.setEntity('Product');
    expect(navigatedTo()).toMatchObject({ page: null, entity: 'Product' });

    component.setAction('Created');
    expect(navigatedTo()).toMatchObject({ page: null, action: 'Created' });

    const input = document.createElement('input');
    input.value = ' 7 ';
    component.setKey({ target: input } as unknown as Event);
    expect(navigatedTo()).toMatchObject({ page: null, entityKey: '7' });
  });

  it('shows the first changes of an entry and folds the rest', () => {
    const { el } = setup({}, [
      entry(1, {
        changes: {
          Price: { old: 50, new: 65 },
          ApiKeyProtected: { changed: true },
          Name: { old: 'A', new: 'B' },
          Code: { old: 'X', new: 'Y' },
          Notes: { new: 'n' },
        },
      }),
    ]);

    const lines = [...el.querySelectorAll('.audit-log__changes li')].map((li) =>
      li.textContent!.trim(),
    );
    expect(lines).toEqual([
      'Price: 50 → 65',
      'Api key protected: changed',
      'Name: A → B',
      '+2 more',
    ]);
  });

  it("says that a client's data was exported, an export changing nothing", () => {
    const { el } = setup({}, [entry(1, { entity: 'Client', action: 'Exported', changes: {} })]);

    const lines = [...el.querySelectorAll('.audit-log__changes li')].map((li) =>
      li.textContent!.trim(),
    );
    expect(lines).toEqual(['auditLog.exported']);
    expect(el.querySelector('mat-chip')!.className).toContain('status-chip--recalled');
  });
});
