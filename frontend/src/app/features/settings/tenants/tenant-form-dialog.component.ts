import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatButtonModule } from '@angular/material/button';
import { MatSlideToggleModule } from '@angular/material/slide-toggle';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { TranslocoModule, TranslocoService } from '@jsverse/transloco';
import { Observable } from 'rxjs';
import { PlatformTenantsService } from '../../../core/services/platform-tenants.service';
import { SnackbarService } from '../../../core/services/snackbar.service';
import { COMPANY_FIELD_LIMITS, TenantSummary } from '../../../core/models/admin.model';
import { apiErrorMessage } from '../../../core/utils/api-error';

export interface TenantFormDialogData {
  tenant?: TenantSummary;
  /** The company this session works in: it cannot be suspended from inside (the API refuses too). */
  currentTenantId: number | null;
}

/**
 * Creates a company — with its first store and first Admin, who is invited by e-mail when they
 * have no account — or edits one's name and company data, and suspends or resumes it.
 */
@Component({
  selector: 'hvac-tenant-form-dialog',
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
  templateUrl: './tenant-form-dialog.component.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class TenantFormDialogComponent {
  private dialogRef = inject(MatDialogRef<TenantFormDialogComponent, TenantSummary>);
  private tenants = inject(PlatformTenantsService);
  private snackbar = inject(SnackbarService);
  private transloco = inject(TranslocoService);
  protected data = inject<TenantFormDialogData>(MAT_DIALOG_DATA);

  protected readonly isEdit = !!this.data.tenant;
  /** Suspending the company being worked in would lock this session out of it. */
  protected readonly isCurrent = this.isEdit && this.data.tenant!.id === this.data.currentTenantId;
  protected submitting = signal(false);
  protected readonly limits = COMPANY_FIELD_LIMITS;

  private readonly createOnly = this.isEdit ? [] : [Validators.required];

  protected form = new FormGroup({
    name: new FormControl(this.data.tenant?.name ?? '', {
      nonNullable: true,
      validators: [Validators.required],
    }),
    legalName: new FormControl(this.data.tenant?.legalName ?? ''),
    vatNumber: new FormControl(this.data.tenant?.vatNumber ?? ''),
    firstStoreName: new FormControl('', { nonNullable: true, validators: this.createOnly }),
    adminEmail: new FormControl('', {
      nonNullable: true,
      validators: this.isEdit ? [] : [Validators.required, Validators.email],
    }),
    isActive: new FormControl(
      { value: this.data.tenant?.isActive ?? true, disabled: this.isCurrent },
      { nonNullable: true },
    ),
  });

  submit(): void {
    if (this.form.invalid || this.submitting()) {
      return;
    }

    this.submitting.set(true);
    const raw = this.form.getRawValue();
    const identity = {
      name: raw.name.trim(),
      legalName: raw.legalName?.trim() || null,
      vatNumber: raw.vatNumber?.trim() || null,
    };

    const save$: Observable<TenantSummary> = this.isEdit
      ? this.tenants.update(this.data.tenant!.id, { ...identity, isActive: raw.isActive })
      : this.tenants.create({
          ...identity,
          firstStoreName: raw.firstStoreName.trim(),
          adminEmail: raw.adminEmail.trim(),
        });

    save$.subscribe({
      next: (tenant) => {
        this.snackbar.success(
          this.transloco.translate(this.isEdit ? 'admin.tenants.updated' : 'admin.tenants.created'),
        );
        this.dialogRef.close(tenant);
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
