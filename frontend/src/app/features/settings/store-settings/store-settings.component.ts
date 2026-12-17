import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  computed,
  inject,
  signal,
} from '@angular/core';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { forkJoin } from 'rxjs';
import { MatIconModule } from '@angular/material/icon';
import { MatButtonModule } from '@angular/material/button';
import { MatChipsModule } from '@angular/material/chips';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { MatDialog } from '@angular/material/dialog';
import { TranslocoModule, TranslocoService } from '@jsverse/transloco';
import { TenantAdminService } from '../../../core/services/tenant-admin.service';
import { CurrentUserService } from '../../../core/services/current-user.service';
import { SnackbarService } from '../../../core/services/snackbar.service';
import { Member, StoreDetail } from '../../../core/models/admin.model';
import { apiErrorMessage } from '../../../core/utils/api-error';
import { SettingsTrailService } from '../layout/settings-trail';
import { COMPANY_STORES, SETTINGS_LEVELS, STORE_INHERITS, sectionsOn } from '../settings-tree';
import { StoreFormDialogComponent } from '../stores/store-form-dialog.component';

/** The members who may work in `storeId`: those given every store, and those given this one. */
export function membersOfStore(members: readonly Member[], storeId: number): Member[] {
  return members.filter((m) => m.allStores || m.storeIds.includes(storeId));
}

/**
 * One store of the current company, the bottom of the settings tree: its details, who works in it,
 * and the settings it takes from its company.
 */
@Component({
  selector: 'hvac-store-settings',
  imports: [
    RouterLink,
    MatIconModule,
    MatButtonModule,
    MatChipsModule,
    MatProgressSpinnerModule,
    TranslocoModule,
  ],
  templateUrl: './store-settings.component.html',
  styleUrl: './store-settings.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class StoreSettingsComponent {
  private admin = inject(TenantAdminService);
  private currentUser = inject(CurrentUserService);
  private dialog = inject(MatDialog);
  private snackbar = inject(SnackbarService);
  private transloco = inject(TranslocoService);
  private trail = inject(SettingsTrailService);

  private readonly storeId = Number(inject(ActivatedRoute).snapshot.paramMap.get('storeId'));

  protected readonly storesLink = COMPANY_STORES;
  protected readonly membersLink = `${SETTINGS_LEVELS.find((l) => l.key === 'company')!.route}/members`;
  protected readonly companyRoute = SETTINGS_LEVELS.find((l) => l.key === 'company')!.route;
  protected readonly inherits = computed(() =>
    sectionsOn(STORE_INHERITS, (module) => this.currentUser.moduleOn(module)),
  );

  protected loading = signal(true);
  protected store = signal<StoreDetail | null>(null);
  private members = signal<Member[]>([]);
  protected readonly people = computed(() => membersOfStore(this.members(), this.storeId));
  protected readonly companyName = computed(() => this.currentUser.currentTenant()?.name ?? '');

  constructor() {
    inject(DestroyRef).onDestroy(() => this.trail.detail.set(null));
    this.reload();
  }

  edit(): void {
    const store = this.store();
    if (!store) return;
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
    forkJoin({ stores: this.admin.getStores(), members: this.admin.getMembers() }).subscribe({
      next: ({ stores, members }) => {
        const store = stores.find((s) => s.id === this.storeId) ?? null;
        this.store.set(store);
        this.members.set(members);
        this.trail.detail.set(store?.name ?? null);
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
