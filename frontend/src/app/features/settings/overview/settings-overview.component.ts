import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { MatIconModule } from '@angular/material/icon';
import { MatButtonModule } from '@angular/material/button';
import { MatChipsModule } from '@angular/material/chips';
import { TranslocoModule } from '@jsverse/transloco';
import { CurrentUserService } from '../../../core/services/current-user.service';
import { TenantAdminService } from '../../../core/services/tenant-admin.service';
import { StoreDetail } from '../../../core/models/admin.model';
import {
  COMPANY_STORES,
  SettingsLevel,
  SettingsLevelKey,
  storeSettingsLink,
  visibleSettingsLevels,
} from '../settings-tree';

/**
 * The settings tree. At `/settings` it shows every level the user may open — the deployment, then
 * the current company with its stores — and at `/settings/deployment` or `/settings/company`
 * (route data `level`) that level alone. Each section opens its screen; each store drills down to
 * its own page.
 */
@Component({
  selector: 'hvac-settings-overview',
  imports: [RouterLink, MatIconModule, MatButtonModule, MatChipsModule, TranslocoModule],
  templateUrl: './settings-overview.component.html',
  styleUrl: './settings-overview.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SettingsOverviewComponent {
  private currentUser = inject(CurrentUserService);
  private admin = inject(TenantAdminService);

  /** The one level this page shows, or null for the whole tree. */
  protected readonly only = (inject(ActivatedRoute).snapshot.data['level'] ??
    null) as SettingsLevelKey | null;

  protected readonly levels = computed<SettingsLevel[]>(() =>
    visibleSettingsLevels({
      isAdmin: this.currentUser.isAdmin(),
      isPlatformAdmin: this.currentUser.isPlatformAdmin(),
      moduleOn: (module) => this.currentUser.moduleOn(module),
    }).filter((level) => this.only === null || level.key === this.only),
  );

  protected readonly companyName = computed(() => this.currentUser.currentTenant()?.name ?? '');
  protected readonly storesLink = COMPANY_STORES;

  /** The current company's stores, inactive ones included; loaded when the company level shows. */
  protected readonly stores = signal<StoreDetail[] | null>(null);

  constructor() {
    if (this.levels().some((level) => level.key === 'company')) {
      // The stores row is a shortcut: the screens behind it report their own errors.
      this.admin
        .getStores()
        .subscribe({ next: (stores) => this.stores.set(stores), error: () => this.stores.set([]) });
    }
  }

  protected storeLink(store: StoreDetail): string {
    return storeSettingsLink(store.id);
  }
}
