import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { DatePipe, NgTemplateOutlet } from '@angular/common';
import { RouterLink } from '@angular/router';
import { provideNativeDateAdapter } from '@angular/material/core';
import { MatButtonModule } from '@angular/material/button';
import { MatChipsModule } from '@angular/material/chips';
import { MatDatepickerModule } from '@angular/material/datepicker';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import { MatTooltipModule } from '@angular/material/tooltip';
import { TranslocoModule } from '@jsverse/transloco';
import { catchError, of } from 'rxjs';
import {
  AUDIT_ACTIONS,
  AUDITED_ENTITY_TYPES,
  AuditAction,
  AuditChange,
  AuditEntry,
  AuditListQuery,
  AuditValue,
} from '../../../core/models/audit.model';
import { AuditService } from '../../../core/services/audit.service';
import { TenantAdminService } from '../../../core/services/tenant-admin.service';
import { fromLocalDateIso, localDayStart, toLocalDateIso } from '../../../core/utils/date.util';
import {
  DataTableCellDirective,
  DataTableSummaryCellDirective,
} from '../../../shared/data-table/data-table-cell.directive';
import { DataTableComponent } from '../../../shared/data-table/data-table.component';
import {
  DataTableColumn,
  DataTableSummary,
  sortFields,
} from '../../../shared/data-table/data-table.model';
import { injectListQuery } from '../../../shared/data-table/list-query';
import { injectPagedList } from '../../../shared/data-table/paged-list';
import { storeSettingsLink } from '../settings-tree';

/** How many changes an entry shows before "show all". */
export const CHANGES_SHOWN = 3;

const COLUMNS: DataTableColumn<AuditEntry>[] = [
  { key: 'at', header: 'audit.at', sort: 'at' },
  { key: 'user', header: 'audit.user', sort: 'user' },
  { key: 'entity', header: 'audit.entity', sort: 'entityType' },
  { key: 'action', header: 'audit.action' },
  { key: 'changes', header: 'audit.changes' },
  // Narrow screens: after the record, the action, who and when, the action's chip.
  { key: 'actionState', header: 'audit.action', layout: 'compact' },
];

const SUMMARY: DataTableSummary<AuditEntry> = { header: 'audit.entity', sort: 'entityType' };

/** A recorded value as text: an empty one as a dash, anything structured as JSON. */
export function auditValueText(value: AuditValue | null): string {
  if (value === null || value === '') {
    return '—';
  }
  return typeof value === 'object' ? JSON.stringify(value) : String(value);
}

/** The screen that opens a record of this kind, if the app has one. */
export function auditRecordLink(entry: AuditEntry): string | null {
  const id = Number(entry.entityId);
  if (!Number.isSafeInteger(id) || id < 1) {
    return null;
  }
  switch (entry.entityType) {
    case 'Quote':
      return `/quotes/${id}`;
    case 'Repair':
      return `/repairs/${id}`;
    case 'ScheduledInstallation':
      return `/installations/${id}`;
    case 'Store':
      return storeSettingsLink(id);
    default:
      return null;
  }
}

/**
 * The company's audit trail, for its Admins: who created, changed, deleted or exported which record,
 * and when — newest first, narrowed by kind of record, action, person and days. A row narrows the
 * list to that record's history. Personal data, secrets and documents show as changed without their
 * values, as the server records them.
 */
