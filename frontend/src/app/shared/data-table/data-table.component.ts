import {
  ChangeDetectionStrategy,
  Component,
  computed,
  contentChild,
  contentChildren,
  effect,
  inject,
  input,
  output,
  signal,
  TemplateRef,
  untracked,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { NgTemplateOutlet } from '@angular/common';
import { MatButtonModule } from '@angular/material/button';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatMenuModule } from '@angular/material/menu';
import { MatPaginatorIntl, MatPaginatorModule, PageEvent } from '@angular/material/paginator';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { MatSortModule, Sort } from '@angular/material/sort';
import { MatTableModule } from '@angular/material/table';
import { TranslocoModule, TranslocoService } from '@jsverse/transloco';
import { debounceTime, map, ReplaySubject } from 'rxjs';
import { safeFileName, saveFile } from '../../core/utils/save-file';
import { exportFile, ExportFormat, exportRows, selectedRows } from './table-export';
import { TableSelection } from './table-selection';
import { injectCompactLayout } from '../../core/layout/compact-layout';
import {
  DataTableCellContext,
  DataTableCellDirective,
  DataTableSummaryCellDirective,
} from './data-table-cell.directive';
import { DataTableColumn, DataTableSummary } from './data-table.model';
import { DataTablePaginatorIntl } from './data-table-paginator-intl';
import { ListQueryControls } from './list-query';
import { PagedList } from './paged-list';

/** The column id and sort-header id of the compact rows' summary cell. */
export const SUMMARY_COLUMN = '-summary';

/** The column id of the row checkboxes when the table takes a selection. */
export const SELECT_COLUMN = '-select';

/** How long the search box waits after the last keystroke before it searches. */
export const SEARCH_DEBOUNCE_MS = 300;

/**
 * The list grid every list screen uses: server-side paging, sorting and search driven by a
 * {@link ListQueryControls} (kept in the URL), rows from a {@link PagedList}, compact rows on narrow
 * screens, and loading, empty and error states. Filters go in as content marked `hvacTableFilters`;
 * custom cells as `<ng-template hvacCell="key" let-row>`, a custom summary cell as
 * `<ng-template hvacSummaryCell let-row>`. Given a `[selection]`, rows get checkboxes and a bar
 * offers "Export selected" and the bulk actions projected as content marked `hvacBulkActions`.
 */
