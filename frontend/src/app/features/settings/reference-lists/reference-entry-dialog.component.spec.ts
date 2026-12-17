import { TestBed } from '@angular/core/testing';
import { MAT_DIALOG_DATA, MatDialogRef } from '@angular/material/dialog';
import { HttpErrorResponse } from '@angular/common/http';
import { TranslocoTestingModule } from '@jsverse/transloco';
import { of, throwError } from 'rxjs';
import { vi } from 'vitest';
import { ExtraType, Operator, ServiceItem } from '../../../core/models/lookup.model';
import { PriceListAdmin } from '../../../core/models/catalogue.model';
import { LookupsService } from '../../../core/services/lookups.service';
import { ReferenceListsService } from '../../../core/services/reference-lists.service';
import { SnackbarService } from '../../../core/services/snackbar.service';
import {
  ReferenceEntryDialogComponent,
  ReferenceEntryDialogData,
} from './reference-entry-dialog.component';
import { REFERENCE_LISTS } from './reference-lists';

const operator: Operator = { id: 5, code: 'OP1', name: 'Anna', extension: 12, active: true };
const engineRow: ServiceItem = {
  id: 7,
  code: 'BASE_SYSTEM_1',
  name: 'Single split',
  price: 400,
  active: true,
};
const wiring: ExtraType = {
  id: 3,
  code: 'WIRING',
  label: 'Wiring',
  defaultPrice: 20,
  quantityBased: true,
  excludedFromVat: false,
  sortOrder: 1,
  active: true,
};
const retail: PriceListAdmin = {
  id: 4,
  description: 'Retail',
  vat: 22,
  markup: 30,
  initialDiscount: 0,
  transportFee: 0,
  wasteDisposalFee: 0,
  depositFee: 0,
  coversExternalCode: false,
  discountTiers: [10, 5],
  products: 2,
};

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
        {
          provide: LookupsService,
          useValue: { getProductTypes: () => of([{ id: 1, name: 'Split' }]) },
        },
      ],
    });
    // The logic under test is form state and the request it sends, not the template.
    return TestBed.createComponent(ReferenceEntryDialogComponent).componentInstance as unknown as {
      form: ReferenceEntryDialogComponent['form'];
      locked: string | null;
      submit(): void;
      remove(): void;
      addStep(key: string): void;
      removeStep(key: string, index: number): void;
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

  it('edits a price list ladder step by step, up to ten steps', () => {
    const dialog = setup({ config: REFERENCE_LISTS.priceLists, entry: retail });
    expect('active' in dialog.form.controls).toBe(false);
    dialog.removeStep('discountTiers', 0);
    dialog.addStep('discountTiers');
    dialog.form.controls['discountTiers'].setValue([5, 2.5]);

    dialog.submit();

    expect(lists.update).toHaveBeenCalledWith(
      'priceLists',
      4,
      expect.objectContaining({ vat: 22, markup: 30, discountTiers: [5, 2.5] }),
    );
    for (let i = 0; i < 12; i++) dialog.addStep('discountTiers');
    expect(dialog.form.controls['discountTiers'].value).toHaveLength(10);
  });

  it('refuses a percentage above 100 on the ladder', () => {
    const dialog = setup({ config: REFERENCE_LISTS.priceLists, entry: retail });
    dialog.form.controls['discountTiers'].setValue([120, 5]);

    dialog.submit();

    expect(lists.update).not.toHaveBeenCalled();
  });

  it('keeps a service item the pricing reads active, and offers no delete', () => {
    const dialog = setup({ config: REFERENCE_LISTS.serviceItems, entry: engineRow });
    expect(dialog.locked).toBe('engineRow');
    expect(dialog.form.controls['active'].disabled).toBe(true);
    dialog.form.patchValue({ price: 450 });

    dialog.submit();

    expect(lists.update).toHaveBeenCalledWith(
      'serviceItems',
      7,
      expect.objectContaining({ price: 450, active: true }),
    );
  });

  it('keeps an extra type code as it was added', () => {
    const dialog = setup({ config: REFERENCE_LISTS.extraTypes, entry: wiring });
    expect(dialog.form.controls['code'].disabled).toBe(true);

    dialog.submit();

    expect(lists.update).toHaveBeenCalledWith(
      'extraTypes',
      3,
      expect.objectContaining({ code: 'WIRING', quantityBased: true, excludedFromVat: false }),
    );
  });

  it('refuses a code with spaces or punctuation', () => {
    const dialog = setup({ config: REFERENCE_LISTS.extraTypes });
    dialog.form.patchValue({ code: 'two words', label: 'Two' });

    dialog.submit();

    expect(dialog.form.controls['code'].invalid).toBe(true);
    expect(lists.create).not.toHaveBeenCalled();
  });
});
