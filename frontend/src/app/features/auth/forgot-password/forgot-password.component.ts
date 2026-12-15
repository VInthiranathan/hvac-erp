import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { MatCardModule } from '@angular/material/card';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatButtonModule } from '@angular/material/button';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { TranslocoModule, TranslocoService } from '@jsverse/transloco';
import { AuthService } from '../../../core/services/auth.service';
import { BrandingService } from '../../../core/services/branding.service';
import { SnackbarService } from '../../../core/services/snackbar.service';

/**
 * Asks Supabase to e-mail a link for choosing a new password. The answer is the same whether or not
 * the address has an account, so the page never says which.
 */
@Component({
  selector: 'hvac-forgot-password',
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
  templateUrl: './forgot-password.component.html',
  styleUrl: '../auth-page.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ForgotPasswordComponent {
  private auth = inject(AuthService);
  protected branding = inject(BrandingService);
  private snackbar = inject(SnackbarService);
  private transloco = inject(TranslocoService);

  protected submitting = signal(false);
  /** The address a link was sent to; the page then shows the "check your inbox" message. */
  protected sentTo = signal<string | null>(null);

  protected email = new FormControl(
    inject(ActivatedRoute).snapshot.queryParamMap.get('email') ?? '',
    { nonNullable: true, validators: [Validators.required, Validators.email] },
  );
  protected form = new FormGroup({ email: this.email });

  async submit(): Promise<void> {
    if (this.email.invalid || this.submitting()) {
      return;
    }

    this.submitting.set(true);
    const email = this.email.value.trim();
    const { error } = await this.auth.sendPasswordReset(email);
    this.submitting.set(false);

    if (error) {
      const rateLimited =
        error.code === 'over_email_send_rate_limit' || error.code === 'over_request_rate_limit';
      this.snackbar.error(
        this.transloco.translate(rateLimited ? 'auth.forgot.rateLimited' : 'auth.forgot.error'),
      );
      return;
    }

    this.sentTo.set(email);
  }
}
