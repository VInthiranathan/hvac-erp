import { TestBed } from '@angular/core/testing';
import { MAT_DIALOG_DATA, MatDialogRef } from '@angular/material/dialog';
import { TranslocoTestingModule } from '@jsverse/transloco';
import { of } from 'rxjs';
import { vi } from 'vitest';
import { PlatformTenantsService } from '../../../core/services/platform-tenants.service';
import { SnackbarService } from '../../../core/services/snackbar.service';
import { TenantSummary } from '../../../core/models/admin.model';
import { TenantFormDialogComponent, TenantFormDialogData } from './tenant-form-dialog.component';

const tenant: TenantSummary = {
  id: 4,
  name: 'Clima Nord',
  legalName: 'Clima Nord S.r.l.',
  vatNumber: 'IT00000000000',
  isActive: true,
  createdAt: '2026-11-01T00:00:00Z',
  stores: 2,
  members: 5,
};

describe('TenantFormDialogComponent', () => {
  let service: { create: ReturnType<typeof vi.fn>; update: ReturnType<typeof vi.fn> };
  let close: ReturnType<typeof vi.fn>;

  function setup(data: TenantFormDialogData) {
    service = { create: vi.fn(() => of(tenant)), update: vi.fn(() => of(tenant)) };
    close = vi.fn();
    TestBed.configureTestingModule({
      imports: [
        TenantFormDialogComponent,
        TranslocoTestingModule.forRoot({
          langs: { en: {} },
          translocoConfig: { availableLangs: ['en'], defaultLang: 'en' },
        }),
      ],
      providers: [
        { provide: MAT_DIALOG_DATA, useValue: data },
        { provide: MatDialogRef, useValue: { close } },
        { provide: PlatformTenantsService, useValue: service },
        { provide: SnackbarService, useValue: { success: vi.fn(), error: vi.fn(), info: vi.fn() } },
      ],
    });
    // The logic under test is form state and the request it sends, not the template.
    return TestBed.createComponent(TenantFormDialogComponent).componentInstance as unknown as {
      form: TenantFormDialogComponent['form'];
      submit(): void;
    };
  }

  it('creates a company with its first store and first Admin, blank optional fields as null', () => {
    const dialog = setup({ currentTenantId: 1 });
    dialog.form.patchValue({
      name: ' Clima Nord ',
      legalName: '  ',
      firstStoreName: 'Sede',
      adminEmail: 'owner@example.test',
    });

    dialog.submit();

    expect(service.create).toHaveBeenCalledWith({
      name: 'Clima Nord',
      legalName: null,
      vatNumber: null,
      firstStoreName: 'Sede',
      adminEmail: 'owner@example.test',
    });
    expect(close).toHaveBeenCalledWith(tenant);
  });

  it('needs the first store and the Admin e-mail to create', () => {
    const dialog = setup({ currentTenantId: 1 });
    dialog.form.patchValue({ name: 'Clima Nord' });

    dialog.submit();

    expect(service.create).not.toHaveBeenCalled();
  });

  it('suspends another company', () => {
    const dialog = setup({ tenant, currentTenantId: 1 });
    dialog.form.controls.isActive.setValue(false);

    dialog.submit();

    expect(service.update).toHaveBeenCalledWith(4, {
      name: 'Clima Nord',
      legalName: 'Clima Nord S.r.l.',
      vatNumber: 'IT00000000000',
      isActive: false,
    });
  });

  it('does not offer to suspend the company being worked in', () => {
    const dialog = setup({ tenant, currentTenantId: 4 });

    expect(dialog.form.controls.isActive.disabled).toBe(true);
    dialog.form.patchValue({ name: 'Clima Nord Srl' });
    dialog.submit();
    expect(service.update).toHaveBeenCalledWith(4, expect.objectContaining({ isActive: true }));
  });
});
