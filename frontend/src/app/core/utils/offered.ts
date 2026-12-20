/**
 * The rows a picker offers: the active ones, plus any the record already has — retired since, it
 * stays on the record and in its picker, but is not offered to other records. The API holds the
 * same line (400 for a retired row newly chosen).
 */
export function offered<T extends { code: string; active?: boolean }>(
  rows: readonly T[],
  ...current: (string | null | undefined)[]
): T[] {
  return rows.filter((row) => row.active !== false || current.includes(row.code));
}
