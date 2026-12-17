import { TestBed } from '@angular/core/testing';
import { MAT_DIALOG_DATA, MatDialogRef } from '@angular/material/dialog';
import { TranslocoTestingModule } from '@jsverse/transloco';
import { of } from 'rxjs';
import { vi } from 'vitest';
import { InstallerAdmin, ReferenceRow } from '../../../core/models/reference-data.model';
import { ReferenceDataService } from '../../../core/services/reference-data.service';
import { SnackbarService } from '../../../core/services/snackbar.service';
import { REFERENCE_LISTS } from './reference-data.config';
import { ReferenceFormDialogComponent } from './reference-form-dialog.component';

const installer: InstallerAdmin = {
  id: 4,
  name: 'Aldo Neri',
  mobile: '333 111',
  email: null,
  department: null,
  crew: 2,
  active: true,
  inUse: false,
};

describe('ReferenceFormDialogComponent', () => {
  let service: { create: ReturnType<typeof vi.fn>; update: ReturnType<typeof vi.fn>; delete: ReturnType<typeof vi.fn> };
  let close: ReturnType<typeof vi.fn>;

  afterEach(() => vi.restoreAllMocks());

  function setup(row?: ReferenceRow, list = REFERENCE_LISTS.installers) {
    service = {
      create: vi.fn(() => of({})),
      update: vi.fn(() => of({})),
      delete: vi.fn(() => of(undefined)),
    };
    close = vi.fn();
    TestBed.configureTestingModule({
      imports: [
        ReferenceFormDialogComponent,
        TranslocoTestingModule.forRoot({
          langs: { en: {} },
          translocoConfig: { availableLangs: ['en'], defaultLang: 'en' },
        }),
      ],
      providers: [
        { provide: MatDialogRef, useValue: { close } },
        { provide: MAT_DIALOG_DATA, useValue: { list, row } },
        { provide: ReferenceDataService, useValue: service },
        { provide: SnackbarService, useValue: { success: vi.fn(), error: vi.fn() } },
      ],
    });
    const fixture = TestBed.createComponent(ReferenceFormDialogComponent);
    fixture.detectChanges();
    const element = fixture.nativeElement as HTMLElement;
    // The inputs follow the list's fields, in order.
    const input = (key: string) =>
      element.querySelectorAll('input[matinput]')[list.fields.findIndex((field) => field.key === key)] as HTMLInputElement;
    const type = (key: string, value: string) => {
      input(key).value = value;
      input(key).dispatchEvent(new Event('input'));
      fixture.detectChanges();
    };
    const submit = () => {
      element.querySelector('form')!.dispatchEvent(new Event('submit'));
      fixture.detectChanges();
    };
    return { fixture, element, input, type, submit };
  }

  it('shows one input per field of the list and adds a trimmed row, numbers as numbers', () => {
    const { element, type, submit } = setup();

    expect(element.querySelectorAll('input[matinput]').length).toBe(5);
    type('name', '  Bruno Neri ');
    type('crew', '3');
    type('department', '   ');
    submit();

    expect(service.create).toHaveBeenCalledWith('installers', {
      name: 'Bruno Neri',
      crew: 3,
      department: null,
      mobile: null,
      email: null,
      active: true,
    });
    expect(close).toHaveBeenCalledWith(true);
  });

  it('refuses a crew outside 1–999 and a missing name', () => {
    const { type, submit } = setup();

    type('name', 'Bruno');
    type('crew', '1000');
    submit();
    type('crew', '');
    type('name', '');
    submit();

    expect(service.create).not.toHaveBeenCalled();
  });

  it('edits the row, deactivating it', () => {
    const { element, submit, fixture } = setup(installer);

    (element.querySelector('mat-slide-toggle button') as HTMLButtonElement).click();
    fixture.detectChanges();
    submit();

    expect(service.update).toHaveBeenCalledWith('installers', 4, expect.objectContaining({ name: 'Aldo Neri', crew: 2, active: false }));
    expect(close).toHaveBeenCalledWith(true);
  });

  it('deletes a row nothing names only once confirmed', () => {
    const { element } = setup(installer);
    const confirm = vi.spyOn(window, 'confirm').mockReturnValue(false);
    const deleteButton = element.querySelector('.reference-dialog__delete') as HTMLButtonElement;

    deleteButton.click();
    expect(service.delete).not.toHaveBeenCalled();

    confirm.mockReturnValue(true);
    deleteButton.click();
    expect(service.delete).toHaveBeenCalledWith('installers', 4);
    expect(close).toHaveBeenCalledWith(true);
  });

  it('offers no delete for a row records name', () => {
    const { element } = setup({ ...installer, inUse: true });

    expect(element.querySelector('.reference-dialog__delete')).toBeNull();
    expect(element.textContent).toContain('admin.referenceData.inUse');
  });

  it('sends a client source to its own API list', () => {
    const { type, submit } = setup(undefined, REFERENCE_LISTS.clientSources);

    type('description', 'Radio');
    submit();

    expect(service.create).toHaveBeenCalledWith('client-sources', { description: 'Radio', active: true });
  });
});
