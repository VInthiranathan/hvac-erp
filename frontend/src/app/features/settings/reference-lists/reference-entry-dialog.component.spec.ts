import { TestBed } from '@angular/core/testing';
import { MAT_DIALOG_DATA, MatDialogRef } from '@angular/material/dialog';
import { HttpErrorResponse } from '@angular/common/http';
import { TranslocoTestingModule } from '@jsverse/transloco';
import { of, throwError } from 'rxjs';
import { vi } from 'vitest';
import { Operator } from '../../../core/models/lookup.model';
import { ReferenceListsService } from '../../../core/services/reference-lists.service';
import { SnackbarService } from '../../../core/services/snackbar.service';
import {
  ReferenceEntryDialogComponent,
  ReferenceEntryDialogData,
} from './reference-entry-dialog.component';
import { REFERENCE_LISTS } from './reference-lists';

const operator: Operator = { id: 5, code: 'OP1', name: 'Anna', extension: 12, active: true };

describe('ReferenceEntryDialogComponent', () => {
  let lists: {
    create: ReturnType<typeof vi.fn>;
    update: ReturnType<typeof vi.fn>;
    delete: ReturnType<typeof vi.fn>;
  };
  let snackbar: { success: ReturnType<typeof vi.fn>; error: ReturnType<typeof vi.fn> };
  let close: ReturnType<typeof vi.fn>;

  function setup(data: ReferenceEntryDialogData) {
    lists = {
      create: vi.fn(() => of(operator)),
      update: vi.fn(() => of(operator)),
      delete: vi.fn(() => of(undefined)),
    };
    snackbar = { success: vi.fn(), error: vi.fn() };
    close = vi.fn();
    TestBed.configureTestingModule({
      imports: [
        ReferenceEntryDialogComponent,
        TranslocoTestingModule.forRoot({
          langs: { en: {} },
          translocoConfig: { availableLangs: ['en'], defaultLang: 'en' },
        }),
      ],
      providers: [
        { provide: MAT_DIALOG_DATA, useValue: data },
        { provide: MatDialogRef, useValue: { close } },
        { provide: ReferenceListsService, useValue: lists },
        { provide: SnackbarService, useValue: snackbar },
      ],
    });
    // The logic under test is form state and the request it sends, not the template.
    return TestBed.createComponent(ReferenceEntryDialogComponent).componentInstance as unknown as {
      form: ReferenceEntryDialogComponent['form'];
      submit(): void;
      remove(): void;
    };
  }

  afterEach(() => vi.restoreAllMocks());

  it('adds an active entry from the list fields', () => {
    const dialog = setup({ config: REFERENCE_LISTS.operators });
    expect(dialog.form.invalid).toBe(true);
    dialog.form.patchValue({ code: ' OP2 ', name: 'Bruno', extension: '7' });

    dialog.submit();

    expect(lists.create).toHaveBeenCalledWith('operators', {
      code: 'OP2',
      name: 'Bruno',
      extension: 7,
      email: null,
      active: true,
    });
    expect(close).toHaveBeenCalledWith('saved');
  });

  it('retires an entry it edits', () => {
    const dialog = setup({ config: REFERENCE_LISTS.operators, entry: operator });
    expect(dialog.form.value['name']).toBe('Anna');
    dialog.form.controls['active'].setValue(false);

    dialog.submit();

    expect(lists.update).toHaveBeenCalledWith(
      'operators',
      5,
      expect.objectContaining({ code: 'OP1', extension: 12, active: false }),
    );
  });

  it('refuses a crew outside 1–99', () => {
    const dialog = setup({ config: REFERENCE_LISTS.installers });
    dialog.form.patchValue({ name: 'Marco', crew: 100 });

    dialog.submit();

    expect(dialog.form.invalid).toBe(true);
    expect(lists.create).not.toHaveBeenCalled();
  });

  it('shows why an entry in use cannot be deleted, and stays open', () => {
    vi.spyOn(window, 'confirm').mockReturnValue(true);
    const dialog = setup({ config: REFERENCE_LISTS.operators, entry: operator });
    lists.delete.mockReturnValue(
      throwError(
        () =>
          new HttpErrorResponse({
            status: 409,
            error: { detail: "'Anna' is named on 2 record(s), so it cannot be deleted." },
          }),
      ),
    );

    dialog.remove();

    expect(lists.delete).toHaveBeenCalledWith('operators', 5);
    expect(snackbar.error).toHaveBeenCalledWith(expect.stringContaining('named on 2 record(s)'));
    expect(close).not.toHaveBeenCalled();
  });
});
