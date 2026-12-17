import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { NgTemplateOutlet } from '@angular/common';
import { ActivatedRoute } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { MatChipsModule } from '@angular/material/chips';
import { MatDialog } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatSelectModule } from '@angular/material/select';
import { TranslocoModule } from '@jsverse/transloco';
import { ReferenceEntry } from '../../../core/models/lookup.model';
import {
  ReferenceListKind,
  ReferenceListsService,
} from '../../../core/services/reference-lists.service';
import { DataTableCellDirective } from '../../../shared/data-table/data-table-cell.directive';
import { DataTableComponent } from '../../../shared/data-table/data-table.component';
import { sortFields } from '../../../shared/data-table/data-table.model';
import { injectListQuery } from '../../../shared/data-table/list-query';
import { injectPagedList } from '../../../shared/data-table/paged-list';
import {
  ReferenceEntryDialogComponent,
  ReferenceEntryDialogData,
  ReferenceEntryDialogResult,
} from './reference-entry-dialog.component';
import { REFERENCE_LISTS } from './reference-lists';

/**
 * One of the company's reference lists (installers, operators, client sources; the route's
 * `data.list`), for its Admin: add, edit, retire and — while nothing names it — delete an entry.
 */
@Component({
  selector: 'hvac-reference-list',
  imports: [
    NgTemplateOutlet,
    DataTableComponent,
    DataTableCellDirective,
    MatButtonModule,
    MatChipsModule,
    MatFormFieldModule,
    MatIconModule,
    MatSelectModule,
    TranslocoModule,
  ],
  templateUrl: './reference-list.component.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ReferenceListComponent {
  private readonly lists = inject(ReferenceListsService);
  private readonly dialog = inject(MatDialog);

  protected readonly config =
    REFERENCE_LISTS[inject(ActivatedRoute).snapshot.data['list'] as ReferenceListKind];
  protected readonly texts = `referenceLists.${this.config.kind}`;
  protected readonly query = injectListQuery({
    sort: this.config.sort,
    sortable: sortFields(this.config.columns, this.config.summary),
    filters: { active: 'bool' },
  });
  protected readonly entries = injectPagedList(this.query.request, (request) =>
    this.lists.list<ReferenceEntry>(this.config.kind, request),
  );

  protected setActive(active: boolean | null): void {
    this.query.setFilter('active', active);
  }

  protected openCreate(): void {
    this.open(undefined);
  }

  protected openEdit(entry: ReferenceEntry): void {
    this.open(entry);
  }

  private open(entry: ReferenceEntry | undefined): void {
    this.dialog
      .open<ReferenceEntryDialogComponent, ReferenceEntryDialogData, ReferenceEntryDialogResult>(
        ReferenceEntryDialogComponent,
        { data: { config: this.config, entry }, width: '560px' },
      )
      .afterClosed()
      .subscribe((result) => {
        if (result) this.entries.reload();
      });
  }
}
