import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { MatTableModule } from '@angular/material/table';
import { MatIconModule } from '@angular/material/icon';
import { MatButtonModule } from '@angular/material/button';
import { MatChipsModule } from '@angular/material/chips';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { MatDialog } from '@angular/material/dialog';
import { Router } from '@angular/router';
import { TranslocoModule, TranslocoService } from '@jsverse/transloco';
import { TenantAdminService } from '../../../core/services/tenant-admin.service';
import { CurrentUserService } from '../../../core/services/current-user.service';
import { SnackbarService } from '../../../core/services/snackbar.service';
import { StoreDetail } from '../../../core/models/admin.model';
import { apiErrorMessage } from '../../../core/utils/api-error';
import { injectCompactLayout, joinDetails } from '../../../core/layout/compact-layout';
import { StoreFormDialogComponent } from './store-form-dialog.component';
import { storeSettingsLink } from '../settings-tree';

/** The current company's stores, for its Admin; each row drills down to the store's own page. */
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
  private router = inject(Router);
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

  /** Opens the store's page: its details, who works there and what it takes from the company. */
  open(store: StoreDetail): void {
    void this.router.navigateByUrl(storeSettingsLink(store.id));
  }

  openCreateDialog(): void {
    this.dialog
      .open(StoreFormDialogComponent, { data: {} })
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
