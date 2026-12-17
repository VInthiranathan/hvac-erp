/** A row of a list an Admin can deactivate: installers, operators, client sources. */
export interface Deactivatable {
  id: number;
  active: boolean;
}

/**
 * What a picker offers: the active rows, plus any deactivated one the record already names, so an
 * edit shows (and may keep) it. The API refuses a newly chosen deactivated row anyway.
 */
export function offered<T extends Deactivatable>(
  rows: readonly T[],
  kept: number | readonly number[] | null | undefined,
): T[] {
  const keep = new Set(kept == null ? [] : typeof kept === 'number' ? [kept] : kept);
  return rows.filter((row) => row.active || keep.has(row.id));
}
