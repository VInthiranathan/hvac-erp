import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { MatTableModule } from '@angular/material/table';
import { MatIconModule } from '@angular/material/icon';
import { MatButtonModule } from '@angular/material/button';
import { MatChipsModule } from '@angular/material/chips';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { MatDialog } from '@angular/material/dialog';
import { TranslocoModule, TranslocoService } from '@jsverse/transloco';
import { TenantAdminService } from '../../../core/services/tenant-admin.service';
import { CurrentUserService } from '../../../core/services/current-user.service';
import { SnackbarService } from '../../../core/services/snackbar.service';
import { StoreDetail } from '../../../core/models/admin.model';
import { apiErrorMessage } from '../../../core/utils/api-error';
import { injectCompactLayout, joinDetails } from '../../../core/layout/compact-layout';
import { StoreFormDialogComponent } from './store-form-dialog.component';

/** The current company's stores, for its Admin. */
@Component({
  selector: 'hvac-stores',
  imports: [
    MatTableModule,
    MatIconModule,
    MatButtonModule,
    MatChipsModule,
    MatProgressSpinnerModule,
    TranslocoModule,
  ],
  templateUrl: './stores.component.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class StoresComponent {
  private admin = inject(TenantAdminService);
  private currentUser = inject(CurrentUserService);
  private dialog = inject(MatDialog);
  private snackbar = inject(SnackbarService);
  private transloco = inject(TranslocoService);

  protected readonly compact = injectCompactLayout();
  protected readonly displayedColumns = computed(() =>
    this.compact() ? ['summary', 'status'] : ['name', 'city', 'contact', 'status'],
  );
  protected loading = signal(true);
  protected stores = signal<StoreDetail[]>([]);
  protected readonly companyName = () => this.currentUser.currentTenant()?.name ?? '';

  constructor() {
    this.reload();
  }

  /** The compact row's second line: city and contact. */
  details(store: StoreDetail): string {
    return joinDetails(store.city, store.phone || store.email);
  }

  openCreateDialog(): void {
    this.openDialog(undefined);
  }

  openEditDialog(store: StoreDetail): void {
    this.openDialog(store);
  }

  private openDialog(store: StoreDetail | undefined): void {
    this.dialog
      .open(StoreFormDialogComponent, { data: { store } })
      .afterClosed()
      .subscribe((saved) => {
        if (saved) {
          this.reload();
          // The toolbar switcher lists the stores: keep it in step.
          void this.currentUser.refresh();
        }
      });
  }

  private reload(): void {
    this.loading.set(true);
    this.admin.getStores().subscribe({
      next: (stores) => {
        this.stores.set(stores);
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