@Component({
  selector: 'hvac-audit-trail',
  imports: [
    DatePipe,
    NgTemplateOutlet,
    RouterLink,
    DataTableComponent,
    DataTableCellDirective,
    DataTableSummaryCellDirective,
    MatButtonModule,
    MatChipsModule,
    MatDatepickerModule,
    MatFormFieldModule,
    MatIconModule,
    MatInputModule,
    MatSelectModule,
    MatTooltipModule,
    TranslocoModule,
  ],
  providers: [provideNativeDateAdapter()],
  templateUrl: './audit-trail.component.html',
  styleUrl: './audit-trail.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AuditTrailComponent {
  private readonly audit = inject(AuditService);
  private readonly admin = inject(TenantAdminService);

  protected readonly columns = COLUMNS;
  protected readonly summary = SUMMARY;
  protected readonly entityTypes = AUDITED_ENTITY_TYPES;
  protected readonly actions = AUDIT_ACTIONS;
  protected readonly changesShown = CHANGES_SHOWN;
  protected readonly valueText = auditValueText;
  protected readonly recordLink = auditRecordLink;

  protected readonly query = injectListQuery({
    sort: 'at:desc',
    sortable: sortFields(COLUMNS, SUMMARY),
    filters: {
      entityType: 'text',
      entityId: 'text',
      userId: 'text',
      action: AUDIT_ACTIONS,
      from: 'date',
      to: 'date',
    },
  });

  /**
   * The request: the picked days become instants, from the first day's local midnight to the
   * midnight after the last day (the API's `to` is exclusive).
   */
  private readonly request = computed<AuditListQuery>(
    () => {
      const { from, to, ...rest } = this.query.request();
      const start = localDayStart(from);
      const end = localDayStart(to, 1);
      return { ...rest, ...(start ? { from: start } : {}), ...(end ? { to: end } : {}) };
    },
    { equal: (a, b) => JSON.stringify(a) === JSON.stringify(b) },
  );
  protected readonly entries = injectPagedList(this.request, (request) => this.audit.list(request));

  /** The people to filter by: the company's members, by name. Without them the filter still works from the URL. */
  protected readonly members = toSignal(
    this.admin.getMembers().pipe(catchError(() => of([]))),
    { initialValue: [] },
  );
  protected readonly people = computed(() =>
    this.members()
      .map((m) => ({ userId: m.userId, name: m.displayName || m.email }))
      .sort((a, b) => a.name.localeCompare(b.name)),
  );

  // The days as text first, so the pickers get a new Date only when the day itself changes.
  private readonly fromIso = computed(() => this.query.state().filters.from);
  private readonly toIso = computed(() => this.query.state().filters.to);
  protected readonly fromDay = computed(() => fromLocalDateIso(this.fromIso()));
  protected readonly toDay = computed(() => fromLocalDateIso(this.toIso()));

  /** The record whose history the list is narrowed to, if any. */
  protected readonly record = computed(() => {
    const { entityType, entityId } = this.query.state().filters;
    return entityType && entityId ? { entityType, entityId } : null;
  });

  /** Entries whose changes are all shown. */
  protected readonly expanded = signal<ReadonlySet<number>>(new Set());

  /** A day picked or typed (null when cleared or unreadable) becomes the `yyyy-MM-dd` filter. */
  protected setDay(key: 'from' | 'to', day: Date | null): void {
    this.query.setFilter(key, day ? toLocalDateIso(day) : null);
  }

  /** A kind of record picked: a narrowing to one record of another kind no longer applies. */
  protected setEntityType(entityType: string | null): void {
    this.query.setFilters({ entityType, entityId: null });
  }

  /** Narrows the list to one record's history. */
  protected showHistory(entry: AuditEntry): void {
    this.query.setFilters({ entityType: entry.entityType, entityId: entry.entityId });
  }

  protected clearRecord(): void {
    this.query.setFilters({ entityId: null });
  }

  protected visibleChanges(entry: AuditEntry): AuditChange[] {
    return this.expanded().has(entry.id) ? entry.changes : entry.changes.slice(0, CHANGES_SHOWN);
  }

  protected toggleChanges(entry: AuditEntry, event: Event): void {
    event.stopPropagation();
    const next = new Set(this.expanded());
    if (!next.delete(entry.id)) {
      next.add(entry.id);
    }
    this.expanded.set(next);
  }

  /** Chip colour per action, from the quote statuses' palette. */
  protected chipClass(action: AuditAction): string {
    const variant = {
      Created: 'closed',
      Updated: 'scheduled',
      Deleted: 'urgent',
      Exported: 'surveyed',
    }[action];
    return `status-chip status-chip--${variant}`;
  }

  protected isBoolean(value: AuditValue | null): value is boolean {
    return typeof value === 'boolean';
  }
}
