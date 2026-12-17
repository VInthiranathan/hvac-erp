import { TestBed } from '@angular/core/testing';
import { ActivatedRoute } from '@angular/router';
import { MatDialog } from '@angular/material/dialog';
import { TranslocoTestingModule } from '@jsverse/transloco';
import { of } from 'rxjs';
import { vi } from 'vitest';
import { InstallerAdmin } from '../../../core/models/reference-data.model';
import { ReferenceDataService } from '../../../core/services/reference-data.service';
import { SnackbarService } from '../../../core/services/snackbar.service';
import { ReferenceDataComponent } from './reference-data.component';
import { ReferenceFormDialogComponent } from './reference-form-dialog.component';

const rows: InstallerAdmin[] = [
  { id: 1, name: 'Aldo Neri', mobile: '333 111', email: null, department: 'Field', crew: 2, active: true, inUse: true },
  { id: 2, name: 'Bruno Bassi', mobile: null, email: null, department: null, crew: null, active: false, inUse: false },
];

describe('ReferenceDataComponent', () => {
  function setup(afterClosed = false) {
    const list = vi.fn(() => of(rows));
    const open = vi.fn(() => ({ afterClosed: () => of(afterClosed) }));
    TestBed.configureTestingModule({
      imports: [
        ReferenceDataComponent,
        TranslocoTestingModule.forRoot({
          langs: { en: { admin: { referenceData: { crewLabel: 'Crew {{crew}}', noCrew: 'No crew' } } } },
          translocoConfig: { availableLangs: ['en'], defaultLang: 'en' },
        }),
      ],
      providers: [
        { provide: ActivatedRoute, useValue: { snapshot: { data: { list: 'installers' } } } },
        { provide: ReferenceDataService, useValue: { list } },
        { provide: SnackbarService, useValue: { success: vi.fn(), error: vi.fn() } },
      ],
    });
    TestBed.overrideProvider(MatDialog, { useValue: { open } });
    const fixture = TestBed.createComponent(ReferenceDataComponent);
    fixture.detectChanges();
    return { fixture, element: fixture.nativeElement as HTMLElement, list, open };
  }

  it("lists the route's rows with their details and status", () => {
    const { element, list } = setup();

    expect(list).toHaveBeenCalledWith('installers');
    const cells = [...element.querySelectorAll('tr.mat-mdc-row')].map((row) =>
      [...row.querySelectorAll('td')].map((td) => td.textContent!.trim()),
    );
    expect(cells).toEqual([
      ['Aldo Neri', 'Crew 2 · 333 111 · Field', 'admin.active'],
      ['Bruno Bassi', 'No crew', 'admin.inactive'],
    ]);
  });

  it('opens a row in the dialog and reloads once it saved', () => {
    const { element, list, open } = setup(true);

    (element.querySelector('tr.mat-mdc-row') as HTMLElement).click();

    expect(open).toHaveBeenCalledWith(ReferenceFormDialogComponent, expect.objectContaining({
      data: expect.objectContaining({ row: rows[0] }),
    }));
    expect(list).toHaveBeenCalledTimes(2);
  });
});
