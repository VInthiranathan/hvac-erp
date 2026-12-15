import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { MatTableModule } from '@angular/material/table';
import { MatIconModule } from '@angular/material/icon';
import { MatButtonModule } from '@angular/material/button';
import { MatChipsModule } from '@angular/material/chips';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { MatDialog } from '@angular/material/dialog';
import { TranslocoModule, TranslocoService } from '@jsverse/transloco';
import { PlatformTenantsService } from '../../../core/services/platform-tenants.service';
import { CurrentUserService } from '../../../core/services/current-user.service';
import { SnackbarService } from '../../../core/services/snackbar.service';
import { TenantSummary } from '../../../core/models/admin.model';
import { apiErrorMessage } from '../../../core/utils/api-error';
import { injectCompactLayout, joinDetails } from '../../../core/layout/compact-layout';
import { TenantFormDialogComponent, TenantFormDialogData } from './tenant-form-dialog.component';

/** Every company of the installation, for platform administrators. */
@Component({
  selector: 'hvac-tenants',
  imports: [
    DatePipe,
    MatTableModule,
    MatIconModule,
    MatButtonModule,
    MatChipsModule,
    MatProgressSpinnerModule,
    TranslocoModule,
  ],
  templateUrl: './tenants.component.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class TenantsComponent {
  private platformTenants = inject(PlatformTenantsService);
  private currentUser = inject(CurrentUserService);
  private dialog = inject(MatDialog);
  private snackbar = inject(SnackbarService);
  private transloco = inject(TranslocoService);

  protected readonly compact = injectCompactLayout();
  protected readonly displayedColumns = computed(() =>
    this.compact()
      ? ['summary', 'status']
      : ['name', 'vatNumber', 'stores', 'members', 'createdAt', 'status'],
  );
  protected loading = signal(true);
  protected tenants = signal<TenantSummary[]>([]);
  /** Shown when the platform administrator is not a member of any company. */
  protected readonly outsideEveryCompany = computed(() => !this.currentUser.hasAccess());

  constructor() {
    this.reload();
  }

  /** The compact row's second line: legal name and VAT number. */
  details(tenant: TenantSummary): string {
    return joinDetails(tenant.legalName, tenant.vatNumber);
  }

  openCreateDialog(): void {
    this.openDialog(undefined);
  }

  openEditDialog(tenant: TenantSummary): void {
    this.openDialog(tenant);
  }

  private openDialog(tenant: TenantSummary | undefined): void {
    const data: TenantFormDialogData = {
      tenant,
      currentTenantId: this.currentUser.user()?.tenantId ?? null,
    };
    this.dialog
      .open<TenantFormDialogComponent, TenantFormDialogData, TenantSummary>(
        TenantFormDialogComponent,
        { data },
      )
      .afterClosed()
      .subscribe((saved) => {
        if (!saved) {
          return;
        }
        this.reload();
        // A new company may list the caller as its Admin, and a rename shows in the switcher.
        void this.currentUser.refresh();
      });
  }

  private reload(): void {
    this.loading.set(true);
    this.platformTenants.getAll().subscribe({
      next: (tenants) => {
        this.tenants.set(tenants);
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
