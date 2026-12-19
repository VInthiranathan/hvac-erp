import { firstValueFrom, Observable, takeUntil } from 'rxjs';
import { MAX_PAGE_SIZE, PagedResult } from '../../core/models/paging.model';
import { DataTableColumn } from './data-table.model';

export type ExportFormat = 'csv' | 'xlsx';
type Cell = string | number;

interface TableExport<T> {
  load: (page: number) => Observable<PagedResult<T>>;
  total: number;
  identify: (row: T) => unknown;
  columns: readonly DataTableColumn<T>[];
  translate: (key: string) => string;
  cancel: Observable<void>;
  progress: (count: number) => void;
}

/** Read one page at a time without moving the on-screen paginator. Never save a known partial result. */
export async function exportRows<T>(job: TableExport<T>): Promise<Cell[][]> {
  const { columns, translate, cancel, total } = job;
  const rows: Cell[][] = [columns.map((column) => translate(column.header))];
  const seen = new Set<unknown>();
  for (let page = 1; seen.size < total; page++) {
    const result = await firstValueFrom(job.load(page).pipe(takeUntil(cancel)));
    if (
      result.page !== page ||
      result.total !== total ||
      result.items.length !== Math.min(MAX_PAGE_SIZE, total - seen.size)
    ) {
      throw new Error('List changed during export');
    }
    for (const row of result.items) {
      const id = job.identify(row);
      if (seen.has(id)) throw new Error('Repeated row during export');
      seen.add(id);
      rows.push(rowCells(columns, row, translate));
    }
    job.progress(seen.size);
  }
  return rows;
}

function rowCells<T>(
  columns: readonly DataTableColumn<T>[],
  row: T,
  translate: (key: string) => string,
): Cell[] {
  return columns.map((column) => {
    const value = column.exportValue ?? column.value;
    if (!value) throw new Error('Missing export value');
    return value(row, translate) ?? '';
  });
}

/** The header and one line per given row (the selected ones), already loaded: no request. */
export function selectedRows<T>(
  columns: readonly DataTableColumn<T>[],
  rows: readonly T[],
  translate: (key: string) => string,
): Cell[][] {
  return [
    columns.map((column) => translate(column.header)),
    ...rows.map((row) => rowCells(columns, row, translate)),
  ];
}

function csvCell(value: Cell): string {
  // CSV lacks cell types. Protect formula-like text while keeping numeric amounts numeric.
  if (typeof value === 'number') return String(value);
  const prefix = /^[\s\p{Cc}]*[=+@\-＝＋＠－]/u.test(value) ? "'" : '';
  return '"' + prefix + value.replaceAll('"', '""') + '"';
}

export async function exportFile(rows: Cell[][], format: ExportFormat): Promise<Blob> {
  if (format === 'csv') {
    const lines = rows.map((row) => row.map(csvCell).join(',') + '\r\n');
    return new Blob(['\ufeff', ...lines], { type: 'text/csv;charset=utf-8' });
  }
  // Strings stay text (including leading zeros and '='). Only load the workbook writer on demand.
  const { default: writeWorkbook } = await import('write-excel-file/browser');
  return writeWorkbook(rows, {
    stickyRowsCount: 1,
    columns: rows[0].map((header) => ({ width: Math.max(String(header).length + 4, 20) })),
  }).toBlob();
}
