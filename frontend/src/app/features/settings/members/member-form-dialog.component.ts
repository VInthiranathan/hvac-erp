import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatSlideToggleModule } from '@angular/material/slide-toggle';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { TranslocoModule, TranslocoService } from '@jsverse/transloco';
import { Observable } from 'rxjs';
import { TenantAdminService } from '../../../core/services/tenant-admin.service';
import { SnackbarService } from '../../../core/services/snackbar.service';
import { Member, StoreDetail, USER_ROLES } from '../../../core/models/admin.model';
import { UserRole } from '../../../core/models/branding.model';
import { Installer } from '../../../core/models/lookup.model';
import { apiErrorMessage } from '../../../core/utils/api-error';
import { offered } from '../../../core/utils/offered';

export interface MemberFormDialogData {
  member?: Member;
  stores: StoreDetail[];
  installers: Installer[];
}

/** What the members list does after the dialog closes. */
export type MemberDialogResult =
  { kind: 'saved'; member: Member } | { kind: 'removed'; member: Member };

/**
 * Adds a member by e-mail — inviting them when they have no account — or changes a member's role,
 * stores and installer link, or removes them from the company.
 */
@Component({
  selector: 'hvac-member-form-dialog',
  imports: [
    ReactiveFormsModule,
    MatDialogModule,
    MatFormFieldModule,
    MatInputModule,
    MatSelectModule,
    MatButtonModule,
    MatIconModule,
    MatSlideToggleModule,
    MatProgressSpinnerModule,
    TranslocoModule,
  ],
  templateUrl: './member-form-dialog.component.html',
  styleUrl: './member-form-dialog.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class MemberFormDialogComponent {
  private dialogRef = inject(MatDialogRef<MemberFormDialogComponent, MemberDialogResult>);
  private admin = inject(TenantAdminService);
  private snackbar = inject(SnackbarService);
  private transloco = inject(TranslocoService);
  protected data = inject<MemberFormDialogData>(MAT_DIALOG_DATA);

  protected readonly roles = USER_ROLES;
  /** Active installers, plus the one this member is already linked to. */
  protected readonly installers = offered(this.data.installers, this.data.member?.installerId);

  protected readonly isEdit = !!this.data.member;
  protected readonly isYou = this.data.member?.isYou ?? false;
  /** Inactive stores can stay granted but are not offered for new grants. */
  protected readonly storeOptions = this.data.stores.filter(
    (s) => s.isActive || this.data.member?.storeIds.includes(s.id),
  );
  protected submitting = signal(false);

  protected form = new FormGroup({
    email: new FormControl(this.data.member?.email ?? '', {
      nonNullable: true,
      validators: this.isEdit ? [] : [Validators.required, Validators.email],
    }),
    role: new FormControl<UserRole>(this.data.member?.role ?? 'Sales', { nonNullable: true }),
    allStores: new FormControl(this.data.member?.allStores ?? true, { nonNullable: true }),
    storeIds: new FormControl<number[]>(this.data.member?.storeIds ?? [], { nonNullable: true }),
    installerId: new FormControl<number | null>(this.data.member?.installerId ?? null),
  });

  protected readonly allStores = toSignal(this.form.controls.allStores.valueChanges, {
    initialValue: this.form.controls.allStores.value,
  });
  protected readonly role = toSignal(this.form.controls.role.valueChanges, {
    initialValue: this.form.controls.role.value,
  });

  /** A member limited to some stores needs at least one. */
  protected get storesMissing(): boolean {
    return !this.form.controls.allStores.value && this.form.controls.storeIds.value.length === 0;
  }

  submit(): void {
    if (this.form.invalid || this.storesMissing || this.submitting()) {
      return;
    }

    this.submitting.set(true);
    const raw = this.form.getRawValue();
    const grant = {
      role: raw.role,
      allStores: raw.allStores,
      storeIds: raw.allStores ? [] : raw.storeIds,
      installerId: raw.installerId,
    };

    const save$: Observable<Member> = this.isEdit
      ? this.admin.updateMember(this.data.member!.id, grant)
      : this.admin.addMember({ email: raw.email.trim(), ...grant });

    save$.subscribe({
      next: (member) => {
        this.snackbar.success(
          this.transloco.translate(this.isEdit ? 'admin.members.updated' : 'admin.members.added'),
        );
        this.dialogRef.close({ kind: 'saved', member });
      },
      error: (err: unknown) => this.fail(err),
    });
  }

  remove(): void {
    const member = this.data.member;
    const prompt = this.transloco.translate(
      this.isYou ? 'admin.members.removeYouPrompt' : 'admin.members.removePrompt',
      {
        email: member?.email,
      },
    );
    if (!member || this.submitting() || !window.confirm(prompt)) {
      return;
    }

    this.submitting.set(true);
    this.admin.removeMember(member.id).subscribe({
      next: () => {
        this.snackbar.success(this.transloco.translate('admin.members.removed'));
        this.dialogRef.close({ kind: 'removed', member });
      },
      error: (err: unknown) => this.fail(err),
    });
  }

  cancel(): void {
    this.dialogRef.close();
  }

  private fail(err: unknown): void {
    this.submitting.set(false);
    const message = apiErrorMessage(err, this.transloco.translate('admin.saveError'));
    if (message) this.snackbar.error(message);
  }
}
