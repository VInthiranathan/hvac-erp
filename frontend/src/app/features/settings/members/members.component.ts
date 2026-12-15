import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { MatTableModule } from '@angular/material/table';
import { MatIconModule } from '@angular/material/icon';
import { MatButtonModule } from '@angular/material/button';
import { MatChipsModule } from '@angular/material/chips';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { MatDialog } from '@angular/material/dialog';
import { TranslocoModule, TranslocoService } from '@jsverse/transloco';
import { forkJoin } from 'rxjs';
import { TenantAdminService } from '../../../core/services/tenant-admin.service';
import { LookupsService } from '../../../core/services/lookups.service';
import { CurrentUserService } from '../../../core/services/current-user.service';
import { SnackbarService } from '../../../core/services/snackbar.service';
import { Member, StoreDetail } from '../../../core/models/admin.model';
import { Installer } from '../../../core/models/lookup.model';
import { apiErrorMessage } from '../../../core/utils/api-error';
import { injectCompactLayout } from '../../../core/layout/compact-layout';
import {
  MemberDialogResult,
  MemberFormDialogComponent,
  MemberFormDialogData,
} from './member-form-dialog.component';

/** The current company's members, for its Admin. */
@Component({
  selector: 'hvac-members',
  imports: [
    MatTableModule,
    MatIconModule,
    MatButtonModule,
    MatChipsModule,
    MatProgressSpinnerModule,
    TranslocoModule,
  ],
  templateUrl: './members.component.html',
  styleUrl: './members.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class MembersComponent {
  private admin = inject(TenantAdminService);
  private lookups = inject(LookupsService);
  private currentUser = inject(CurrentUserService);
  private dialog = inject(MatDialog);
  private snackbar = inject(SnackbarService);
  private transloco = inject(TranslocoService);
  private router = inject(Router);

  protected readonly compact = injectCompactLayout();
  protected readonly displayedColumns = computed(() =>
    this.compact() ? ['summary', 'status'] : ['person', 'role', 'stores', 'installer', 'status'],
  );
  protected loading = signal(true);
  protected members = signal<Member[]>([]);
  private stores = signal<StoreDetail[]>([]);
  private installers = signal<Installer[]>([]);
  protected readonly companyName = () => this.currentUser.currentTenant()?.name ?? '';

  private storeNames = computed(() => new Map(this.stores().map((s) => [s.id, s.name])));
  private installerNames = computed(() => new Map(this.installers().map((i) => [i.id, i.name])));

  constructor() {
    this.reload();
  }

  storesLabel(member: Member): string {
    if (member.allStores) {
      return this.transloco.translate('admin.members.allStores');
    }
    const names = this.storeNames();
    return member.storeIds.map((id) => names.get(id) ?? `#${id}`).join(', ');
  }

  installerLabel(member: Member): string {
    return member.installerId === null ? '' : (this.installerNames().get(member.installerId) ?? '');
  }

  openAddDialog(): void {
    this.openDialog(undefined);
  }

  openEditDialog(member: Member): void {
    this.openDialog(member);
  }

  private openDialog(member: Member | undefined): void {
    const data: MemberFormDialogData = {
      member,
      stores: this.stores(),
      installers: this.installers(),
    };
    this.dialog
      .open<MemberFormDialogComponent, MemberFormDialogData, MemberDialogResult>(
        MemberFormDialogComponent,
        { data },
      )
      .afterClosed()
      .subscribe((result) => {
        if (!result) {
          return;
        }
        if (result.member.isYou) {
          // The caller changed their own access: re-read it, and leave the admin screens if it is gone.
          void this.currentUser.refresh().then(() => {
            if (!this.currentUser.isAdmin()) {
              void this.router.navigateByUrl('/');
            } else {
              this.reload();
            }
          });
          return;
        }
        this.reload();
      });
  }

  private reload(): void {
    this.loading.set(true);
    forkJoin({
      members: this.admin.getMembers(),
      stores: this.admin.getStores(),
      installers: this.lookups.getInstallers(),
    }).subscribe({
      next: ({ members, stores, installers }) => {
        this.members.set(members);
        this.stores.set(stores);
        this.installers.set(installers);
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
