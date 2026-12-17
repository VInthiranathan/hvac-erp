import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import {
  FormControl,
  FormGroup,
  ReactiveFormsModule,
  ValidatorFn,
  Validators,
} from '@angular/forms';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatSlideToggleModule } from '@angular/material/slide-toggle';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { TranslocoModule, TranslocoService } from '@jsverse/transloco';
import { ReferenceDataService } from '../../../core/services/reference-data.service';
import { SnackbarService } from '../../../core/services/snackbar.service';
import { ReferenceRequest, ReferenceRow } from '../../../core/models/reference-data.model';
import { apiErrorMessage } from '../../../core/utils/api-error';
import { ReferenceField, ReferenceList } from './reference-data.config';

export interface ReferenceFormDialogData {
  list: ReferenceList;
  /** The row being edited; none to add one. */
  row?: ReferenceRow;
}

type FieldValue = string | number | null;

function validatorsFor(field: ReferenceField): ValidatorFn[] {
  const validators: ValidatorFn[] = [];
  if (field.required) validators.push(Validators.required);
  if (field.maxLength) validators.push(Validators.maxLength(field.maxLength));
  if (field.type === 'email') validators.push(Validators.email);
  if (field.type === 'number') validators.push(Validators.pattern(/^\d+$/));
  if (field.min != null) validators.push(Validators.min(field.min));
  if (field.max != null) validators.push(Validators.max(field.max));
  return validators;
}

/**
 * Adds or edits one row of a reference list (installer, operator, client source). Editing offers the
 * active switch, and delete only for a row no record names.
 */
@Component({
  selector: 'hvac-reference-form-dialog',
  imports: [
    ReactiveFormsModule,
    MatDialogModule,
    MatFormFieldModule,
    MatInputModule,
    MatButtonModule,
    MatIconModule,
    MatSlideToggleModule,
    MatProgressSpinnerModule,
    TranslocoModule,
  ],
  templateUrl: './reference-form-dialog.component.html',
  // The row's own action (delete) sits apart from Cancel / Save.
  styles: '.reference-dialog__delete { margin-right: auto; }',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ReferenceFormDialogComponent {
  private dialogRef = inject(MatDialogRef<ReferenceFormDialogComponent, boolean>);
  private referenceData = inject(ReferenceDataService);
  private snackbar = inject(SnackbarService);
  private transloco = inject(TranslocoService);
  protected data = inject<ReferenceFormDialogData>(MAT_DIALOG_DATA);

  protected readonly list = this.data.list;
  protected readonly row = this.data.row;
  protected readonly isEdit = !!this.row;
  protected readonly prefix = `admin.referenceData.${this.list.key}`;
  protected submitting = signal(false);

  protected readonly fields = new FormGroup(
    Object.fromEntries(
      this.list.fields.map((field) => [
        field.key,
        new FormControl<FieldValue>(
          ((this.row as unknown as Record<string, FieldValue> | undefined)?.[field.key] ?? null),
          { validators: validatorsFor(field) },
        ),
      ]),
    ),
  );
  protected readonly active = new FormControl(this.row?.active ?? true, { nonNullable: true });
  protected readonly form = new FormGroup({ fields: this.fields, active: this.active });

  protected inputType(field: ReferenceField): string {
    return field.type === 'number' ? 'number' : field.type;
  }

  submit(): void {
    if (this.form.invalid || this.submitting()) {
      return;
    }

    const request: ReferenceRequest = { active: this.active.value };
    for (const field of this.list.fields) {
      const value = this.fields.controls[field.key].value;
      request[field.key] =
        field.type === 'number'
          ? value === null || value === '' ? null : Number(value)
          : (typeof value === 'string' ? value.trim() : '') || null;
    }

    this.submitting.set(true);
    const save$ = this.row
      ? this.referenceData.update(this.list.kind, this.row.id, request)
      : this.referenceData.create(this.list.kind, request);
    save$.subscribe({
      next: () => {
        this.snackbar.success(this.transloco.translate(`${this.prefix}.${this.isEdit ? 'updated' : 'created'}`));
        this.dialogRef.close(true);
      },
      error: (err: unknown) => this.failed(err, 'admin.saveError'),
    });
  }

  remove(): void {
    const row = this.row;
    if (
      !row ||
      row.inUse ||
      this.submitting() ||
      !window.confirm(this.transloco.translate(`${this.prefix}.deletePrompt`, { name: this.list.primary(row) }))
    ) {
      return;
    }

    this.submitting.set(true);
    this.referenceData.delete(this.list.kind, row.id).subscribe({
      next: () => {
        this.snackbar.success(this.transloco.translate(`${this.prefix}.deleted`));
        this.dialogRef.close(true);
      },
      error: (err: unknown) => this.failed(err, 'admin.referenceData.deleteError'),
    });
  }

  cancel(): void {
    this.dialogRef.close(false);
  }

  private failed(err: unknown, fallbackKey: string): void {
    this.submitting.set(false);
    const message = apiErrorMessage(err, this.transloco.translate(fallbackKey));
    if (message) this.snackbar.error(message);
  }
}
