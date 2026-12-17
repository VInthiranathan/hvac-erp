import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { ActivatedRoute } from '@angular/router';
import { MatTableModule } from '@angular/material/table';
import { MatIconModule } from '@angular/material/icon';
import { MatButtonModule } from '@angular/material/button';
import { MatChipsModule } from '@angular/material/chips';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { MatDialog } from '@angular/material/dialog';
import { TranslocoModule, TranslocoService } from '@jsverse/transloco';
import { ReferenceDataService } from '../../../core/services/reference-data.service';
import { SnackbarService } from '../../../core/services/snackbar.service';
import { ReferenceRow } from '../../../core/models/reference-data.model';
import { apiErrorMessage } from '../../../core/utils/api-error';
import { injectCompactLayout } from '../../../core/layout/compact-layout';
import { REFERENCE_LISTS, ReferenceListKey } from './reference-data.config';
import {
  ReferenceFormDialogComponent,
  ReferenceFormDialogData,
} from './reference-form-dialog.component';

/**
 * One of the company's reference lists — installers and crews, operators, client sources — for its
 * Admin, chosen by the route's `data.list`. A row opens its edit dialog; a row some record names is
 * deactivated there rather than deleted.
 */
@Component({
  selector: 'hvac-reference-data',
  imports: [
    MatTableModule,
    MatIconModule,
    MatButtonModule,
    MatChipsModule,
    MatProgressSpinnerModule,
    TranslocoModule,
  ],
  templateUrl: './reference-data.component.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ReferenceDataComponent {
  private referenceData = inject(ReferenceDataService);
  private dialog = inject(MatDialog);
  private snackbar = inject(SnackbarService);
  private transloco = inject(TranslocoService);

  /** Each list has its own route, so the component is created anew for each. */
  protected readonly list = signal(
    REFERENCE_LISTS[inject(ActivatedRoute).snapshot.data['list'] as ReferenceListKey],
  ).asReadonly();

  protected readonly compact = injectCompactLayout();
  protected readonly displayedColumns = computed(() =>
    this.compact() ? ['summary', 'status'] : ['name', 'details', 'status'],
  );
  protected loading = signal(true);
  protected rows = signal<ReferenceRow[]>([]);

  constructor() {
    this.reload();
  }

  protected primary(row: ReferenceRow): string {
    return this.list().primary(row);
  }

  protected details(row: ReferenceRow): string {
    return this.list().details(row, (key, params) => this.transloco.translate(key, params));
  }

  openCreateDialog(): void {
    this.openDialog({ list: this.list() });
  }

  open(row: ReferenceRow): void {
    this.openDialog({ list: this.list(), row });
  }

  private openDialog(data: ReferenceFormDialogData): void {
    this.dialog
      .open(ReferenceFormDialogComponent, { data, width: '560px' })
      .afterClosed()
      .subscribe((changed) => {
        if (changed) this.reload();
      });
  }

  private reload(): void {
    this.loading.set(true);
    this.referenceData.list(this.list().kind).subscribe({
      next: (rows) => {
        this.rows.set(rows);
        this.loading.set(false);
      },
      error: (err: unknown) => {
        this.loading.set(false);
        const message = apiErrorMessage(err, this.transloco.translate('admin.loadError'));
        if (message) this.snackbar.error(message);
      },
    });
  }
}
