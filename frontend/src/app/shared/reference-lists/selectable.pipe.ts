import { Pipe, PipeTransform } from '@angular/core';
import { ReferenceEntry } from '../../core/models/lookup.model';

/**
 * The entries a picker offers: the active ones, plus any retired one the record already names (so
 * an old quote still shows its operator). Pass the control's value: one id, several, or none.
 */
export function selectableEntries<T extends ReferenceEntry>(
  entries: readonly T[] | null | undefined,
  selected?: number | readonly number[] | null,
): T[] {
  const keep = new Set(Array.isArray(selected) ? selected : selected == null ? [] : [selected]);
  return (entries ?? []).filter((entry) => entry.active !== false || keep.has(entry.id));
}

/** `@for (op of operators() | selectable: form.controls.operatorId.value; …)` — see {@link selectableEntries}. */
@Pipe({ name: 'selectable' })
export class SelectablePipe implements PipeTransform {
  transform<T extends ReferenceEntry>(
    entries: readonly T[] | null | undefined,
    selected?: number | readonly number[] | null,
  ): T[] {
    return selectableEntries(entries, selected);
  }
}
