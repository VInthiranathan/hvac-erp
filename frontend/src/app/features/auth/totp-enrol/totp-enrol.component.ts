import { ChangeDetectionStrategy, Component, inject, OnInit, output, signal } from '@angular/core';
import { FormControl, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { TranslocoModule, TranslocoService } from '@jsverse/transloco';
import { AuthService, TotpEnrolment } from '../../../core/services/auth.service';

/** Six digits, as every authenticator app shows them. */
export const TOTP_CODE_PATTERN = /^\d{6}$/;

/**
 * Sets up an authenticator app: shows the QR code (and the secret, to type by hand), then checks
 * one code from the app. Emits `enrolled` once the code is accepted — the session is then at the
 * second-factor level. Used on the sign-in page (when a role requires a factor) and in Security.
 */
@Component({
  selector: 'hvac-totp-enrol',
  imports: [
    ReactiveFormsModule,
    MatButtonModule,
    MatFormFieldModule,
    MatInputModule,
    MatProgressSpinnerModule,
    TranslocoModule,
  ],
  templateUrl: './totp-enrol.component.html',
  styleUrl: './totp-enrol.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class TotpEnrolComponent implements OnInit {
  private auth = inject(AuthService);
  private transloco = inject(TranslocoService);

  readonly enrolled = output<string>();

  protected enrolment = signal<TotpEnrolment | null>(null);
  protected failed = signal(false);
  protected invalidCode = signal(false);
  protected submitting = signal(false);

  protected code = new FormControl('', {
    nonNullable: true,
    validators: [Validators.required, Validators.pattern(TOTP_CODE_PATTERN)],
  });

  async ngOnInit(): Promise<void> {
    const { enrolment, error } = await this.auth.enrolTotp(
      this.transloco.translate('auth.mfa.factorName'),
    );
    if (error || !enrolment) {
      this.failed.set(true);
      return;
    }
    this.enrolment.set(enrolment);
  }

  async verify(): Promise<void> {
    const enrolment = this.enrolment();
    if (!enrolment || this.code.invalid || this.submitting()) {
      return;
    }

    this.submitting.set(true);
    this.invalidCode.set(false);
    const { error } = await this.auth.verifyTotp(enrolment.factorId, this.code.value);
    this.submitting.set(false);

    if (error) {
      this.invalidCode.set(true);
      this.code.reset();
      return;
    }
    this.enrolled.emit(enrolment.factorId);
  }
}
