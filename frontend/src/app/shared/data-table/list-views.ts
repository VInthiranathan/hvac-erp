import { computed, inject, InjectionToken, Signal, signal } from '@angular/core';
import { AuthService } from '../../core/services/auth.service';
import { CurrentUserService } from '../../core/services/current-user.service';

/** Resolved after the member guard. An unavailable profile must never get a shared namespace. */
export const LIST_VIEW_SCOPE = new InjectionToken<Signal<string | null>>('List view scope');

export function listViewScope(): Signal<string | null> {
  const auth = inject(AuthService);
  const profile = inject(CurrentUserService);
  return computed(() => {
    const id = auth.currentUser()?.id;
    const user = profile.user();
    return id && user?.tenantId ? JSON.stringify([id, user.tenantId, user.storeId]) : null;
  });
}

/** Only the list's own URL parameters. No row contents, account details or other route state. */
export type ViewParams = Record<string, string>;
interface NamedView {
  name: string;
  params: ViewParams;
}

function isParams(value: unknown): value is ViewParams {
  return (
    !!value &&
    typeof value === 'object' &&
    !Array.isArray(value) &&
    Object.values(value).every((v) => typeof v === 'string')
  );
}

/** Explicit saves survive a restart. Automatic history lasts only for this tab. */
export class ListViews {
  private readonly entries = signal<NamedView[]>([]);
  readonly names = computed(() => this.entries().map((entry) => entry.name));
  readonly error = signal('');
  readonly active = computed(() => this.scope() === this.owner);
  private readonly owner: string;
  private readonly key: string;

  constructor(
    private readonly scope: Signal<string | null>,
    list: string,
    private readonly capture: () => ViewParams,
    private readonly navigate: (params: ViewParams) => void,
  ) {
    const owner = scope();
    if (!owner) throw new Error('A list view needs a signed-in member.');
    this.owner = owner;
    this.key = 'hvac-views-v1:' + owner + ':' + list;
    try {
      const data: unknown = JSON.parse(localStorage.getItem(this.key) ?? '[]');
      if (Array.isArray(data)) {
        this.entries.set(
          data.filter(
            (v) =>
              v &&
              typeof v.name === 'string' &&
              v.name.trim() &&
              v.name.length <= 60 &&
              isParams(v.params),
          ),
        );
      }
    } catch {
      this.error.set('table.viewsUnavailable');
    }
  }

  last(): ViewParams | null {
    try {
      const value: unknown = JSON.parse(sessionStorage.getItem(this.key) ?? 'null');
      return this.active() && isParams(value) ? value : null;
    } catch {
      return null;
    }
  }

  remember(): void {
    if (!this.active()) return;
    const params = this.capture();
    try {
      if (Object.keys(params).length) sessionStorage.setItem(this.key, JSON.stringify(params));
      else sessionStorage.removeItem(this.key);
    } catch {
      // Navigation still works in a browser with storage disabled.
    }
  }

  save(raw: string): boolean {
    const name = raw.trim();
    if (!name || name.length > 60 || !this.active()) return false;
    if (this.names().some((n) => n.toLowerCase() === name.toLowerCase())) {
      this.error.set('table.duplicateView');
      return false;
    }
    return this.write([...this.entries(), { name, params: this.capture() }]);
  }

  remove(name: string): void {
    this.write(this.entries().filter((v) => v.name !== name));
  }

  apply(name?: string): void {
    if (!this.active()) return;
    const params = name === undefined ? {} : this.entries().find((v) => v.name === name)?.params;
    if (params) this.navigate(params);
  }

  private write(entries: NamedView[]): boolean {
    if (!this.active()) return false;
    try {
      if (entries.length) localStorage.setItem(this.key, JSON.stringify(entries));
      else localStorage.removeItem(this.key);
      this.entries.set(entries);
      this.error.set('');
      return true;
    } catch {
      this.error.set('table.viewsUnavailable');
      return false;
    }
  }
}
