import { ChangeDetectionStrategy, Component, inject, OnInit, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { TranslocoModule, TranslocoService } from '@jsverse/transloco';
import { AuthService, TotpFactor } from '../../../core/services/auth.service';
import { SnackbarService } from '../../../core/services/snackbar.service';
import { TotpEnrolComponent } from '../../auth/totp-enrol/totp-enrol.component';

/**
 * The signed-in person's own sign-in security: set up an authenticator app (TOTP) so that a code
 * is asked at every sign-in after the password, or remove one. Talks to Supabase Auth only.
 */
@Component({
  selector: 'hvac-account-security',
  imports: [
    DatePipe,
    MatButtonModule,
    MatCardModule,
    MatIconModule,
    MatProgressSpinnerModule,
    TranslocoModule,
    TotpEnrolComponent,
  ],
  templateUrl: './security.component.html',
  styleUrl: './security.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SecurityComponent implements OnInit {
  private auth = inject(AuthService);
  private snackbar = inject(SnackbarService);
  private transloco = inject(TranslocoService);

  protected factors = signal<TotpFactor[]>([]);
  protected loading = signal(true);
  protected loadFailed = signal(false);
  protected adding = signal(false);
  protected removing = signal<string | null>(null);

  async ngOnInit(): Promise<void> {
    await this.load();
  }

  protected async added(): Promise<void> {
    this.adding.set(false);
    this.snackbar.success(this.transloco.translate('account.security.added'));
    await this.load();
  }

  protected async remove(factor: TotpFactor): Promise<void> {
    if (
      this.removing() ||
      !window.confirm(this.transloco.translate('account.security.removePrompt'))
    ) {
      return;
    }

    this.removing.set(factor.id);
    const { error } = await this.auth.removeTotp(factor.id);
    this.removing.set(null);
    if (error) {
      this.snackbar.error(this.transloco.translate('account.security.removeError'));
      return;
    }
    this.snackbar.success(this.transloco.translate('account.security.removed'));
    await this.load();
  }

  private async load(): Promise<void> {
    this.loading.set(true);
    try {
      this.factors.set(await this.auth.listTotpFactors());
      this.loadFailed.set(false);
    } catch {
      this.loadFailed.set(true);
    } finally {
      this.loading.set(false);
    }
  }
}
