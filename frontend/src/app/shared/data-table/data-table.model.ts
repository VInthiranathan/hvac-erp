/** One column of a {@link DataTableComponent}. */
export interface DataTableColumn<T> {
  /** The column id; an `<ng-template hvacCell="key">` with the same id renders its cells. */
  key: string;
  /** Transloco key of the header. */
  header: string;
  /** The API sort field; the header sorts the list when set. */
  sort?: string;
  /** The cell text when no `hvacCell` template is given. */
  value?: (row: T) => string | number | null | undefined;
  /** Plain counterpart of a templated cell for downloads. Ordinary cells reuse value. */
  exportValue?: (row: T, translate: (key: string) => string) => string | number | null | undefined;
  /** `end` for numbers and amounts, and for the trailing cell of compact rows. */
  align?: 'start' | 'end';
  /**
   * Where the column shows: in the full table (`wide`, the default) or after the summary cell of the
   * compact rows narrow screens get (`compact`).
   */
  layout?: 'wide' | 'compact';
}

/**
 * The stacked cell a list shows on narrow screens instead of its full columns: two lines of text, or
 * an `<ng-template hvacSummaryCell let-row>` given to the table, which replaces them.
 */
export interface DataTableSummary<T> {
  /** Transloco key of the header. */
  header: string;
  /** The API sort field of the header, usually the one of the primary line. */
  sort?: string;
  /** The first, bold line (a name, a number). */
  primary?: (row: T) => string | null | undefined;
  /** The muted second line (code, city, date…); see `joinDetails`. */
  secondary?: (row: T) => string | null | undefined;
}

/** The API sort fields a table's headers use, for `injectListQuery`'s `sortable`. */
export function sortFields<T>(
  columns: readonly DataTableColumn<T>[],
  summary?: DataTableSummary<T>,
): string[] {
  const fields = [...columns.map((column) => column.sort), summary?.sort];
  return [...new Set(fields.filter((field): field is string => !!field))];
}
