import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { DatePipe } from '@angular/common';
import { RouterLink } from '@angular/router';
import { FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { MatSlideToggleModule } from '@angular/material/slide-toggle';
import { TranslocoModule, TranslocoService } from '@jsverse/transloco';
import { ErpExportsService } from '../../../core/services/erp-exports.service';
import { SnackbarService } from '../../../core/services/snackbar.service';
import {
  ERP_CONNECTION_LIMITS,
  ErpConnection,
  ErpConnectionTest,
} from '../../../core/models/erp-export.model';
import { apiErrorMessage } from '../../../core/utils/api-error';

/** A full web address (spaces around it are trimmed on save); the API checks the rest (https, a public host, no user name or query). */
const WEB_ADDRESS = /^\s*https?:\/\/\S+\s*$/i;

/**
 * The company's connection to its main ERP, for its Admin: where confirmed orders go and the key
 * they are sent with. The key is write-only — it is stored encrypted and never shown again; the
 * page only says whether one is stored and whether the server can still read it.
 */
@Component({
  selector: 'hvac-erp-connection',
  imports: [
    DatePipe,
    RouterLink,
    ReactiveFormsModule,
    MatButtonModule,
    MatCardModule,
    MatCheckboxModule,
    MatFormFieldModule,
    MatIconModule,
    MatInputModule,
    MatProgressSpinnerModule,
    MatSlideToggleModule,
    TranslocoModule,
  ],
  templateUrl: './erp-connection.component.html',
  styleUrl: './erp-connection.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ErpConnectionComponent {
  private api = inject(ErpExportsService);
  private snackbar = inject(SnackbarService);
  private transloco = inject(TranslocoService);

  protected readonly limits = ERP_CONNECTION_LIMITS;
  protected loading = signal(true);
  protected loadFailed = signal(false);
  protected saving = signal(false);
  protected showKey = signal(false);
  protected testing = signal(false);
  /** The last test's result; cleared when the saved connection changes. */
  protected testResult = signal<ErpConnectionTest | null>(null);

  /** What the server holds: the form goes back to it on revert and after a save. */
  protected readonly stored = signal<ErpConnection | null>(null);

  protected form = new FormGroup({
    enabled: new FormControl(true, { nonNullable: true }),
    baseUrl: new FormControl('', {
      nonNullable: true,
      validators: [
        Validators.required,
        Validators.maxLength(ERP_CONNECTION_LIMITS.baseUrl),
        Validators.pattern(WEB_ADDRESS),
      ],
    }),
    apiKeyHeader: new FormControl('', {
      nonNullable: true,
      validators: [Validators.maxLength(ERP_CONNECTION_LIMITS.apiKeyHeader)],
    }),
    apiKey: new FormControl('', {
      nonNullable: true,
      validators: [Validators.maxLength(ERP_CONNECTION_LIMITS.apiKey)],
    }),
    removeApiKey: new FormControl(false, { nonNullable: true }),
  });

  private readonly removing = toSignal(this.form.controls.removeApiKey.valueChanges, {
    initialValue: false,
  });

  /** A new connection can be saved as filled in; an existing one once something changed. */
  protected readonly configured = computed(() => this.stored()?.configured === true);

  /** The key field says what happens to the stored key when left blank. */
  protected readonly keyHintKey = computed(() => {
    const stored = this.stored();
    if (!stored?.canStoreApiKey) return 'erpConnection.keyCannotStore';
    if (this.removing()) return 'erpConnection.keyWillBeRemoved';
    if (stored.apiKeyUnreadable) return 'erpConnection.keyUnreadable';
    return stored.hasApiKey ? 'erpConnection.keyKept' : 'erpConnection.keyNone';
  });

  constructor() {
    this.api.getConnection().subscribe({
      next: (connection) => {
        this.show(connection);
        this.loading.set(false);
      },
      error: (err: unknown) => {
        this.loading.set(false);
        this.loadFailed.set(true);
        const message = apiErrorMessage(err, this.transloco.translate('erpConnection.loadError'));
        if (message) this.snackbar.error(message);
      },
    });

    // A new key and "remove the stored one" contradict each other: ticking the box clears the field.
    this.form.controls.removeApiKey.valueChanges.subscribe((remove) => {
      const key = this.form.controls.apiKey;
      if (remove) {
        key.setValue('');
        key.disable({ emitEvent: false });
      } else if (this.stored()?.canStoreApiKey) {
        key.enable({ emitEvent: false });
      }
    });
  }

  save(): void {
    if (this.form.invalid || this.saving() || (this.configured() && this.form.pristine)) {
      return;
    }

    this.saving.set(true);
    const raw = this.form.getRawValue();
    this.api
      .updateConnection({
        enabled: raw.enabled,
        baseUrl: raw.baseUrl.trim(),
        apiKeyHeader: raw.apiKeyHeader.trim() || null,
        apiKey: raw.removeApiKey ? null : raw.apiKey.trim() || null,
        removeApiKey: raw.removeApiKey,
      })
      .subscribe({
        next: (connection) => {
          this.show(connection);
          this.saving.set(false);
          this.snackbar.success(this.transloco.translate('erpConnection.saved'));
        },
        error: (err: unknown) => {
          this.saving.set(false);
          const message = apiErrorMessage(err, this.transloco.translate('erpConnection.saveError'));
          if (message) this.snackbar.error(message);
        },
      });
  }

  /**
   * Tests what is saved — not what is typed — so the result says what the sender will meet.
   * Unsaved changes have to be saved (or reverted) first.
   */
  test(): void {
    if (!this.configured() || this.form.dirty || this.testing()) {
      return;
    }

    this.testing.set(true);
    this.testResult.set(null);
    this.api.testConnection().subscribe({
      next: (result) => {
        this.testing.set(false);
        this.testResult.set(result);
      },
      error: (err: unknown) => {
        this.testing.set(false);
        const message = apiErrorMessage(err, this.transloco.translate('erpConnection.test.error'));
        if (message) this.snackbar.error(message);
      },
    });
  }

  revert(): void {
    const stored = this.stored();
    if (stored) {
      this.show(stored);
    }
  }

  /** Deletes the connection and its key; orders already queued wait until there is one again. */
  remove(): void {
    if (
      !this.configured() ||
      this.saving() ||
      !confirm(this.transloco.translate('erpConnection.deleteConfirm'))
    ) {
      return;
    }
    this.saving.set(true);
    this.api.deleteConnection().subscribe({
      next: () => {
        this.saving.set(false);
        this.snackbar.success(this.transloco.translate('erpConnection.deleted'));
        this.api.getConnection().subscribe({ next: (connection) => this.show(connection) });
      },
      error: (err: unknown) => {
        this.saving.set(false);
        const message = apiErrorMessage(err, this.transloco.translate('erpConnection.saveError'));
        if (message) this.snackbar.error(message);
      },
    });
  }

  private show(connection: ErpConnection): void {
    this.stored.set(connection);
    this.testResult.set(null);
    this.showKey.set(false);
    this.form.reset({
      enabled: connection.configured ? connection.enabled : true,
      baseUrl: connection.baseUrl ?? '',
      apiKeyHeader: connection.apiKeyHeader,
      apiKey: '',
      removeApiKey: false,
    });
    const key = this.form.controls.apiKey;
    if (connection.canStoreApiKey) {
      key.enable({ emitEvent: false });
    } else {
      key.disable({ emitEvent: false });
    }
    const remove = this.form.controls.removeApiKey;
    if (connection.hasApiKey) {
      remove.enable({ emitEvent: false });
    } else {
      remove.disable({ emitEvent: false });
    }
  }
}
