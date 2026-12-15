import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatButtonModule } from '@angular/material/button';
import { MatSlideToggleModule } from '@angular/material/slide-toggle';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { TranslocoModule, TranslocoService } from '@jsverse/transloco';
import { TenantAdminService } from '../../../core/services/tenant-admin.service';
import { SnackbarService } from '../../../core/services/snackbar.service';
import { StoreDetail, UpsertStoreRequest } from '../../../core/models/admin.model';
import { apiErrorMessage } from '../../../core/utils/api-error';

export interface StoreFormDialogData {
  store?: StoreDetail;
}

/** Adds or edits a store of the current company. */
@Component({
  selector: 'hvac-store-form-dialog',
  imports: [
    ReactiveFormsModule,
    MatDialogModule,
    MatFormFieldModule,
    MatInputModule,
    MatButtonModule,
    MatSlideToggleModule,
    MatProgressSpinnerModule,
    TranslocoModule,
  ],
  templateUrl: './store-form-dialog.component.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class StoreFormDialogComponent {
  private dialogRef = inject(MatDialogRef<StoreFormDialogComponent>);
  private admin = inject(TenantAdminService);
  private snackbar = inject(SnackbarService);
  private transloco = inject(TranslocoService);
  protected data = inject<StoreFormDialogData>(MAT_DIALOG_DATA);

  protected readonly isEdit = !!this.data.store;
  protected submitting = signal(false);

  protected form = new FormGroup({
    name: new FormControl(this.data.store?.name ?? '', {
      nonNullable: true,
      validators: [Validators.required],
    }),
    address: new FormControl(this.data.store?.address ?? ''),
    city: new FormControl(this.data.store?.city ?? ''),
    phone: new FormControl(this.data.store?.phone ?? ''),
    email: new FormControl(this.data.store?.email ?? '', { validators: [Validators.email] }),
    isActive: new FormControl(this.data.store?.isActive ?? true, { nonNullable: true }),
  });

  submit(): void {
    if (this.form.invalid || this.submitting()) {
      return;
    }

    this.submitting.set(true);
    const raw = this.form.getRawValue();
    const request: UpsertStoreRequest = {
      name: raw.name.trim(),
      address: raw.address?.trim() || null,
      city: raw.city?.trim() || null,
      phone: raw.phone?.trim() || null,
      email: raw.email?.trim() || null,
      isActive: raw.isActive,
    };

    const save$ = this.isEdit
      ? this.admin.updateStore(this.data.store!.id, request)
      : this.admin.createStore(request);

    save$.subscribe({
      next: (store) => {
        this.snackbar.success(
          this.transloco.translate(this.isEdit ? 'admin.stores.updated' : 'admin.stores.created'),
        );
        this.dialogRef.close(store);
      },
      error: (err: unknown) => {
        this.submitting.set(false);
        const message = apiErrorMessage(err, this.transloco.translate('admin.saveError'));
        if (message) this.snackbar.error(message);
      },
    });
  }

  cancel(): void {
    this.dialogRef.close();
  }
}
