import { TestBed } from '@angular/core/testing';
import { MAT_DIALOG_DATA, MatDialogRef } from '@angular/material/dialog';
import { TranslocoTestingModule } from '@jsverse/transloco';
import { of } from 'rxjs';
import { vi } from 'vitest';
import { TenantAdminService } from '../../../core/services/tenant-admin.service';
import { SnackbarService } from '../../../core/services/snackbar.service';
import { Member, StoreDetail } from '../../../core/models/admin.model';
import { MemberFormDialogComponent, MemberFormDialogData } from './member-form-dialog.component';

const store = (id: number, isActive = true): StoreDetail => ({
  id,
  name: `Store ${id}`,
  address: null,
  city: null,
  phone: null,
  email: null,
  isActive,
});
const stores = [store(1), store(2), store(3, false)];

const member: Member = {
  id: 7,
  userId: 'u-7',
  email: 'anna@example.test',
  displayName: 'Anna',
  role: 'Sales',
  allStores: false,
  storeIds: [3],
  installerId: null,
  isActive: true,
  isYou: false,
};

describe('MemberFormDialogComponent', () => {
  let admin: {
    addMember: ReturnType<typeof vi.fn>;
    updateMember: ReturnType<typeof vi.fn>;
    removeMember: ReturnType<typeof vi.fn>;
  };
  let close: ReturnType<typeof vi.fn>;

  function setup(data: MemberFormDialogData) {
    admin = {
      addMember: vi.fn(() => of({ ...member, id: 8 })),
      updateMember: vi.fn(() => of(member)),
      removeMember: vi.fn(() => of(undefined)),
    };
    close = vi.fn();
    TestBed.configureTestingModule({
      imports: [
        MemberFormDialogComponent,
        TranslocoTestingModule.forRoot({
          langs: { en: {} },
          translocoConfig: { availableLangs: ['en'], defaultLang: 'en' },
        }),
      ],
      providers: [
        { provide: MAT_DIALOG_DATA, useValue: data },
        { provide: MatDialogRef, useValue: { close } },
        { provide: TenantAdminService, useValue: admin },
        { provide: SnackbarService, useValue: { success: vi.fn(), error: vi.fn(), info: vi.fn() } },
      ],
    });
    // The logic under test is form state and the request it sends, not the template.
    return TestBed.createComponent(MemberFormDialogComponent).componentInstance as unknown as {
      form: MemberFormDialogComponent['form'];
      storeOptions: StoreDetail[];
      storesMissing: boolean;
      submit(): void;
    };
  }

  it('invites by e-mail with every store by default, sending no store list', () => {
    const dialog = setup({ stores, installers: [] });
    dialog.form.controls.email.setValue('new@example.test');

    dialog.submit();

    expect(admin.addMember).toHaveBeenCalledWith({
      email: 'new@example.test',
      role: 'Sales',
      allStores: true,
      storeIds: [],
      installerId: null,
    });
    expect(close).toHaveBeenCalledWith({
      kind: 'saved',
      member: expect.objectContaining({ id: 8 }),
    });
  });

  it('requires at least one store once "all stores" is off', () => {
    const dialog = setup({ stores, installers: [] });
    dialog.form.controls.email.setValue('new@example.test');
    dialog.form.controls.allStores.setValue(false);

    expect(dialog.storesMissing).toBe(true);
    dialog.submit();
    expect(admin.addMember).not.toHaveBeenCalled();

    dialog.form.controls.storeIds.setValue([2]);
    dialog.submit();
    expect(admin.addMember).toHaveBeenCalledWith(
      expect.objectContaining({ allStores: false, storeIds: [2] }),
    );
  });

  it('drops the store list when an existing member is given every store', () => {
    const dialog = setup({ member, stores, installers: [] });
    dialog.form.controls.allStores.setValue(true);
    dialog.form.controls.role.setValue('Admin');

    dialog.submit();

    expect(admin.updateMember).toHaveBeenCalledWith(7, {
      role: 'Admin',
      allStores: true,
      storeIds: [],
      installerId: null,
    });
  });

  it('offers inactive stores only when the member already has them', () => {
    expect(setup({ stores, installers: [] }).storeOptions.map((s) => s.id)).toEqual([1, 2]);
    TestBed.resetTestingModule();
    expect(setup({ member, stores, installers: [] }).storeOptions.map((s) => s.id)).toEqual([
      1, 2, 3,
    ]);
  });
});
