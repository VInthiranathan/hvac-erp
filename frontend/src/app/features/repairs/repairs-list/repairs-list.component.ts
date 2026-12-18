import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { formatDate, DatePipe, DecimalPipe } from '@angular/common';
import { Router } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { MatChipsModule } from '@angular/material/chips';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatSelectModule } from '@angular/material/select';
import { MatTooltipModule } from '@angular/material/tooltip';
import { TranslocoModule } from '@jsverse/transloco';
import { RepairListItem, RepairStatus, RepairType } from '../../../core/models/repair.model';
import { RepairsService } from '../../../core/services/repairs.service';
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
import { REPAIR_STATUSES, repairStatusColorClass } from '../repair-status';

const TYPES: readonly RepairType[] = ['Repair', 'Revision'];

const COLUMNS: DataTableColumn<RepairListItem>[] = [
  {
    key: 'type',
    header: 'repairs.type',
    sort: 'type',
    exportValue: (r, t) =>
      t('repairs.types.' + r.type) + (r.urgent ? ' · ' + t('repairs.urgent') : ''),
  },
  { key: 'client', header: 'repairs.client', sort: 'client', value: (r) => r.clientName },
  { key: 'brand', header: 'repairs.brand', sort: 'brand', value: (r) => r.brand || '-' },
  {
    key: 'status',
    header: 'repairs.status',
    sort: 'status',
    exportValue: (r, t) => t('repairs.statuses.' + r.status),
  },
  {
    key: 'total',
    header: 'repairs.total',
    sort: 'total',
    align: 'end',
    exportValue: (r) => r.total,
  },
  {
    key: 'insertedAt',
    header: 'repairs.insertedAt',
    sort: 'insertedAt',
    exportValue: (r) => formatDate(r.insertedAt, 'dd/MM/yyyy', 'en'),
  },
  // Narrow screens: after the client, type, brand and date, the status over the total.
  { key: 'statusAndTotal', header: 'repairs.status', layout: 'compact' },
];

const SUMMARY: DataTableSummary<RepairListItem> = { header: 'repairs.client', sort: 'client' };

/** Repairs and revisions: paged, sorted and searched on the server, filtered by status, type and urgency. */
@Component({
  selector: 'hvac-repairs-list',
  imports: [
    DatePipe,
    DecimalPipe,
    DataTableComponent,
    DataTableCellDirective,
    DataTableSummaryCellDirective,
    MatButtonModule,
    MatChipsModule,
    MatFormFieldModule,
    MatIconModule,
    MatSelectModule,
    MatTooltipModule,
    TranslocoModule,
  ],
  templateUrl: './repairs-list.component.html',
  styleUrl: './repairs-list.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class RepairsListComponent {
  private readonly repairsService = inject(RepairsService);
  private readonly router = inject(Router);

  protected readonly columns = COLUMNS;
  protected readonly summary = SUMMARY;
  protected readonly statuses = REPAIR_STATUSES;
  protected readonly types = TYPES;
  protected readonly query = injectListQuery({
    viewId: 'repairs',
    sort: 'insertedAt:desc',
    sortable: sortFields(COLUMNS, SUMMARY),
    filters: { status: REPAIR_STATUSES, type: TYPES, urgent: 'bool' },
  });
  protected readonly repairs = injectPagedList(this.query.request, (request) =>
    this.repairsService.list(request),
  );

  protected statusClass(status: RepairStatus): string {
    return repairStatusColorClass(status);
  }

  protected openNew(): void {
    void this.router.navigate(['/repairs', 'new']);
  }

  protected openDetail(repair: RepairListItem): void {
    void this.router.navigate(['/repairs', repair.id]);
  }
}
