import { ChangeDetectionStrategy, Component, inject, OnInit, signal } from '@angular/core';
import { FormControl, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute, Router } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { TranslocoModule } from '@jsverse/transloco';
import { AuthService, SET_PASSWORD_PATH } from '../../../core/services/auth.service';
import { BrandingService } from '../../../core/services/branding.service';
import { CurrentUserService } from '../../../core/services/current-user.service';
import { TotpEnrolComponent, TOTP_CODE_PATTERN } from '../totp-enrol/totp-enrol.component';

type PageState = 'loading' | 'verify' | 'enrol' | 'error';

/**
 * The second sign-in step. Someone with an authenticator app enters its code; someone whose role
 * requires one (the API answered `{ mfa: 'enrol' }`) and has none sets it up here. Either way the
 * session reaches the second-factor level and continues to `returnUrl`.
 */
@Component({
  selector: 'hvac-mfa',
  imports: [
    ReactiveFormsModule,
    MatButtonModule,
    MatCardModule,
    MatFormFieldModule,
    MatInputModule,
    MatProgressSpinnerModule,
    TranslocoModule,
    TotpEnrolComponent,
  ],
  templateUrl: './mfa.component.html',
  styleUrl: '../auth-page.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class MfaComponent implements OnInit {
  protected auth = inject(AuthService);
  protected branding = inject(BrandingService);
  private currentUser = inject(CurrentUserService);
  private router = inject(Router);
  private route = inject(ActivatedRoute);

  protected state = signal<PageState>('loading');
  protected invalidCode = signal(false);
  protected submitting = signal(false);
  private factorId: string | null = null;

  protected code = new FormControl('', {
    nonNullable: true,
    validators: [Validators.required, Validators.pattern(TOTP_CODE_PATTERN)],
  });

  async ngOnInit(): Promise<void> {
    await this.auth.whenReady();
    if (!this.auth.isAuthenticated()) {
      await this.router.navigate(['/auth/login']);
      return;
    }

    try {
      const factors = await this.auth.listTotpFactors();
      this.factorId = factors[0]?.id ?? null;
      this.state.set(this.factorId ? 'verify' : 'enrol');
    } catch {
      this.state.set('error');
    }
  }

  async verify(): Promise<void> {
    if (!this.factorId || this.code.invalid || this.submitting()) {
      return;
    }

    this.submitting.set(true);
    this.invalidCode.set(false);
    const { error } = await this.auth.verifyTotp(this.factorId, this.code.value);
    this.submitting.set(false);

    if (error) {
      this.invalidCode.set(true);
      this.code.reset();
      return;
    }
    await this.continue();
  }

  /**
   * On to where the person was going (the profile was never loaded below this level). Only an
   * in-app path is followed; of the auth pages, only back to choosing a password.
   */
  async continue(): Promise<void> {
    const returnUrl = this.route.snapshot.queryParamMap.get('returnUrl') ?? '/';
    const safe =
      returnUrl.startsWith('/') &&
      !returnUrl.startsWith('//') &&
      (!returnUrl.startsWith('/auth/') || returnUrl === SET_PASSWORD_PATH);
    await this.router.navigateByUrl(safe ? returnUrl : '/');
  }

  async signOut(): Promise<void> {
    this.currentUser.clear();
    await this.auth.signOut();
    await this.router.navigate(['/auth/login']);
  }
}