@Component({
  selector: 'hvac-data-table',
  imports: [
    NgTemplateOutlet,
    ReactiveFormsModule,
    MatButtonModule,
    MatCheckboxModule,
    MatFormFieldModule,
    MatIconModule,
    MatInputModule,
    MatMenuModule,
    MatPaginatorModule,
    MatProgressBarModule,
    MatProgressSpinnerModule,
    MatSortModule,
    MatTableModule,
    TranslocoModule,
  ],
  providers: [{ provide: MatPaginatorIntl, useClass: DataTablePaginatorIntl }],
  templateUrl: './data-table.component.html',
  styleUrl: './data-table.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class DataTableComponent<T> {
  /** The columns, in order; see {@link DataTableColumn.layout} for narrow screens. */
  readonly columns = input.required<readonly DataTableColumn<T>[]>();
  /** The stacked cell of narrow screens; without it they get the full columns. */
  readonly summary = input<DataTableSummary<T>>();
  /** The list's paging, sort and search state. */
  readonly query = input.required<ListQueryControls>();
  /** The rows. */
  readonly list = input.required<PagedList<T>>();
  /** Transloco key naming the table for screen readers. */
  readonly label = input.required<string>();
  /** Transloco key of the search box's label; no search box without it. */
  readonly searchLabel = input<string>();
  /** Transloco key of the text shown when the list is empty and nothing narrows it. */
  readonly emptyText = input('table.empty');
  /** Ticked rows for bulk actions; no checkboxes without it. */
  readonly selection = input<TableSelection<T>>();
  /** What identifies a row across reloads. */
  readonly trackBy = input<(row: T) => unknown>((row) => (row as { id?: unknown }).id ?? row);

  /** A row was clicked or opened with the keyboard. */
  readonly rowClick = output<T>();

  protected readonly compact = injectCompactLayout();
  protected readonly searchControl = new FormControl('', { nonNullable: true });
  /** The search box's text as a signal: the clear button follows it under OnPush, URL changes included. */
  protected readonly searchText = signal('');
  protected readonly summaryColumn = SUMMARY_COLUMN;
  protected readonly selectColumn = SELECT_COLUMN;

  private readonly cells = contentChildren(DataTableCellDirective);
  protected readonly summaryCell = contentChild(DataTableSummaryCellDirective);
  protected readonly cellTemplates = computed(() => {
    const templates = new Map<string, TemplateRef<DataTableCellContext>>();
    for (const cell of this.cells()) {
      templates.set(cell.key(), cell.template);
    }
    return templates;
  });

  protected readonly result = computed(() => this.list().result());
  protected readonly rows = computed(() => this.result()?.items ?? []);
  protected readonly showSummary = computed(() => this.compact() && !!this.summary());
  protected readonly viewsOpen = signal(false);
  protected readonly viewName = new FormControl('', { nonNullable: true });
  protected readonly columnPickerOpen = signal(false);
  protected readonly wideColumns = computed(() =>
    this.columns().filter((column) => (column.layout ?? 'wide') === 'wide'),
  );
  private readonly defaultColumnKeys = computed(() =>
    this.wideColumns().map((column) => column.key),
  );
  /** A pasted or old URL cannot introduce unknown, duplicate or compact-only columns. */
  protected readonly visibleColumnKeys = computed(() => {
    const defaults = this.defaultColumnKeys();
    const keys = [...new Set(this.query().columnKeys() ?? defaults)].filter((key) =>
      defaults.includes(key),
    );
    return keys.length ? keys : defaults;
  });
  /** Visible columns in their chosen order, followed by hidden columns in their default order. */
  protected readonly pickerColumns = computed(() => {
    const visible = this.visibleColumnKeys();
    const columns = this.wideColumns();
    return [
      ...visible.map((key) => columns.find((column) => column.key === key)!),
      ...columns.filter((column) => !visible.includes(column.key)),
    ];
  });
  protected readonly displayedColumns = computed(() => {
    const columns = this.columns();
    const keys = this.showSummary()
      ? [SUMMARY_COLUMN, ...columns.filter((c) => c.layout === 'compact').map((c) => c.key)]
      : this.visibleColumnKeys();
    return this.selection() ? [SELECT_COLUMN, ...keys] : keys;
  });
  /** The header checkbox: every, some or none of this page's rows ticked. */
  protected readonly pageSelection = computed(() => this.selection()?.state(this.rows()) ?? 'none');
  /** The chosen wide columns in order: what a download writes, on a phone too. */
  protected readonly exportColumns = computed(() =>
    this.pickerColumns().slice(0, this.visibleColumnKeys().length),
  );

  /** The sort header showing the arrow: the summary's when it sorts by the current field. */
  protected readonly sortActive = computed(() => {
    const field = this.query().state().sort.field;
    return this.showSummary() && this.summary()?.sort === field ? SUMMARY_COLUMN : field;
  });
  protected readonly sortDirection = computed(() => this.query().state().sort.direction);

  protected readonly trackRow = (_: number, row: T) => this.trackBy()(row);

  /** The search term last sent to the query, so its own echo from the URL does not overwrite typing. */
  private sentSearch = '';

  private readonly i18n = inject(TranslocoService);
  private exportCancel?: ReplaySubject<void>;
  protected readonly exported = signal<number | null>(null);
  protected readonly exportFailed = signal(false);
  protected readonly exportRequest = computed(() => {
    const query = this.query();
    const list = this.list();
    const total = this.result()?.total;
    const state = query.state();
    if (
      !total ||
      !list.exportLoader ||
      list.loading() ||
      list.failed() ||
      query.views?.active() === false ||
      this.searchText().trim() !== state.search
    )
      return null;
    return { total, columns: this.exportColumns(), load: list.exportLoader() };
  });

  constructor() {
    // A changed query, column layout, scope or a destroyed table invalidates the download.
    effect((onCleanup) => {
      this.exportRequest();
      this.exportFailed.set(false);
      onCleanup(() => this.cancelExport());
    });

    // Rows ticked under another search or filter may no longer be on the list: start over.
    let narrowing: string | undefined;
    effect(() => {
      const { search, filters } = this.query().state();
      const key = JSON.stringify([search, filters]);
      if (narrowing !== undefined && key !== narrowing) untracked(() => this.selection()?.clear());
      narrowing = key;
    });

    effect(() => {
      const search = this.query().state().search;
      if (search !== this.sentSearch) {
        this.sentSearch = search;
        this.searchControl.setValue(search, { emitEvent: false });
        this.searchText.set(search);
      }
    });

    this.searchControl.valueChanges
      .pipe(takeUntilDestroyed())
      .subscribe((value) => this.searchText.set(value));
    this.searchControl.valueChanges
      .pipe(
        map((value) => value.trim()),
        debounceTime(SEARCH_DEBOUNCE_MS),
        takeUntilDestroyed(),
      )
      // `search` skips a term already sent; no distinctUntilChanged, which would also skip a term
      // typed again after the URL (back button, clear) changed it in between.
      .subscribe((term) => {
        if (term === this.searchControl.value.trim()) this.search(term);
      });

    // A page past the end (rows deleted, an old link): go to the last page there is.
    effect(() => {
      const result = this.result();
      if (result && result.items.length === 0 && result.total > 0 && result.page > 1) {
        this.query().setPage(Math.ceil(result.total / result.size), result.size, {
          replaceUrl: true,
        });
      }
    });
  }

  /** The sort-header id of a column: its API sort field, or a non-sortable id of its own. */
  protected sortId(column: DataTableColumn<T>): string {
    return column.sort ?? `-${column.key}`;
  }

  protected toggleColumn(key: string, checked: boolean): void {
    const visible = this.visibleColumnKeys();
    if (!this.defaultColumnKeys().includes(key) || visible.includes(key) === checked) {
      return;
    }
    // At least one wide column must stay visible (also enforced for hand-edited URLs).
    if (!checked && visible.length === 1) {
      return;
    }
    this.setColumnKeys(checked ? [...visible, key] : visible.filter((column) => column !== key));
  }

  protected moveColumn(key: string, direction: -1 | 1): void {
    const keys = [...this.visibleColumnKeys()];
    const index = keys.indexOf(key);
    const next = index + direction;
    if (index < 0 || next < 0 || next >= keys.length) {
      return;
    }
    [keys[index], keys[next]] = [keys[next], keys[index]];
    this.setColumnKeys(keys);
  }

  protected resetColumns(): void {
    this.query().setColumnKeys(null);
  }

  private setColumnKeys(keys: readonly string[]): void {
    const defaults = this.defaultColumnKeys();
    const isDefault =
      keys.length === defaults.length && keys.every((key, i) => key === defaults[i]);
    this.query().setColumnKeys(isDefault ? null : keys);
  }

  protected onSort(sort: Sort): void {
    const field = sort.active === SUMMARY_COLUMN ? this.summary()?.sort : sort.active;
    if (field) {
      this.query().setSort({ field, direction: sort.direction === 'desc' ? 'desc' : 'asc' });
    }
  }

  protected onPage(event: PageEvent): void {
    this.query().setPage(event.pageIndex + 1, event.pageSize);
  }

  protected cancelExport(): void {
    this.exportCancel?.next();
    this.exportCancel = undefined;
    this.exported.set(null);
  }

  protected async download(format: ExportFormat): Promise<void> {
    const request = this.exportRequest();
    if (!request || this.exportCancel) return;
    const cancel = new ReplaySubject<void>(1);
    this.exportCancel = cancel;
    this.exportFailed.set(false);
    this.exported.set(0);
    const language = this.i18n.getActiveLang();
    const translate = (key: string) => this.i18n.translate<string>(key, {}, language);
    try {
      const rows = await exportRows({
        ...request,
        identify: this.trackBy(),
        translate,
        cancel,
        progress: (count) => {
          if (this.exportCancel === cancel) this.exported.set(count);
        },
      });
      if (this.exportCancel !== cancel) return;
      const blob = await exportFile(rows, format);
      if (this.exportCancel === cancel && request === this.exportRequest()) {
        saveFile(blob, safeFileName(translate(this.label())) + '.' + format);
      }
    } catch {
      if (this.exportCancel === cancel) this.exportFailed.set(true);
    } finally {
      if (this.exportCancel === cancel) this.cancelExport();
    }
  }

  /** Writes the ticked rows as they were when ticked, in the chosen columns; no request. */
  protected async downloadSelected(format: ExportFormat): Promise<void> {
    const selection = this.selection();
    if (!selection?.count()) return;
    const language = this.i18n.getActiveLang();
    const translate = (key: string) => this.i18n.translate<string>(key, {}, language);
    try {
      const rows = selectedRows(this.exportColumns(), selection.rows(), translate);
      saveFile(
        await exportFile(rows, format),
        safeFileName(translate(this.label())) + '.' + format,
      );
    } catch {
      this.exportFailed.set(true);
    }
  }

  protected saveView(): void {
    if (this.query().views?.save(this.viewName.value)) this.viewName.reset();
  }

  protected applyView(name?: string): void {
    // Cancel an uncommitted debounced search even if the new view has the same search term.
    this.searchControl.setValue(this.query().state().search, { emitEvent: false });
    this.searchText.set(this.searchControl.value);
    this.query().views?.apply(name);
    this.viewsOpen.set(false);
  }

  protected clearSearch(): void {
    this.searchControl.setValue('', { emitEvent: false });
    this.searchText.set('');
    this.search('');
  }

  protected open(row: T, event?: Event): void {
    event?.preventDefault();
    this.rowClick.emit(row);
  }

  private search(term: string): void {
    if (term !== this.sentSearch) {
      this.sentSearch = term;
      this.query().setSearch(term);
    }
  }
}
