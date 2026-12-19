import { computed, signal } from '@angular/core';

/** The most rows one selection holds; the API's bulk endpoints accept as many ids. */
export const MAX_SELECTION = 500;

/** Whether every, some or none of the given rows are selected (the header checkbox). */
export type SelectionState = 'all' | 'some' | 'none';

/**
 * The rows a list screen has ticked for a bulk action, kept by id across pages and sorts. The screen
 * creates it and gives it to `hvac-data-table` as `[selection]`; the table clears it when the search
 * or a filter changes, the screen after a bulk action. Rows are kept as they were when ticked, which
 * is what "Export selected" writes.
 */
export class TableSelection<T, K = unknown> {
  private readonly selected = signal<ReadonlyMap<K, T>>(new Map());

  /** The selected rows, in the order they were ticked. */
  readonly rows = computed(() => [...this.selected().values()]);
  /** Their ids, in the same order. */
  readonly ids = computed(() => [...this.selected().keys()]);
  readonly count = computed(() => this.selected().size);
  /** No more rows can be added. */
  readonly full = computed(() => this.count() >= this.limit);

  /**
   * @param identify a row's id, the one the bulk endpoints take
   * @param describe what screen readers say for a row's checkbox ("Select {name}")
   */
  constructor(
    readonly identify: (row: T) => K,
    readonly describe: (row: T) => string,
    readonly limit = MAX_SELECTION,
  ) {}

  isSelected(row: T): boolean {
    return this.selected().has(this.identify(row));
  }

  /** Ticks or unticks one row; a tick past the limit is ignored. */
  toggle(row: T, checked = !this.isSelected(row)): void {
    const id = this.identify(row);
    if (checked === this.selected().has(id) || (checked && this.full())) return;
    const next = new Map(this.selected());
    if (checked) next.set(id, row);
    else next.delete(id);
    this.selected.set(next);
  }

  /** How the given rows (a page) stand. */
  state(rows: readonly T[]): SelectionState {
    const ticked = rows.filter((row) => this.isSelected(row)).length;
    return ticked === 0 ? 'none' : ticked === rows.length ? 'all' : 'some';
  }

  /** Ticks every given row up to the limit, or unticks them all when every one is ticked. */
  togglePage(rows: readonly T[]): void {
    const next = new Map(this.selected());
    if (this.state(rows) === 'all') {
      for (const row of rows) next.delete(this.identify(row));
    } else {
      for (const row of rows) {
        if (next.size >= this.limit) break;
        next.set(this.identify(row), row);
      }
    }
    this.selected.set(next);
  }

  clear(): void {
    if (this.count()) this.selected.set(new Map());
  }
}
