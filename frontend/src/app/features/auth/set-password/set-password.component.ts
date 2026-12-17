import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { toObservable } from '@angular/core/rxjs-interop';
import {
  AbstractControl,
  FormControl,
  FormGroup,
  ReactiveFormsModule,
  ValidationErrors,
  Validators,
} from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { MatCardModule } from '@angular/material/card';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatButtonModule } from '@angular/material/button';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { TranslocoModule, TranslocoService } from '@jsverse/transloco';
import { filter, take } from 'rxjs';
import { AuthService, MFA_PATH, SET_PASSWORD_PATH } from '../../../core/services/auth.service';
import { BrandingService } from '../../../core/services/branding.service';
import { SnackbarService } from '../../../core/services/snackbar.service';

/** Supabase's own minimum is 6; ask for a little more. */
export const MIN_PASSWORD_LENGTH = 8;

type PageState = 'checking' | 'form' | 'invalid';

const passwordsMatch = (group: AbstractControl): ValidationErrors | null =>
  group.get('password')?.value === group.get('confirm')?.value ? null : { mismatch: true };

/**
 * Where invitation and password-recovery e-mails land. The link signs the person in; here they
 * choose a password. The form is shown only when this tab's session came from such a link — a
 * refused link leaves any earlier session in place, and that is not the account the link was for.
 */
@Component({
  selector: 'hvac-set-password',
  imports: [
    ReactiveFormsModule,
    RouterLink,
    MatCardModule,
    MatFormFieldModule,
    MatInputModule,
    MatButtonModule,
    MatProgressSpinnerModule,
    TranslocoModule,
  ],
  templateUrl: './set-password.component.html',
  styleUrl: '../auth-page.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SetPasswordComponent {
  protected auth = inject(AuthService);
  protected branding = inject(BrandingService);
  private router = inject(Router);
  private snackbar = inject(SnackbarService);
  private transloco = inject(TranslocoService);

  protected readonly minLength = MIN_PASSWORD_LENGTH;
  protected state = signal<PageState>('checking');
  protected submitting = signal(false);
  /** `invite` greets a new member; anything else is a password reset. */
  protected linkType = signal<string | null>(null);
  protected readonly isInvite = computed(() => this.linkType() === 'invite');
  /** Supabase's reason when the link was refused (e.g. `otp_expired`). */
  protected readonly linkError = this.auth.emailLink?.errorCode ?? null;

  protected form = new FormGroup(
    {
      password: new FormControl('', {
        nonNullable: true,
        validators: [Validators.required, Validators.minLength(MIN_PASSWORD_LENGTH)],
      }),
      confirm: new FormControl('', { nonNullable: true, validators: [Validators.required] }),
    },
    { validators: passwordsMatch },
  );

  constructor() {
    // Wait for the Supabase client to finish reading the link, then decide what to show.
    toObservable(this.auth.loading)
      .pipe(
        filter((loading) => !loading),
        take(1),
      )
      .subscribe(() => {
        const link = this.auth.emailLink;
        const pending = this.auth.pendingPasswordLink();
        const usable =
          (link === null || link.signedIn) && pending !== null && this.auth.isAuthenticated();
        this.linkType.set(pending);
        this.state.set(usable ? 'form' : 'invalid');
      });
  }

  async submit(): Promise<void> {
    if (this.form.invalid || this.submitting()) {
      return;
    }

    this.submitting.set(true);
    const { error } = await this.auth.setPassword(this.form.controls.password.value);
    this.submitting.set(false);

    if (error?.code === 'insufficient_aal') {
      // The account has an authenticator: Supabase wants its code before the password changes.
      // The link stays remembered for this tab, so the form is back after the code.
      await this.router.navigate([MFA_PATH], { queryParams: { returnUrl: SET_PASSWORD_PATH } });
      return;
    }
    if (error) {
      this.snackbar.error(this.errorMessage(error.code));
      return;
    }

    this.snackbar.success(this.transloco.translate('auth.setPassword.saved'));
    await this.router.navigateByUrl('/');
  }

  private errorMessage(code: string | undefined): string {
    switch (code) {
      case 'weak_password':
        return this.transloco.translate('auth.setPassword.weak');
      case 'same_password':
        return this.transloco.translate('auth.setPassword.same');
      case 'session_not_found':
      case 'session_expired':
        this.state.set('invalid');
        return this.transloco.translate('auth.setPassword.invalidLink');
      default:
        return this.transloco.translate('auth.setPassword.error');
    }
  }
}
